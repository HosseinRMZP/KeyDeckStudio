using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using KeyDeckStudio.Community.Api;
using KeyDeckStudio.Identity;
using Microsoft.Extensions.Configuration;

namespace KeyDeckStudio.IntegrationTests;

public sealed class CommunityGoogleAuthenticatedRuntimeStartupCoordinatorTests
{
    private static readonly DateTimeOffset Now =
        new(2026, 7, 29, 20, 0, 0, TimeSpan.Zero);
    private static readonly ProtectedConfigurationReference ProviderReference =
        Reference("community/google/runtime-startup/registration");
    private static readonly ProtectedConfigurationReference ConnectionReference =
        Reference("community/google/runtime-startup/postgresql");
    private static readonly ProtectedConfigurationReference SigningReference =
        Reference("community/google/runtime-startup/signing");
    private static readonly ProtectedConfigurationReference RefreshReference =
        Reference("community/google/runtime-startup/refresh-hash");

    [Fact]
    public async Task AdmissibleConfigurationCreatesHandlersAndTransfersComposition()
    {
        var tokenHandler = new Handler();
        var jwksHandler = new Handler();
        var factory = HandlerFactory.Returning(tokenHandler, jwksHandler);
        var resolver = ValidResolver();

        var result = await CreateAsync(
            Configuration(),
            factory,
            resolver: resolver);

        Assert.True(result.IsValid);
        Assert.NotNull(result.Composition);
        Assert.Equal(
            new Uri("https://identity.example.test/"),
            result.PublicHttpsOrigin);
        Assert.Equal(
            "1234567890-runtime-startup.apps.googleusercontent.com",
            result.ExpectedGoogleClientId);
        Assert.Equal(["token", "jwks"], factory.Calls);
        Assert.Equal(
            [ConnectionReference, SigningReference, RefreshReference],
            resolver.References);
        Assert.Equal(0, tokenHandler.RequestCount);
        Assert.Equal(0, jwksHandler.RequestCount);

        await result.Composition.DisposeAsync();

        Assert.Equal(1, tokenHandler.DisposeCount);
        Assert.Equal(1, jwksHandler.DisposeCount);
    }

    [Fact]
    public async Task DisabledConfigurationCreatesNoHandlerAndResolvesNothing()
    {
        var factory = HandlerFactory.Throwing();
        var resolver = ValidResolver();

        var result = await CreateAsync(
            new ConfigurationBuilder().Build(),
            factory,
            resolver: resolver);

        Assert.False(result.IsValid);
        Assert.Empty(factory.Calls);
        Assert.Empty(resolver.References);
    }

    [Fact]
    public async Task MalformedConfigurationCreatesNoHandlerAndResolvesNothing()
    {
        var values = ConfigurationValues();
        values["KeyDeckStudio:Identity:Unexpected"] = "value";
        var factory = HandlerFactory.Throwing();
        var resolver = ValidResolver();

        var result = await CreateAsync(
            Configuration(values),
            factory,
            resolver: resolver);

        Assert.False(result.IsValid);
        Assert.Empty(factory.Calls);
        Assert.Empty(resolver.References);
    }

    [Fact]
    public async Task MissingRuntimePortCreatesNoHandler()
    {
        var factory = HandlerFactory.Throwing();

        var result = await CreateAsync(
            Configuration(),
            factory,
            omitMaterialSource: true);

        Assert.False(result.IsValid);
        Assert.Empty(factory.Calls);
    }

    [Fact]
    public async Task NullTokenHandlerFailsClosedWithoutCreatingJwksHandler()
    {
        var factory = new HandlerFactory(
            _ => ValueTask.FromResult<HttpMessageHandler>(null!),
            _ => throw new InvalidOperationException("must not run"));

        var result = await CreateAsync(Configuration(), factory);

        Assert.False(result.IsValid);
        Assert.Equal(["token"], factory.Calls);
    }

    [Fact]
    public async Task NullJwksHandlerDisposesCreatedTokenHandler()
    {
        var tokenHandler = new Handler();
        var factory = new HandlerFactory(
            _ => ValueTask.FromResult<HttpMessageHandler>(tokenHandler),
            _ => ValueTask.FromResult<HttpMessageHandler>(null!));

        var result = await CreateAsync(Configuration(), factory);

        Assert.False(result.IsValid);
        Assert.Equal(["token", "jwks"], factory.Calls);
        Assert.Equal(1, tokenHandler.DisposeCount);
    }

    [Fact]
    public async Task JwksFactoryFailureDisposesCreatedTokenHandler()
    {
        var tokenHandler = new Handler();
        var factory = new HandlerFactory(
            _ => ValueTask.FromResult<HttpMessageHandler>(tokenHandler),
            _ => throw new OperationCanceledException());

        await Assert.ThrowsAsync<OperationCanceledException>(
            () => CreateAsync(Configuration(), factory).AsTask());

        Assert.Equal(["token", "jwks"], factory.Calls);
        Assert.Equal(1, tokenHandler.DisposeCount);
    }

    [Fact]
    public async Task CancellationAfterTokenCreationSkipsJwksAndDisposesToken()
    {
        var tokenHandler = new Handler();
        using var cancellation = new CancellationTokenSource();
        var factory = new HandlerFactory(
            _ =>
            {
                cancellation.Cancel();
                return ValueTask.FromResult<HttpMessageHandler>(tokenHandler);
            },
            _ => throw new InvalidOperationException("must not run"));

        await Assert.ThrowsAsync<OperationCanceledException>(
            () => CreateAsync(
                Configuration(),
                factory,
                cancellationToken: cancellation.Token).AsTask());

        Assert.Equal(["token"], factory.Calls);
        Assert.Equal(1, tokenHandler.DisposeCount);
    }

    [Fact]
    public async Task DownstreamBootstrapFailureDisposesBothHandlers()
    {
        var tokenHandler = new Handler();
        var jwksHandler = new Handler();
        var factory = HandlerFactory.Returning(tokenHandler, jwksHandler);
        var resolver = new Resolver(
            (SigningReference, SigningSecret()),
            (RefreshReference, HashSecret()));

        var result = await CreateAsync(
            Configuration(),
            factory,
            resolver: resolver);

        Assert.False(result.IsValid);
        Assert.Equal([ConnectionReference], resolver.References);
        Assert.Equal(1, tokenHandler.DisposeCount);
        Assert.Equal(1, jwksHandler.DisposeCount);
    }

    private static ValueTask<
        CommunityGoogleAuthenticatedRuntimeBootstrapResult> CreateAsync(
            IConfiguration configuration,
            HandlerFactory factory,
            ICommunityExternalIdentityRegistrationMaterialSource? materialSource =
                null,
            Resolver? resolver = null,
            bool omitMaterialSource = false,
            CancellationToken? cancellationToken = null) =>
        CommunityGoogleAuthenticatedRuntimeStartupCoordinator.CreateAsync(
            configuration,
            factory,
            omitMaterialSource ? null : materialSource ?? new MaterialSource(),
            resolver ?? ValidResolver(),
            new TimeSource(),
            new IdSource(),
            new FixedTimeProvider(Now),
            new EntropySource(),
            cancellationToken ?? TestContext.Current.CancellationToken);

    private static IConfiguration Configuration(
        Dictionary<string, string?>? values = null) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(values ?? ConfigurationValues())
            .Build();

    private static Dictionary<string, string?> ConfigurationValues() =>
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["KeyDeckStudio:Identity:Version"] = "1",
            ["KeyDeckStudio:Identity:AccountsEnabled"] = "true",
            ["KeyDeckStudio:Identity:TokenIssuanceEnabled"] = "true",
            ["KeyDeckStudio:Identity:ExternalProviderEnabled"] = "true",
            ["KeyDeckStudio:Identity:AuthorizationCallbacksEnabled"] = "true",
            ["KeyDeckStudio:Identity:SigningKeyReferenceKind"] =
                "ManagedSecretStore",
            ["KeyDeckStudio:Identity:SigningKeyReferenceId"] =
                SigningReference.ReferenceId,
            ["KeyDeckStudio:Identity:ProviderRegistrationReferenceKind"] =
                "ManagedSecretStore",
            ["KeyDeckStudio:Identity:ProviderRegistrationReferenceId"] =
                ProviderReference.ReferenceId,
            ["KeyDeckStudio:Identity:PublicHttpsOrigin"] =
                "https://identity.example.test/",
            ["KeyDeckStudio:IdentityPersistence:Version"] = "1",
            ["KeyDeckStudio:IdentityPersistence:Provider"] = "PostgreSql",
            ["KeyDeckStudio:IdentityPersistence:ConnectionReferenceKind"] =
                "ManagedSecretStore",
            ["KeyDeckStudio:IdentityPersistence:ConnectionReferenceId"] =
                ConnectionReference.ReferenceId,
            ["KeyDeckStudio:IdentityPersistence:CommandTimeoutSeconds"] = "5",
            ["KeyDeckStudio:IdentityPersistence:MaximumPoolSize"] = "10",
            ["KeyDeckStudio:GoogleAuthenticatedRuntimeActivation:Version"] = "2",
            ["KeyDeckStudio:GoogleAuthenticatedRuntimeActivation:" +
                "ExpectedGoogleClientId"] =
                "1234567890-runtime-startup.apps.googleusercontent.com",
            ["KeyDeckStudio:GoogleAuthenticatedRuntimeActivation:" +
                "AccessTokenIssuer"] = "https://identity.example.test/",
            ["KeyDeckStudio:GoogleAuthenticatedRuntimeActivation:" +
                "AccessTokenAudience"] = "https://api.example.test/",
            ["KeyDeckStudio:GoogleAuthenticatedRuntimeActivation:" +
                "AccessTokenSigningKeyId"] = "signing_key_01",
            ["KeyDeckStudio:GoogleAuthenticatedRuntimeActivation:" +
                "ProviderRegistrationReferenceKind"] = "ManagedSecretStore",
            ["KeyDeckStudio:GoogleAuthenticatedRuntimeActivation:" +
                "ProviderRegistrationReferenceId"] =
                ProviderReference.ReferenceId,
            ["KeyDeckStudio:GoogleAuthenticatedRuntimeActivation:" +
                "ConnectionReferenceKind"] = "ManagedSecretStore",
            ["KeyDeckStudio:GoogleAuthenticatedRuntimeActivation:" +
                "ConnectionReferenceId"] = ConnectionReference.ReferenceId,
            ["KeyDeckStudio:GoogleAuthenticatedRuntimeActivation:" +
                "SigningKeyReferenceKind"] = "ManagedSecretStore",
            ["KeyDeckStudio:GoogleAuthenticatedRuntimeActivation:" +
                "SigningKeyReferenceId"] = SigningReference.ReferenceId,
            ["KeyDeckStudio:GoogleAuthenticatedRuntimeActivation:" +
                "RefreshHashKeyReferenceKind"] = "ManagedSecretStore",
            ["KeyDeckStudio:GoogleAuthenticatedRuntimeActivation:" +
                "RefreshHashKeyReferenceId"] = RefreshReference.ReferenceId,
            ["KeyDeckStudio:GoogleAuthenticatedRuntimeActivation:" +
                "RegistrationResolutionTimeoutMilliseconds"] = "1000",
            ["KeyDeckStudio:GoogleAuthenticatedRuntimeActivation:" +
                "TokenRequestTimeoutMilliseconds"] = "1000",
            ["KeyDeckStudio:GoogleAuthenticatedRuntimeActivation:" +
                "JwksRequestTimeoutMilliseconds"] = "1000",
            ["KeyDeckStudio:GoogleAuthenticatedRuntimeActivation:" +
                "ConnectionResolutionTimeoutMilliseconds"] = "1000",
            ["KeyDeckStudio:GoogleAuthenticatedRuntimeActivation:" +
                "KeyResolutionTimeoutMilliseconds"] = "1000",
        };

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

    private sealed class HandlerFactory(
        Func<CancellationToken, ValueTask<HttpMessageHandler>> createToken,
        Func<CancellationToken, ValueTask<HttpMessageHandler>> createJwks) :
        ICommunityGoogleAuthenticatedRuntimeHandlerFactory
    {
        internal List<string> Calls { get; } = [];

        public ValueTask<HttpMessageHandler> CreateTokenEndpointHandlerAsync(
            CancellationToken cancellationToken)
        {
            Calls.Add("token");
            return createToken(cancellationToken);
        }

        public ValueTask<HttpMessageHandler> CreateJwksHandlerAsync(
            CancellationToken cancellationToken)
        {
            Calls.Add("jwks");
            return createJwks(cancellationToken);
        }

        internal static HandlerFactory Returning(
            HttpMessageHandler token,
            HttpMessageHandler jwks) =>
            new(
                _ => ValueTask.FromResult(token),
                _ => ValueTask.FromResult(jwks));

        internal static HandlerFactory Throwing() =>
            new(
                _ => throw new InvalidOperationException("must not run"),
                _ => throw new InvalidOperationException("must not run"));
    }

    private sealed class Handler : HttpMessageHandler
    {
        internal int RequestCount { get; private set; }
        internal int DisposeCount { get; private set; }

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

    private sealed class Resolver(
        params (ProtectedConfigurationReference Reference,
            ProtectedConfigurationSecret Secret)[] values) :
        IProtectedConfigurationReferenceResolver
    {
        private readonly Dictionary<
            ProtectedConfigurationReference,
            ProtectedConfigurationSecret> secrets =
            values.ToDictionary(pair => pair.Reference, pair => pair.Secret);

        internal List<ProtectedConfigurationReference> References { get; } = [];

        public ValueTask<ProtectedConfigurationSecret?> ResolveAsync(
            ProtectedConfigurationReference reference,
            CancellationToken cancellationToken)
        {
            References.Add(reference);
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
