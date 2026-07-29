using System.Security.Cryptography;
using System.Text;
using KeyDeckStudio.Community.Api;
using KeyDeckStudio.Identity;

namespace KeyDeckStudio.IntegrationTests;

public sealed class CommunityGoogleAuthenticatedCallbackRequestBootstrapTests
{
    private static readonly DateTimeOffset Now =
        new(2026, 7, 29, 14, 0, 0, TimeSpan.Zero);
    private static readonly ProtectedConfigurationReference ConnectionReference =
        Reference("community/google-request-bootstrap/postgresql");
    private static readonly ProtectedConfigurationReference SigningReference =
        Reference("community/google-request-bootstrap/signing");
    private static readonly ProtectedConfigurationReference RefreshReference =
        Reference("community/google-request-bootstrap/refresh-hash");

    [Fact]
    public async Task ValidReferencesTransferEveryOwnedLifetime()
    {
        var callback = new CallbackFlow();
        var connection = ConnectionSecret();
        var signing = SigningSecret();
        var hash = HashSecret(32);
        var resolver = new Resolver(
            (ConnectionReference, connection),
            (SigningReference, signing),
            (RefreshReference, hash));

        var result = await BuildAsync(callback, resolver);

        Assert.True(result.IsValid);
        Assert.Equal(CommunityAuthenticatedSignInBootstrapFailure.None, result.Failure);
        var composition = Assert.IsType<
            CommunityGoogleAuthenticatedCallbackRequestComposition>(
                result.Composition);
        Assert.Equal(
            [ConnectionReference, SigningReference, RefreshReference],
            resolver.References);
        Assert.True(connection.IsDisposed);
        Assert.True(signing.IsDisposed);
        Assert.True(hash.IsDisposed);
        Assert.False(callback.IsDisposed);

        await composition.DisposeAsync();

        Assert.True(composition.IsDisposed);
        Assert.True(callback.IsDisposed);
        Assert.Equal(1, callback.DisposeCount);
    }

    [Fact]
    public async Task ClosedFakeCallbackRequiresNoDatabaseConnection()
    {
        var callback = new CallbackFlow();
        var result = await BuildAsync(callback, ValidResolver());
        await using var composition = result.Composition!;
        using var correlation = Correlation();

        await using var completion = await composition.CompleteAsync(
            Request(correlation),
            TestContext.Current.CancellationToken);

        Assert.Equal(AuthenticatedSignInCompletionStatus.Failed, completion.Status);
        Assert.Equal(1, callback.DecodedCallCount);
        Assert.False(correlation.IsDisposed);
    }

    [Fact]
    public async Task MissingConnectionDisposesCallbackBeforeReturningFailure()
    {
        var callback = new CallbackFlow();

        var result = await BuildAsync(callback, new Resolver());

        AssertFailure(
            result,
            CommunityAuthenticatedSignInBootstrapFailure
                .ConnectionSecretUnavailable);
        Assert.True(callback.IsDisposed);
        Assert.Equal(1, callback.DisposeCount);
    }

    [Fact]
    public async Task InvalidRefreshKeyClearsSecretsAndDisposesCallback()
    {
        var callback = new CallbackFlow();
        var connection = ConnectionSecret();
        var signing = SigningSecret();
        var hash = HashSecret(31);

        var result = await BuildAsync(
            callback,
            new Resolver(
                (ConnectionReference, connection),
                (SigningReference, signing),
                (RefreshReference, hash)));

        AssertFailure(
            result,
            CommunityAuthenticatedSignInBootstrapFailure.InvalidRefreshHashKey);
        Assert.True(connection.IsDisposed);
        Assert.True(signing.IsDisposed);
        Assert.True(hash.IsDisposed);
        Assert.True(callback.IsDisposed);
    }

    [Fact]
    public async Task InvalidDistinctnessDisposesTransferredCallback()
    {
        var callback = new CallbackFlow();
        var resolver = new Resolver();

        await Assert.ThrowsAsync<ArgumentException>(
            async () => await CommunityGoogleAuthenticatedCallbackRequestBootstrap
                .CreateAsync(
                    callback,
                    new MaterialSource(),
                    Intent(),
                    resolver,
                    SigningReference,
                    SigningReference,
                    TimeSpan.FromSeconds(1),
                    TimeSpan.FromSeconds(1),
                    Options(),
                    new TimeSource(),
                    new IdSource(),
                    CancellationToken.None));

        Assert.True(callback.IsDisposed);
        Assert.Empty(resolver.References);
    }

    [Fact]
    public async Task CancellationDisposesCallbackAndPartialRepository()
    {
        using var cancellation = new CancellationTokenSource();
        var callback = new CallbackFlow();
        var resolver = new Resolver(
            cancellation,
            (ConnectionReference, ConnectionSecret()));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            async () => await CommunityGoogleAuthenticatedCallbackRequestBootstrap
                .CreateAsync(
                    callback,
                    new MaterialSource(),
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

        Assert.True(callback.IsDisposed);
        Assert.Equal(2, resolver.References.Count);
    }

    [Fact]
    public async Task DiagnosticsContainNoReferencesOrSecrets()
    {
        var result = await BuildAsync(new CallbackFlow(), new Resolver());

        var text = result.ToString();

        Assert.DoesNotContain(ConnectionReference.ReferenceId, text);
        Assert.DoesNotContain(SigningReference.ReferenceId, text);
        Assert.DoesNotContain(RefreshReference.ReferenceId, text);
        Assert.Contains("Composition = [MISSING]", text);
    }

    private static ValueTask<
        CommunityGoogleAuthenticatedCallbackRequestBootstrapResult> BuildAsync(
            CallbackFlow callback,
            IProtectedConfigurationReferenceResolver resolver) =>
        CommunityGoogleAuthenticatedCallbackRequestBootstrap.CreateAsync(
            callback,
            new MaterialSource(),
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
        CommunityGoogleAuthenticatedCallbackRequestBootstrapResult result,
        CommunityAuthenticatedSignInBootstrapFailure failure)
    {
        Assert.False(result.IsValid);
        Assert.Equal(failure, result.Failure);
        Assert.Null(result.Composition);
    }

    private static CommunityGoogleCallbackRequest Request(
        ProtectedConfigurationSecret correlation) =>
        new(
            correlation,
            [
                new("state", Encode(0x11)),
                new("code", "4/final-bootstrap-code"),
            ],
            Now);

    private static ProtectedConfigurationSecret Correlation() =>
        ProtectedConfigurationSecret.Create(
            Encoding.ASCII.GetBytes(Encode(0x44)));

    private static string Encode(byte value) =>
        Convert.ToBase64String(Enumerable.Repeat(value, 32).ToArray())
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');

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

    private sealed class CallbackFlow :
        ICommunityOwnedGoogleCallbackCompletionFlow
    {
        internal bool IsDisposed { get; private set; }
        internal int DisposeCount { get; private set; }
        internal int DecodedCallCount { get; private set; }

        public ValueTask<CommunityGoogleCallbackCompletionResult> CompleteAsync(
            CommunityGoogleAuthorizationCallback callback,
            DateTimeOffset observedAt,
            CancellationToken cancellationToken) =>
            ValueTask.FromResult(Failed());

        public ValueTask<CommunityGoogleCallbackCompletionResult>
            CompleteDecodedQueryAsync(
                ProtectedConfigurationSecret callbackCorrelationReference,
                IReadOnlyList<KeyValuePair<string, string?>> parameters,
                DateTimeOffset observedAt,
                CancellationToken cancellationToken)
        {
            ObjectDisposedException.ThrowIf(IsDisposed, this);
            cancellationToken.ThrowIfCancellationRequested();
            DecodedCallCount++;
            return ValueTask.FromResult(Failed());
        }

        public void Dispose()
        {
            DisposeCount++;
            IsDisposed = true;
        }

        private static CommunityGoogleCallbackCompletionResult Failed() =>
            new(CommunityGoogleCallbackCompletionStatus.Failed, null);
    }

    private sealed class MaterialSource :
        ICommunityExternalIdentityRegistrationMaterialSource
    {
        public CommunityExternalIdentityRegistrationMaterial Create() =>
            new(Guid.NewGuid(), Guid.NewGuid());
    }

    private sealed class Resolver :
        IProtectedConfigurationReferenceResolver
    {
        private readonly Dictionary<
            ProtectedConfigurationReference,
            ProtectedConfigurationSecret> secrets;
        private readonly CancellationTokenSource? cancelOnSecond;

        internal Resolver(
            params (ProtectedConfigurationReference Reference,
                ProtectedConfigurationSecret Secret)[] values)
        {
            secrets =
                values.ToDictionary(pair => pair.Reference, pair => pair.Secret);
        }

        internal Resolver(
            CancellationTokenSource cancelOnSecond,
            params (ProtectedConfigurationReference Reference,
                ProtectedConfigurationSecret Secret)[] values) : this(values)
        {
            this.cancelOnSecond = cancelOnSecond;
        }

        internal List<ProtectedConfigurationReference> References { get; } = [];

        public ValueTask<ProtectedConfigurationSecret?> ResolveAsync(
            ProtectedConfigurationReference reference,
            CancellationToken cancellationToken)
        {
            References.Add(reference);
            if (cancelOnSecond is not null && References.Count == 2)
            {
                cancelOnSecond.Cancel();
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
