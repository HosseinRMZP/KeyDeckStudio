using System.Security.Cryptography;
using System.Text;
using KeyDeckStudio.Community.Api;
using KeyDeckStudio.Identity;

namespace KeyDeckStudio.IntegrationTests;

public sealed class CommunityAuthenticatedSignInBuilderTests
{
    private static readonly DateTimeOffset Now =
        new(2026, 7, 29, 14, 0, 0, TimeSpan.Zero);
    private static readonly ProtectedConfigurationReference SigningReference =
        Reference("community/sign-in/signing/current");
    private static readonly ProtectedConfigurationReference RefreshReference =
        Reference("community/sign-in/refresh-hash/current");

    [Fact]
    public async Task ValidProtectedPayloadsReturnOwnedSignInComposition()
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
        var composition =
            Assert.IsType<CommunityAuthenticatedSignInComposition>(
                result.Composition);
        Assert.True(signingSecret.IsDisposed);
        Assert.True(hashSecret.IsDisposed);
        Assert.False(repository.IsDisposed);
        Assert.Equal(2, resolver.Calls);

        await composition.DisposeAsync();

        Assert.True(composition.IsDisposed);
        Assert.True(repository.IsDisposed);
    }

    [Fact]
    public async Task RejectedFakeAuthenticationTouchesNoRepository()
    {
        var repository = Repository();
        var result = await BuildAsync(
            repository,
            new Resolver(
                (SigningReference, SigningSecret()),
                (RefreshReference, HashSecret(32))));
        await using var composition = result.Composition!;
        var rejected = new EmailSignInResult(
            EmailSignInStatus.Rejected,
            null,
            new IdentityPublicResult(
                IdentityContractValidator.CurrentVersion,
                Guid.NewGuid(),
                IdentityPublicOutcome.Rejected,
                IdentityPublicErrorCode.AuthenticationFailed));

        await using var completion = await composition.CompleteEmailAsync(
            rejected,
            Now,
            CancellationToken.None);

        Assert.Equal(
            AuthenticatedSignInCompletionStatus.Failed,
            completion.Status);
        Assert.Equal(0, completion.AccessTokenLength);
        Assert.Equal(0, completion.RefreshCredentialLength);
        Assert.False(repository.IsDisposed);
    }

    [Fact]
    public async Task MissingSigningKeyFailsAndReleasesRepository()
    {
        var repository = Repository();

        var result = await BuildAsync(repository, new Resolver());

        AssertFailure(
            result,
            CommunityAuthenticatedTokenServiceBuildFailure
                .SigningKeyUnavailable);
        Assert.True(repository.IsDisposed);
    }

    [Fact]
    public async Task InvalidRefreshKeyReleasesPartialStateAndRepository()
    {
        var repository = Repository();
        var signing = SigningSecret();
        var invalidHash = HashSecret(31);

        var result = await BuildAsync(
            repository,
            new Resolver(
                (SigningReference, signing),
                (RefreshReference, invalidHash)));

        AssertFailure(
            result,
            CommunityAuthenticatedTokenServiceBuildFailure
                .InvalidRefreshHashKey);
        Assert.True(signing.IsDisposed);
        Assert.True(invalidHash.IsDisposed);
        Assert.True(repository.IsDisposed);
    }

    [Fact]
    public async Task InvalidCompositionReleasesKeysAndRepository()
    {
        var repository = Repository();
        var signing = SigningSecret();
        var hash = HashSecret(32);

        var result = await CommunityAuthenticatedSignInBuilder.CreateAsync(
            repository,
            new Resolver(
                (SigningReference, signing),
                (RefreshReference, hash)),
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
            CommunityAuthenticatedTokenServiceBuildFailure
                .CompositionUnavailable);
        Assert.True(signing.IsDisposed);
        Assert.True(hash.IsDisposed);
        Assert.True(repository.IsDisposed);
    }

    [Fact]
    public async Task CallerCancellationReleasesRepository()
    {
        var repository = Repository();
        var resolver = new Resolver();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            async () => await CommunityAuthenticatedSignInBuilder.CreateAsync(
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
    public async Task InvalidReferencesDoNotTransferRepositoryOwnership()
    {
        var repository = Repository();

        await Assert.ThrowsAsync<ArgumentException>(
            async () => await CommunityAuthenticatedSignInBuilder.CreateAsync(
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
    public async Task DiagnosticsRedactReferencesAndComposition()
    {
        var repository = Repository();
        var result = await BuildAsync(repository, new Resolver());

        var diagnostic = result.ToString();

        Assert.DoesNotContain(SigningReference.ReferenceId, diagnostic);
        Assert.DoesNotContain(RefreshReference.ReferenceId, diagnostic);
        Assert.Contains("Composition = [MISSING]", diagnostic);
    }

    private static ValueTask<CommunityAuthenticatedSignInBuildResult>
        BuildAsync(
            CommunityIdentityRepositoryComposition repository,
            IProtectedConfigurationReferenceResolver resolver) =>
        CommunityAuthenticatedSignInBuilder.CreateAsync(
            repository,
            resolver,
            SigningReference,
            RefreshReference,
            TimeSpan.FromSeconds(1),
            Options(),
            new TimeSource(),
            new IdSource(),
            CancellationToken.None);

    private static void AssertFailure(
        CommunityAuthenticatedSignInBuildResult result,
        CommunityAuthenticatedTokenServiceBuildFailure expected)
    {
        Assert.False(result.IsValid);
        Assert.Equal(expected, result.Failure);
        Assert.Null(result.Composition);
    }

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
                Version: IdentityContractValidator.CurrentVersion,
                Provider: CommunityIdentityPersistenceProvider.PostgreSql,
                ConnectionReference:
                    Reference("community/postgresql/current"),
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
        public DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class IdSource : ICommunityAccessTokenIdSource
    {
        public Guid CreateTokenId() => Guid.NewGuid();
    }
}
