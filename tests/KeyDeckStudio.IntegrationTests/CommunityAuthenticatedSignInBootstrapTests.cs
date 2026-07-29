using System.Security.Cryptography;
using System.Text;
using KeyDeckStudio.Community.Api;
using KeyDeckStudio.Identity;

namespace KeyDeckStudio.IntegrationTests;

public sealed class CommunityAuthenticatedSignInBootstrapTests
{
    private static readonly DateTimeOffset Now =
        new(2026, 7, 29, 16, 0, 0, TimeSpan.Zero);
    private static readonly ProtectedConfigurationReference
        ConnectionReference = Reference("community/bootstrap/postgresql");
    private static readonly ProtectedConfigurationReference SigningReference =
        Reference("community/bootstrap/signing");
    private static readonly ProtectedConfigurationReference RefreshReference =
        Reference("community/bootstrap/refresh-hash");

    [Fact]
    public async Task ThreeValidReferencesReturnOneOwnedUnopenedComposition()
    {
        var connection = ConnectionSecret();
        var signing = SigningSecret();
        var hash = HashSecret(32);
        var resolver = new Resolver(
            (ConnectionReference, connection),
            (SigningReference, signing),
            (RefreshReference, hash));

        var result = await BuildAsync(resolver);

        Assert.True(result.IsValid);
        Assert.Equal(
            CommunityAuthenticatedSignInBootstrapFailure.None,
            result.Failure);
        var composition =
            Assert.IsType<CommunityAuthenticatedSignInComposition>(
                result.Composition);
        var borrowedRepository = Assert.IsAssignableFrom<IIdentityWorkflowRepository>(
            result.Repository);
        Assert.Equal(
            new[]
            {
                ConnectionReference,
                SigningReference,
                RefreshReference,
            },
            resolver.References);
        Assert.True(connection.IsDisposed);
        Assert.True(signing.IsDisposed);
        Assert.True(hash.IsDisposed);

        await composition.DisposeAsync();

        Assert.True(composition.IsDisposed);
        await Assert.ThrowsAsync<ObjectDisposedException>(
            async () => await borrowedRepository.GetAccountAsync(
                Guid.NewGuid(),
                CancellationToken.None));
    }

    [Fact]
    public async Task RejectedFakeAuthenticationRequiresNoConnection()
    {
        var result = await BuildAsync(ValidResolver());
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
    }

    [Fact]
    public async Task MissingConnectionStopsBeforeKeyResolution()
    {
        var resolver = new Resolver();

        var result = await BuildAsync(resolver);

        AssertFailure(
            result,
            CommunityAuthenticatedSignInBootstrapFailure
                .ConnectionSecretUnavailable);
        Assert.Equal(new[] { ConnectionReference }, resolver.References);
    }

    [Fact]
    public async Task InvalidPersistenceIntentFailsBeforeResolution()
    {
        var resolver = new Resolver();

        var result = await CommunityAuthenticatedSignInBootstrap.CreateAsync(
            Intent() with { ConnectionReference = null },
            resolver,
            SigningReference,
            RefreshReference,
            TimeSpan.FromSeconds(1),
            TimeSpan.FromSeconds(1),
            Options(),
            new TimeSource(),
            new IdSource(),
            CancellationToken.None);

        AssertFailure(
            result,
            CommunityAuthenticatedSignInBootstrapFailure
                .InvalidPersistenceIntent);
        Assert.Empty(resolver.References);
    }

    [Fact]
    public async Task InvalidConnectionIsClearedAndStopsBeforeKeys()
    {
        var connection = ProtectedConfigurationSecret.Create(
            Encoding.UTF8.GetBytes("Host=localhost;Password=not-logged"));
        var resolver = new Resolver((ConnectionReference, connection));

        var result = await BuildAsync(resolver);

        AssertFailure(
            result,
            CommunityAuthenticatedSignInBootstrapFailure
                .InvalidConnectionPayload);
        Assert.True(connection.IsDisposed);
        Assert.Single(resolver.References);
    }

    [Fact]
    public async Task MissingSigningKeyReleasesCreatedRepository()
    {
        var connection = ConnectionSecret();
        var resolver = new Resolver((ConnectionReference, connection));

        var result = await BuildAsync(resolver);

        AssertFailure(
            result,
            CommunityAuthenticatedSignInBootstrapFailure
                .SigningKeyUnavailable);
        Assert.True(connection.IsDisposed);
        Assert.Equal(2, resolver.References.Count);
    }

    [Fact]
    public async Task InvalidRefreshKeyClearsEveryResolvedSecret()
    {
        var connection = ConnectionSecret();
        var signing = SigningSecret();
        var hash = HashSecret(31);
        var resolver = new Resolver(
            (ConnectionReference, connection),
            (SigningReference, signing),
            (RefreshReference, hash));

        var result = await BuildAsync(resolver);

        AssertFailure(
            result,
            CommunityAuthenticatedSignInBootstrapFailure
                .InvalidRefreshHashKey);
        Assert.True(connection.IsDisposed);
        Assert.True(signing.IsDisposed);
        Assert.True(hash.IsDisposed);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public async Task DuplicateReferencesFailBeforeResolution(int duplicate)
    {
        var intent = duplicate == 0
            ? Intent() with { ConnectionReference = SigningReference }
            : Intent();
        var signing = duplicate == 2 ? RefreshReference : SigningReference;
        var refresh = duplicate == 1 ? ConnectionReference : RefreshReference;
        var resolver = new Resolver();

        await Assert.ThrowsAsync<ArgumentException>(
            async () => await CommunityAuthenticatedSignInBootstrap.CreateAsync(
                intent,
                resolver,
                signing,
                refresh,
                TimeSpan.FromSeconds(1),
                TimeSpan.FromSeconds(1),
                Options(),
                new TimeSource(),
                new IdSource(),
                CancellationToken.None));

        Assert.Empty(resolver.References);
    }

    [Fact]
    public async Task InvalidKeyTimeoutFailsBeforeConnectionResolution()
    {
        var resolver = new Resolver();

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            async () => await CommunityAuthenticatedSignInBootstrap.CreateAsync(
                Intent(),
                resolver,
                SigningReference,
                RefreshReference,
                TimeSpan.FromSeconds(1),
                TimeSpan.Zero,
                Options(),
                new TimeSource(),
                new IdSource(),
                CancellationToken.None));

        Assert.Empty(resolver.References);
    }

    [Fact]
    public async Task CancellationAtKeyStageReleasesRepository()
    {
        using var cancellation = new CancellationTokenSource();
        var resolver = new Resolver(
            cancellation,
            (ConnectionReference, ConnectionSecret()));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            async () => await CommunityAuthenticatedSignInBootstrap.CreateAsync(
                Intent(),
                resolver,
                SigningReference,
                RefreshReference,
                TimeSpan.FromSeconds(1),
                TimeSpan.FromSeconds(1),
                Options(),
                new TimeSource(),
                new IdSource(),
                cancellation.Token));

        Assert.Equal(2, resolver.References.Count);
    }

    [Fact]
    public async Task DiagnosticsContainNoReferencesOrSecrets()
    {
        var result = await BuildAsync(new Resolver());

        var diagnostic = result.ToString();

        Assert.DoesNotContain(ConnectionReference.ReferenceId, diagnostic);
        Assert.DoesNotContain(SigningReference.ReferenceId, diagnostic);
        Assert.DoesNotContain(RefreshReference.ReferenceId, diagnostic);
        Assert.Contains("Composition = [MISSING]", diagnostic);
    }

    private static ValueTask<CommunityAuthenticatedSignInBootstrapResult>
        BuildAsync(IProtectedConfigurationReferenceResolver resolver) =>
        CommunityAuthenticatedSignInBootstrap.CreateAsync(
            Intent(),
            resolver,
            SigningReference,
            RefreshReference,
            TimeSpan.FromSeconds(1),
            TimeSpan.FromSeconds(1),
            Options(),
            new TimeSource(),
            new IdSource(),
            CancellationToken.None);

    private static void AssertFailure(
        CommunityAuthenticatedSignInBootstrapResult result,
        CommunityAuthenticatedSignInBootstrapFailure failure)
    {
        Assert.False(result.IsValid);
        Assert.Equal(failure, result.Failure);
        Assert.Null(result.Composition);
    }

    private static CommunityIdentityPersistenceIntentConfiguration Intent() =>
        new(
            CommunityIdentityPersistenceIntentConfigurationLoader.CurrentVersion,
            CommunityIdentityPersistenceProvider.PostgreSql,
            ConnectionReference,
            CommandTimeoutSeconds: 5,
            MaximumPoolSize: 10);

    private static CommunityAccessTokenIssuanceOptions Options() =>
        new(
            new Uri("https://identity.example.test/"),
            new Uri("https://api.example.test/"),
            "signing_key_01");

    private static Resolver ValidResolver() =>
        new(
            (ConnectionReference, ConnectionSecret()),
            (SigningReference, SigningSecret()),
            (RefreshReference, HashSecret(32)));

    private static ProtectedConfigurationSecret ConnectionSecret() =>
        ProtectedConfigurationSecret.Create(
            Encoding.UTF8.GetBytes(
                "Host=db.example.test;Port=5432;Database=keydeck;" +
                "Username=keydeck_api;Password=not-a-real-secret"));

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

    private sealed class Resolver :
        IProtectedConfigurationReferenceResolver
    {
        private readonly Dictionary<
            ProtectedConfigurationReference,
            ProtectedConfigurationSecret> secrets;
        private readonly CancellationTokenSource? cancelAfterFirst;

        public Resolver(
            params (ProtectedConfigurationReference Reference,
                ProtectedConfigurationSecret Secret)[] values)
        {
            secrets =
                values.ToDictionary(pair => pair.Reference, pair => pair.Secret);
        }

        public Resolver(
            CancellationTokenSource cancelAfterFirst,
            params (ProtectedConfigurationReference Reference,
                ProtectedConfigurationSecret Secret)[] values) : this(values)
        {
            this.cancelAfterFirst = cancelAfterFirst;
        }

        public List<ProtectedConfigurationReference> References { get; } = [];

        public ValueTask<ProtectedConfigurationSecret?> ResolveAsync(
            ProtectedConfigurationReference reference,
            CancellationToken cancellationToken)
        {
            References.Add(reference);
            if (cancelAfterFirst is not null && References.Count == 2)
            {
                cancelAfterFirst.Cancel();
            }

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
