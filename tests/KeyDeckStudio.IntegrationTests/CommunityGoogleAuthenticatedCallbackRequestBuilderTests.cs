using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using KeyDeckStudio.Community.Api;
using KeyDeckStudio.Identity;

namespace KeyDeckStudio.IntegrationTests;

public sealed class CommunityGoogleAuthenticatedCallbackRequestBuilderTests
{
    private static readonly DateTimeOffset Now =
        new(2026, 7, 29, 15, 0, 0, TimeSpan.Zero);
    private static readonly ProtectedConfigurationReference RegistrationReference =
        Reference("community/google-final-builder/registration");
    private static readonly ProtectedConfigurationReference ConnectionReference =
        Reference("community/google-final-builder/postgresql");
    private static readonly ProtectedConfigurationReference SigningReference =
        Reference("community/google-final-builder/signing");
    private static readonly ProtectedConfigurationReference RefreshReference =
        Reference("community/google-final-builder/refresh-hash");

    [Fact]
    public async Task FourDistinctReferencesReturnOneFullyOwnedComposition()
    {
        var tokenHandler = new Handler();
        var jwksHandler = new Handler();
        var resolver = ValidResolver();

        var result = await BuildAsync(tokenHandler, jwksHandler, resolver);

        Assert.True(result.IsValid);
        Assert.Equal(CommunityAuthenticatedSignInBootstrapFailure.None, result.Failure);
        var composition = Assert.IsType<
            CommunityGooglePreparationAuthenticatedCallbackComposition>(
                result.Composition);
        Assert.Equal(
            [ConnectionReference, SigningReference, RefreshReference],
            resolver.References);
        Assert.False(tokenHandler.IsDisposed);
        Assert.False(jwksHandler.IsDisposed);

        using var preparation = Assert.IsType<
            CommunityGoogleAuthorizationPreparationResult>(
                await composition.PrepareAsync(
                    PreparationRequest(),
                    TestContext.Current.CancellationToken));
        Assert.Equal(0, tokenHandler.RequestCount);
        Assert.Equal(0, jwksHandler.RequestCount);

        await composition.DisposeAsync();

        Assert.True(tokenHandler.IsDisposed);
        Assert.True(jwksHandler.IsDisposed);
        Assert.Equal(1, tokenHandler.DisposeCount);
        Assert.Equal(1, jwksHandler.DisposeCount);
    }

    [Fact]
    public async Task PreparedProviderDenialIsSingleUseTokenFreeAndOffline()
    {
        var tokenHandler = new Handler();
        var jwksHandler = new Handler();
        var result = await BuildAsync(
            tokenHandler,
            jwksHandler,
            ValidResolver());
        Assert.True(result.IsValid);
        await using var composition = Assert.IsType<
            CommunityGooglePreparationAuthenticatedCallbackComposition>(
                result.Composition);
        var preparation = Assert.IsType<
            CommunityGoogleAuthorizationPreparationResult>(
                await composition.PrepareAsync(
                    PreparationRequest(),
                    TestContext.Current.CancellationToken));
        var correlation = preparation.CallbackCorrelationReference;
        var parameters = new[]
        {
            new KeyValuePair<string, string?>(
                "state",
                QueryValue(preparation.AuthorizationUri, "state")),
            new KeyValuePair<string, string?>("error", "access_denied"),
        };

        await using var first = await composition.CompleteAsync(
            new CommunityGoogleCallbackRequest(correlation, parameters, Now),
            TestContext.Current.CancellationToken);
        await using var replay = await composition.CompleteAsync(
            new CommunityGoogleCallbackRequest(correlation, parameters, Now),
            TestContext.Current.CancellationToken);

        Assert.Equal(AuthenticatedSignInCompletionStatus.Failed, first.Status);
        Assert.Equal(0, first.AccessTokenLength);
        Assert.Equal(0, first.RefreshCredentialLength);
        Assert.Equal(AuthenticatedSignInCompletionStatus.Failed, replay.Status);
        Assert.Equal(0, replay.AccessTokenLength);
        Assert.Equal(0, replay.RefreshCredentialLength);
        Assert.False(correlation.IsDisposed);
        Assert.Equal(0, tokenHandler.RequestCount);
        Assert.Equal(0, jwksHandler.RequestCount);

        preparation.Dispose();
        Assert.True(correlation.IsDisposed);
    }

    [Fact]
    public async Task ClosedCallbackUsesNoHttpAndOpensNoConnection()
    {
        var tokenHandler = new Handler();
        var jwksHandler = new Handler();
        var result = await BuildAsync(
            tokenHandler,
            jwksHandler,
            ValidResolver());
        await using var composition = result.Composition!;
        using var correlation = Correlation();

        await using var completion = await composition.CompleteAsync(
            Request(correlation),
            TestContext.Current.CancellationToken);

        Assert.Equal(AuthenticatedSignInCompletionStatus.Failed, completion.Status);
        Assert.Equal(0, tokenHandler.RequestCount);
        Assert.Equal(0, jwksHandler.RequestCount);
        Assert.False(correlation.IsDisposed);
    }

    [Fact]
    public async Task InvalidPersistenceDisposesHandlersBeforeResolution()
    {
        var tokenHandler = new Handler();
        var jwksHandler = new Handler();
        var resolver = new Resolver();

        var result = await CommunityGoogleAuthenticatedCallbackRequestBuilder
            .CreateAsync(
                tokenHandler,
                jwksHandler,
                new MaterialSource(),
                Intent() with { ConnectionReference = null },
                resolver,
                RegistrationReference,
                SigningReference,
                RefreshReference,
                "1234567890-final-builder.apps.googleusercontent.com",
                TimeSpan.FromSeconds(1),
                TimeSpan.FromSeconds(1),
                TimeSpan.FromSeconds(1),
                TimeSpan.FromSeconds(1),
                TimeSpan.FromSeconds(1),
                Options(),
                new TimeSource(),
                new IdSource(),
                TimeProvider.System,
                new EntropySource(),
                CancellationToken.None);

        Assert.False(result.IsValid);
        Assert.Equal(
            CommunityAuthenticatedSignInBootstrapFailure.InvalidPersistenceIntent,
            result.Failure);
        Assert.True(tokenHandler.IsDisposed);
        Assert.True(jwksHandler.IsDisposed);
        Assert.Empty(resolver.References);
    }

    [Fact]
    public async Task AliasedHandlersFailClosedAndDisposeExactlyOnce()
    {
        var handler = new Handler();
        var resolver = ValidResolver();

        var result = await BuildAsync(handler, handler, resolver);

        Assert.False(result.IsValid);
        Assert.Equal(
            CommunityAuthenticatedSignInBootstrapFailure.CompositionUnavailable,
            result.Failure);
        Assert.Equal(1, handler.DisposeCount);
        Assert.Empty(resolver.References);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public async Task RegistrationReferenceMustBeDistinct(int duplicate)
    {
        var tokenHandler = new Handler();
        var jwksHandler = new Handler();
        var registration = duplicate switch
        {
            0 => ConnectionReference,
            1 => SigningReference,
            _ => RefreshReference,
        };
        var resolver = new Resolver();

        await Assert.ThrowsAsync<ArgumentException>(
            async () => await BuildAsync(
                tokenHandler,
                jwksHandler,
                resolver,
                registration));

        Assert.True(tokenHandler.IsDisposed);
        Assert.True(jwksHandler.IsDisposed);
        Assert.Empty(resolver.References);
    }

    [Fact]
    public async Task InvalidCallbackTimeoutDisposesBothHandlers()
    {
        var tokenHandler = new Handler();
        var jwksHandler = new Handler();

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            async () => await BuildAsync(
                tokenHandler,
                jwksHandler,
                ValidResolver(),
                tokenRequestTimeout: TimeSpan.Zero));

        Assert.True(tokenHandler.IsDisposed);
        Assert.True(jwksHandler.IsDisposed);
    }

    [Fact]
    public async Task MissingConnectionDisposesCreatedCallbackFlow()
    {
        var tokenHandler = new Handler();
        var jwksHandler = new Handler();

        var result = await BuildAsync(
            tokenHandler,
            jwksHandler,
            new Resolver());

        Assert.False(result.IsValid);
        Assert.Equal(
            CommunityAuthenticatedSignInBootstrapFailure
                .ConnectionSecretUnavailable,
            result.Failure);
        Assert.True(tokenHandler.IsDisposed);
        Assert.True(jwksHandler.IsDisposed);
    }

    [Fact]
    public async Task CancellationReleasesHandlersAndPartialSignIn()
    {
        using var cancellation = new CancellationTokenSource();
        var tokenHandler = new Handler();
        var jwksHandler = new Handler();
        var resolver = new Resolver(
            cancellation,
            (ConnectionReference, ConnectionSecret()));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            async () => await BuildAsync(
                tokenHandler,
                jwksHandler,
                resolver,
                cancellationToken: cancellation.Token));

        Assert.True(tokenHandler.IsDisposed);
        Assert.True(jwksHandler.IsDisposed);
        Assert.Equal(2, resolver.References.Count);
    }

    private static ValueTask<
        CommunityGooglePreparationAuthenticatedCallbackBuildResult> BuildAsync(
            Handler tokenHandler,
            Handler jwksHandler,
            IProtectedConfigurationReferenceResolver resolver,
            ProtectedConfigurationReference? registrationReference = null,
            TimeSpan? tokenRequestTimeout = null,
            CancellationToken? cancellationToken = null)
    {
        return CommunityGoogleAuthenticatedCallbackRequestBuilder.CreateAsync(
            tokenHandler,
            jwksHandler,
            new MaterialSource(),
            Intent(),
            resolver,
            registrationReference ?? RegistrationReference,
            SigningReference,
            RefreshReference,
            "1234567890-final-builder.apps.googleusercontent.com",
            TimeSpan.FromSeconds(1),
            tokenRequestTimeout ?? TimeSpan.FromSeconds(1),
            TimeSpan.FromSeconds(1),
            TimeSpan.FromSeconds(1),
            TimeSpan.FromSeconds(1),
            Options(),
            new TimeSource(),
            new IdSource(),
            new FixedTimeProvider(Now),
            new EntropySource(),
            cancellationToken ?? TestContext.Current.CancellationToken);
    }

    private static CommunityGoogleAuthorizationPreparationRequest
        PreparationRequest() =>
        new(
            new Uri("https://identity.keydeck.example/"),
            "1234567890-final-builder.apps.googleusercontent.com",
            new Uri("http://127.0.0.1:49152/callback/final-builder"),
            new PkceChallenge(
                IdentityContractValidator.CurrentVersion,
                PkceChallengeMethod.S256,
                Encode(0x22)));

    private static CommunityGoogleCallbackRequest Request(
        ProtectedConfigurationSecret correlation) =>
        new(
            correlation,
            [
                new("state", Encode(0x11)),
                new("code", "4/four-reference-builder-code"),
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

    private static string QueryValue(Uri uri, string name)
    {
        foreach (var field in uri.Query.TrimStart('?').Split('&'))
        {
            var separator = field.IndexOf('=');
            if (separator > 0 &&
                string.Equals(
                    Uri.UnescapeDataString(field[..separator]),
                    name,
                    StringComparison.Ordinal))
            {
                return Uri.UnescapeDataString(field[(separator + 1)..]);
            }
        }

        throw new InvalidOperationException("Expected query value is missing.");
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
            (RefreshReference, HashSecret()));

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

    private static ProtectedConfigurationSecret HashSecret()
    {
        var bytes = RandomNumberGenerator.GetBytes(32);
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

    private sealed class Handler : HttpMessageHandler
    {
        internal bool IsDisposed { get; private set; }
        internal int DisposeCount { get; private set; }
        internal int RequestCount { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            RequestCount++;
            return Task.FromResult(
                new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                DisposeCount++;
                IsDisposed = true;
            }

            base.Dispose(disposing);
        }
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

    private sealed class EntropySource :
        ICommunityGoogleAuthorizationEntropySource
    {
        private byte next = 1;

        public void Fill(Span<byte> destination)
        {
            destination.Fill(next);
            next++;
        }
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
