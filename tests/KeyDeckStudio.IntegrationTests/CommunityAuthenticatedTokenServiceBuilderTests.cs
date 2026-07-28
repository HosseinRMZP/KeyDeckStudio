using System.Security.Cryptography;
using System.Text;
using KeyDeckStudio.Community.Api;
using KeyDeckStudio.Identity;

namespace KeyDeckStudio.IntegrationTests;

public sealed class CommunityAuthenticatedTokenServiceBuilderTests
{
    private static readonly ProtectedConfigurationReference SigningReference =
        Reference("community/signing/current");
    private static readonly ProtectedConfigurationReference RefreshReference =
        Reference("community/refresh-hash/current");

    [Fact]
    public async Task ValidReferencesReturnOwnedUnregisteredComposition()
    {
        var repository = Repository();
        var signingSecret = SigningSecret();
        var hashSecret = HashSecret(32);
        var resolver = new Resolver(
            (SigningReference, signingSecret),
            (RefreshReference, hashSecret));

        var result = await BuildAsync(repository, resolver);

        Assert.True(result.IsValid);
        Assert.Equal(
            CommunityAuthenticatedTokenServiceBuildFailure.None,
            result.Failure);
        var composition = Assert.IsType<
            CommunityAuthenticatedTokenServiceComposition>(result.Composition);
        Assert.True(signingSecret.IsDisposed);
        Assert.True(hashSecret.IsDisposed);
        Assert.False(repository.IsDisposed);
        Assert.Equal(2, resolver.Calls);

        await composition.DisposeAsync();

        Assert.True(repository.IsDisposed);
        Assert.True(composition.IsDisposed);
    }

    [Fact]
    public async Task MissingSigningKeyFailsClosedAndReleasesRepository()
    {
        var repository = Repository();
        var resolver = new Resolver();

        var result = await BuildAsync(repository, resolver);

        AssertFailure(
            result,
            CommunityAuthenticatedTokenServiceBuildFailure.SigningKeyUnavailable);
        Assert.True(repository.IsDisposed);
        Assert.Equal(1, resolver.Calls);
    }

    [Fact]
    public async Task InvalidSigningKeyIsDisposedAndStopsSecondResolution()
    {
        var repository = Repository();
        var invalid = ProtectedConfigurationSecret.Create(new byte[32]);
        var resolver = new Resolver((SigningReference, invalid));

        var result = await BuildAsync(repository, resolver);

        AssertFailure(
            result,
            CommunityAuthenticatedTokenServiceBuildFailure.InvalidSigningKey);
        Assert.True(invalid.IsDisposed);
        Assert.True(repository.IsDisposed);
        Assert.Equal(1, resolver.Calls);
    }

    [Fact]
    public async Task MissingRefreshHashKeyClearsPartialSigningState()
    {
        var repository = Repository();
        var signing = SigningSecret();
        var resolver = new Resolver((SigningReference, signing));

        var result = await BuildAsync(repository, resolver);

        AssertFailure(
            result,
            CommunityAuthenticatedTokenServiceBuildFailure
                .RefreshHashKeyUnavailable);
        Assert.True(signing.IsDisposed);
        Assert.True(repository.IsDisposed);
        Assert.Equal(2, resolver.Calls);
    }

    [Fact]
    public async Task InvalidRefreshHashKeyIsDisposedAndFailsClosed()
    {
        var repository = Repository();
        var signing = SigningSecret();
        var invalidHash = HashSecret(31);
        var resolver = new Resolver(
            (SigningReference, signing),
            (RefreshReference, invalidHash));

        var result = await BuildAsync(repository, resolver);

        AssertFailure(
            result,
            CommunityAuthenticatedTokenServiceBuildFailure.InvalidRefreshHashKey);
        Assert.True(signing.IsDisposed);
        Assert.True(invalidHash.IsDisposed);
        Assert.True(repository.IsDisposed);
    }

    [Fact]
    public async Task InvalidCompositionClearsBothSecretsAndRepository()
    {
        var repository = Repository();
        var signing = SigningSecret();
        var hash = HashSecret(32);
        var resolver = new Resolver(
            (SigningReference, signing),
            (RefreshReference, hash));

        var result = await CommunityAuthenticatedTokenServiceBuilder.CreateAsync(
            repository,
            resolver,
            SigningReference,
            RefreshReference,
            TimeSpan.FromSeconds(1),
            new CommunityAccessTokenIssuanceOptions(
                new Uri("http://not-https.example.test/"),
                new Uri("https://api.example.test/"),
                "signing_key_01"),
            new TimeSource(),
            new IdSource(),
            CancellationToken.None);

        AssertFailure(
            result,
            CommunityAuthenticatedTokenServiceBuildFailure.CompositionUnavailable);
        Assert.True(signing.IsDisposed);
        Assert.True(hash.IsDisposed);
        Assert.True(repository.IsDisposed);
    }

    [Fact]
    public async Task CallerCancellationPropagatesAndReleasesRepository()
    {
        var repository = Repository();
        var resolver = new Resolver();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            async () => await CommunityAuthenticatedTokenServiceBuilder.CreateAsync(
                repository,
                resolver,
                SigningReference,
                RefreshReference,
                TimeSpan.FromSeconds(1),
                Options(),
                new TimeSource(),
                new IdSource(),
                cancellation.Token));

        Assert.True(repository.IsDisposed);
        Assert.Equal(0, resolver.Calls);
    }

    [Fact]
    public async Task InvalidReferencesAreRejectedBeforeOwnershipTransfer()
    {
        var repository = Repository();

        await Assert.ThrowsAsync<ArgumentException>(
            async () => await CommunityAuthenticatedTokenServiceBuilder.CreateAsync(
                repository,
                new Resolver(),
                SigningReference,
                SigningReference,
                TimeSpan.FromSeconds(1),
                Options(),
                new TimeSource(),
                new IdSource(),
                CancellationToken.None));

        Assert.False(repository.IsDisposed);
        await repository.DisposeAsync();
    }

    [Fact]
    public async Task MalformedReferenceIsRejectedBeforeOwnershipTransfer()
    {
        var repository = Repository();
        var malformed = SigningReference with { Version = 2 };

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            async () => await CommunityAuthenticatedTokenServiceBuilder.CreateAsync(
                repository,
                new Resolver(),
                malformed,
                RefreshReference,
                TimeSpan.FromSeconds(1),
                Options(),
                new TimeSource(),
                new IdSource(),
                CancellationToken.None));

        Assert.False(repository.IsDisposed);
        await repository.DisposeAsync();
    }

    [Fact]
    public async Task ResultDiagnosticsContainNoReferencesOrSecretMaterial()
    {
        var repository = Repository();
        var result = await BuildAsync(repository, new Resolver());

        var text = result.ToString();

        Assert.DoesNotContain(SigningReference.ReferenceId, text);
        Assert.DoesNotContain(RefreshReference.ReferenceId, text);
        Assert.Contains("Composition = [MISSING]", text);
    }

    private static ValueTask<CommunityAuthenticatedTokenServiceBuildResult>
        BuildAsync(
            CommunityIdentityRepositoryComposition repository,
            IProtectedConfigurationReferenceResolver resolver) =>
        CommunityAuthenticatedTokenServiceBuilder.CreateAsync(
            repository,
            resolver,
            SigningReference,
            RefreshReference,
            TimeSpan.FromSeconds(1),
            Options(),
            new TimeSource(),
            new IdSource(),
            CancellationToken.None);

    private static CommunityAccessTokenIssuanceOptions Options() =>
        new(
            new Uri("https://identity.example.test/"),
            new Uri("https://api.example.test/"),
            "signing_key_01");

    private static CommunityIdentityRepositoryComposition Repository()
    {
        using var secret = ProtectedConfigurationSecret.Create(
            Encoding.UTF8.GetBytes(
                "Host=db.keydeck.example;Port=5432;Database=keydeck;" +
                "Username=keydeck_api;Password=not-a-real-secret"));
        var handle = CommunityPostgreSqlDataSourceFactory.Build(
            secret,
            new CommunityIdentityPersistenceIntentConfiguration(
                Version: 1,
                Provider: CommunityIdentityPersistenceProvider.PostgreSql,
                ConnectionReference: Reference("community/postgresql/current"),
                CommandTimeoutSeconds: 5,
                MaximumPoolSize: 20)).Handle!;
        return CommunityIdentityRepositoryComposition.Create(handle);
    }

    private static ProtectedConfigurationSecret SigningSecret()
    {
        using var generated = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var bytes = generated.ExportPkcs8PrivateKey();
        try
        {
            return ProtectedConfigurationSecret.Create(bytes);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(bytes);
        }
    }

    private static ProtectedConfigurationSecret HashSecret(int length)
    {
        var bytes = RandomNumberGenerator.GetBytes(length);
        try
        {
            return ProtectedConfigurationSecret.Create(bytes);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(bytes);
        }
    }

    private static ProtectedConfigurationReference Reference(string id) =>
        new(
            IdentityContractValidator.CurrentVersion,
            ProtectedConfigurationReferenceKind.ManagedSecretStore,
            id);

    private static void AssertFailure(
        CommunityAuthenticatedTokenServiceBuildResult result,
        CommunityAuthenticatedTokenServiceBuildFailure expected)
    {
        Assert.False(result.IsValid);
        Assert.Equal(expected, result.Failure);
        Assert.Null(result.Composition);
    }

    private sealed class Resolver(
        params (ProtectedConfigurationReference Reference,
            ProtectedConfigurationSecret Secret)[] values) :
        IProtectedConfigurationReferenceResolver
    {
        private readonly Dictionary<
            ProtectedConfigurationReference,
            ProtectedConfigurationSecret> secrets =
            values.ToDictionary(pair => pair.Reference, pair => pair.Secret);

        public int Calls { get; private set; }

        public ValueTask<ProtectedConfigurationSecret?> ResolveAsync(
            ProtectedConfigurationReference reference,
            CancellationToken cancellationToken)
        {
            Calls++;
            cancellationToken.ThrowIfCancellationRequested();
            secrets.TryGetValue(reference, out var secret);
            return ValueTask.FromResult(secret);
        }
    }

    private sealed class TimeSource : ICommunityAccessTokenTimeSource
    {
        public DateTimeOffset GetUtcNow() =>
            new(2026, 7, 28, 16, 0, 0, TimeSpan.Zero);
    }

    private sealed class IdSource : ICommunityAccessTokenIdSource
    {
        public Guid CreateTokenId() => Guid.NewGuid();
    }
}
