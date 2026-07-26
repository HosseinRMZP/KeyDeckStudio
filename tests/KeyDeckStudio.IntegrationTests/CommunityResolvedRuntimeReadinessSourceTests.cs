using System.Security.Cryptography;
using System.Text;
using KeyDeckStudio.Community.Api;
using KeyDeckStudio.Community.Persistence;
using KeyDeckStudio.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace KeyDeckStudio.IntegrationTests;

public sealed class CommunityResolvedRuntimeReadinessSourceTests
{
    private const string MigrationId = "20260723225422_InitialCommunityIdentity";
    private static readonly DateTimeOffset Now =
        new(2026, 7, 27, 14, 0, 0, TimeSpan.Zero);
    private static readonly ProtectedConfigurationReference Signing = new(
        1,
        ProtectedConfigurationReferenceKind.ManagedSecretStore,
        "identity/signing/current");
    private static readonly ProtectedConfigurationReference Provider = new(
        1,
        ProtectedConfigurationReferenceKind.DeploymentEnvironment,
        "KEYDECK_GOOGLE_REGISTRATION");

    [Fact]
    public async Task BothReferencesResolveExactlyAndTemporarySecretsAreDisposed()
    {
        await using var harness = await Harness.CreateAsync([MigrationId]);
        var created = new List<ProtectedConfigurationSecret>();
        var resolver = new DelegateResolver(
            (reference, _) =>
            {
                var secret = ValidSecret(reference);
                created.Add(secret);
                return ValueTask.FromResult<ProtectedConfigurationSecret?>(secret);
            });

        var evidence = await Create(harness.Factory, resolver)
            .ReadAsync(TestContext.Current.CancellationToken);

        Assert.True(evidence.RepositoryReady);
        Assert.True(evidence.MigrationsCurrent);
        Assert.Equal(Signing, evidence.ResolvedSigningKeyReference);
        Assert.Equal(Provider, evidence.ResolvedProviderRegistrationReference);
        Assert.Equal([Signing, Provider], resolver.References);
        Assert.All(created, secret => Assert.True(secret.IsDisposed));
    }

    [Fact]
    public async Task MissingResolutionFailsOnlyItsExactReferenceClosed()
    {
        await using var harness = await Harness.CreateAsync([MigrationId]);
        var providerSecret = ValidProviderSecret();
        var resolver = new DelegateResolver(
            (reference, _) => ValueTask.FromResult(
                reference == Signing ? null : providerSecret));

        var evidence = await Create(harness.Factory, resolver)
            .ReadAsync(TestContext.Current.CancellationToken);

        Assert.True(evidence.RepositoryReady);
        Assert.True(evidence.MigrationsCurrent);
        Assert.Null(evidence.ResolvedSigningKeyReference);
        Assert.Equal(Provider, evidence.ResolvedProviderRegistrationReference);
        Assert.True(providerSecret.IsDisposed);
    }

    [Fact]
    public async Task InvalidResolvedPayloadsCannotClaimExactReferences()
    {
        await using var harness = await Harness.CreateAsync([MigrationId]);
        var resolver = new DelegateResolver(
            (_, _) => ValueTask.FromResult<ProtectedConfigurationSecret?>(
                Secret("not-a-reviewed-payload")));

        var evidence = await Create(harness.Factory, resolver)
            .ReadAsync(TestContext.Current.CancellationToken);

        Assert.True(evidence.RepositoryReady);
        Assert.True(evidence.MigrationsCurrent);
        Assert.Null(evidence.ResolvedSigningKeyReference);
        Assert.Null(evidence.ResolvedProviderRegistrationReference);
    }

    [Fact]
    public async Task InternalTimeoutReturnsImmutableUnavailableEvidence()
    {
        await using var harness = await Harness.CreateAsync([MigrationId]);
        var resolver = new DelegateResolver(
            async (_, token) =>
            {
                await Task.Delay(Timeout.InfiniteTimeSpan, token);
                return null;
            });
        var source = Create(
            harness.Factory,
            resolver,
            TimeSpan.FromMilliseconds(25));

        var evidence = await source.ReadAsync(TestContext.Current.CancellationToken);

        Assert.Equal(CommunityApiRuntimeReadinessEvidence.Unavailable, evidence);
    }

    [Fact]
    public async Task CallerCancellationPropagates()
    {
        await using var harness = await Harness.CreateAsync([MigrationId]);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
            await Create(harness.Factory, new DelegateResolver((_, _) => default))
                .ReadAsync(cancellation.Token));
    }

    [Fact]
    public void InvalidReferenceIsRejectedBeforeResolverUse()
    {
        var invalid = Signing with { ReferenceId = "invalid reference" };

        Assert.Throws<ArgumentException>(() =>
            new CommunityResolvedRuntimeReadinessSource(
                new ThrowingFactory(),
                new DelegateResolver((_, _) => default),
                new FixedTimeProvider(Now),
                TimeSpan.FromSeconds(1),
                TimeSpan.FromMinutes(1),
                invalid,
                Provider));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(5001)]
    public void InvalidOverallTimeoutIsRejected(int milliseconds)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            Create(
                new ThrowingFactory(),
                new DelegateResolver((_, _) => default),
                TimeSpan.FromMilliseconds(milliseconds)));
    }

    private static CommunityResolvedRuntimeReadinessSource Create(
        IDbContextFactory<CommunityIdentityDbContext> factory,
        IProtectedConfigurationReferenceResolver resolver,
        TimeSpan? timeout = null) =>
        new(
            factory,
            resolver,
            new FixedTimeProvider(Now),
            timeout ?? TimeSpan.FromSeconds(5),
            TimeSpan.FromMinutes(1),
            Signing,
            Provider);

    private static ProtectedConfigurationSecret Secret(string value) =>
        ProtectedConfigurationSecret.Create(Encoding.UTF8.GetBytes(value));

    private static ProtectedConfigurationSecret ValidSecret(
        ProtectedConfigurationReference reference) =>
        reference == Signing ? ValidSigningSecret() : ValidProviderSecret();

    private static ProtectedConfigurationSecret ValidSigningSecret()
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var payload = key.ExportPkcs8PrivateKey();
        try
        {
            return ProtectedConfigurationSecret.Create(payload);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(payload);
        }
    }

    private static ProtectedConfigurationSecret ValidProviderSecret() =>
        Secret(
            """
            {"version":1,"provider":"Google","clientId":"1234567890-example.apps.googleusercontent.com","clientSecret":"GOCSPX-test-secret"}
            """);

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private sealed class DelegateResolver(
        Func<ProtectedConfigurationReference, CancellationToken,
            ValueTask<ProtectedConfigurationSecret?>> resolve) :
        IProtectedConfigurationReferenceResolver
    {
        public List<ProtectedConfigurationReference> References { get; } = [];

        public ValueTask<ProtectedConfigurationSecret?> ResolveAsync(
            ProtectedConfigurationReference reference,
            CancellationToken cancellationToken)
        {
            References.Add(reference);
            return resolve(reference, cancellationToken);
        }
    }

    private sealed class Harness(
        SqliteConnection connection,
        IDbContextFactory<CommunityIdentityDbContext> factory) : IAsyncDisposable
    {
        public IDbContextFactory<CommunityIdentityDbContext> Factory { get; } = factory;

        public static async Task<Harness> CreateAsync(IReadOnlyList<string> migrations)
        {
            var connection = new SqliteConnection("Data Source=:memory:");
            await connection.OpenAsync(TestContext.Current.CancellationToken);
            await using var create = connection.CreateCommand();
            create.CommandText = """
                CREATE TABLE "__EFMigrationsHistory" (
                    "MigrationId" TEXT NOT NULL CONSTRAINT "PK___EFMigrationsHistory" PRIMARY KEY,
                    "ProductVersion" TEXT NOT NULL
                );
                """;
            await create.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
            foreach (var migration in migrations)
            {
                await using var insert = connection.CreateCommand();
                insert.CommandText = """
                    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
                    VALUES ($migration, '10.0.10');
                    """;
                insert.Parameters.AddWithValue("$migration", migration);
                await insert.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
            }

            var options = new DbContextOptionsBuilder<CommunityIdentityDbContext>()
                .UseSqlite(connection)
                .Options;
            return new Harness(connection, new TestFactory(options));
        }

        public ValueTask DisposeAsync() => connection.DisposeAsync();
    }

    private sealed class TestFactory(
        DbContextOptions<CommunityIdentityDbContext> options) :
        IDbContextFactory<CommunityIdentityDbContext>
    {
        public CommunityIdentityDbContext CreateDbContext() => new(options);
    }

    private sealed class ThrowingFactory :
        IDbContextFactory<CommunityIdentityDbContext>
    {
        public CommunityIdentityDbContext CreateDbContext() =>
            throw new InvalidOperationException("not expected");
    }
}
