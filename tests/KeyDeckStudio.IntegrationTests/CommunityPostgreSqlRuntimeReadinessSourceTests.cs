using KeyDeckStudio.Community.Api;
using KeyDeckStudio.Community.Persistence;
using KeyDeckStudio.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace KeyDeckStudio.IntegrationTests;

public sealed class CommunityPostgreSqlRuntimeReadinessSourceTests
{
    private const string MigrationId = "20260723225422_InitialCommunityIdentity";
    private static readonly DateTimeOffset Now =
        new(2026, 7, 27, 12, 0, 0, TimeSpan.Zero);
    private static readonly ProtectedConfigurationReference Signing = new(
        IdentityContractValidator.CurrentVersion,
        ProtectedConfigurationReferenceKind.ManagedSecretStore,
        "identity/signing/current");
    private static readonly ProtectedConfigurationReference Provider = new(
        IdentityContractValidator.CurrentVersion,
        ProtectedConfigurationReferenceKind.DeploymentEnvironment,
        "KEYDECK_GOOGLE_REGISTRATION");

    [Fact]
    public async Task CurrentSchemaProducesFreshExactEvidence()
    {
        await using var harness = await Harness.CreateAsync([MigrationId]);
        var source = Create(harness.Factory, Signing, Provider);

        var evidence = await source.ReadAsync(TestContext.Current.CancellationToken);

        Assert.Equal(IdentityContractValidator.CurrentVersion, evidence.Version);
        Assert.Equal(Now, evidence.ObservedAtUtc);
        Assert.Equal(Now.AddMinutes(1), evidence.ExpiresAtUtc);
        Assert.True(evidence.RepositoryReady);
        Assert.True(evidence.MigrationsCurrent);
        Assert.Same(Signing, evidence.ResolvedSigningKeyReference);
        Assert.Same(Provider, evidence.ResolvedProviderRegistrationReference);
    }

    [Fact]
    public async Task StaleSchemaKeepsRepositoryReadyButFailsMigrationReadiness()
    {
        await using var harness = await Harness.CreateAsync([]);

        var evidence = await Create(harness.Factory, null, null)
            .ReadAsync(TestContext.Current.CancellationToken);

        Assert.True(evidence.RepositoryReady);
        Assert.False(evidence.MigrationsCurrent);
        Assert.Null(evidence.ResolvedSigningKeyReference);
        Assert.Null(evidence.ResolvedProviderRegistrationReference);
    }

    [Fact]
    public async Task ProviderFailureProducesGenericFreshUnavailableEvidence()
    {
        var evidence = await Create(new ThrowingFactory(), Signing, Provider)
            .ReadAsync(TestContext.Current.CancellationToken);

        Assert.False(evidence.RepositoryReady);
        Assert.False(evidence.MigrationsCurrent);
        Assert.Equal(Now, evidence.ObservedAtUtc);
        Assert.DoesNotContain("failure", evidence.ToString(), StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(Signing.ReferenceId, evidence.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task CallerCancellationPropagates()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var source = Create(new ThrowingFactory(), null, null);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
            await source.ReadAsync(cancellation.Token));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(300001)]
    public void InvalidEvidenceLifetimeIsRejected(int milliseconds)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new CommunityPostgreSqlRuntimeReadinessSource(
                new ThrowingFactory(),
                new FixedTimeProvider(Now),
                TimeSpan.FromSeconds(1),
                TimeSpan.FromMilliseconds(milliseconds),
                null,
                null));
    }

    [Fact]
    public void InvalidResolvedReferenceIsRejected()
    {
        var invalid = Signing with { ReferenceId = "contains secret spaces" };

        Assert.Throws<ArgumentException>(() =>
            Create(new ThrowingFactory(), invalid, null));
    }

    private static CommunityPostgreSqlRuntimeReadinessSource Create(
        IDbContextFactory<CommunityIdentityDbContext> factory,
        ProtectedConfigurationReference? signing,
        ProtectedConfigurationReference? provider) =>
        new(
            factory,
            new FixedTimeProvider(Now),
            TimeSpan.FromSeconds(1),
            TimeSpan.FromMinutes(1),
            signing,
            provider);

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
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
            throw new InvalidOperationException("failure detail");
    }
}
