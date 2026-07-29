using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using KeyDeckStudio.Community.Api;
using KeyDeckStudio.Identity;

namespace KeyDeckStudio.IntegrationTests;

public sealed class CommunityGoogleAuthenticatedRuntimeBootstrapTests
{
    private static readonly DateTimeOffset Now =
        new(2026, 7, 29, 18, 0, 0, TimeSpan.Zero);
    private static readonly ProtectedConfigurationReference ProviderReference =
        Reference("community/google/runtime-bootstrap/registration");
    private static readonly ProtectedConfigurationReference ConnectionReference =
        Reference("community/google/runtime-bootstrap/postgresql");
    private static readonly ProtectedConfigurationReference SigningReference =
        Reference("community/google/runtime-bootstrap/signing");
    private static readonly ProtectedConfigurationReference RefreshReference =
        Reference("community/google/runtime-bootstrap/refresh-hash");

    [Fact]
    public async Task AdmissiblePlanTransfersOneOwnedFinalComposition()
    {
        var tokenHandler = new Handler();
        var jwksHandler = new Handler();
        var resolver = ValidResolver();

        var result = await CreateAsync(
            Plan(),
            tokenHandler,
            jwksHandler,
            new MaterialSource(),
            resolver);

        Assert.True(result.IsValid);
        Assert.Equal(
            new Uri("https://identity.example.test/"),
            result.PublicHttpsOrigin);
        Assert.Equal(
            "1234567890-runtime-bootstrap.apps.googleusercontent.com",
            result.ExpectedGoogleClientId);
        var composition = Assert.IsType<
            CommunityGooglePreparationAuthenticatedCallbackComposition>(
                result.Composition);
        Assert.Equal(
            [ConnectionReference, SigningReference, RefreshReference],
            resolver.References);
        using var preparation = Assert.IsType<
            CommunityGoogleAuthorizationPreparationResult>(
                await composition.PrepareAsync(
                    PreparationRequest(),
                    TestContext.Current.CancellationToken));
        Assert.Contains(
            "client_id=1234567890-runtime-bootstrap.apps.googleusercontent.com",
            preparation.AuthorizationUri.Query,
            StringComparison.Ordinal);
        Assert.Equal(0, tokenHandler.RequestCount);
        Assert.Equal(0, jwksHandler.RequestCount);

        await composition.DisposeAsync();

        Assert.Equal(1, tokenHandler.DisposeCount);
        Assert.Equal(1, jwksHandler.DisposeCount);
    }

    [Fact]
    public async Task DisabledPlanDisposesHandlersBeforeResolution()
    {
        var tokenHandler = new Handler();
        var jwksHandler = new Handler();
        var resolver = new Resolver();

        var result = await CreateAsync(
            CommunityGoogleAuthenticatedRuntimeActivationPlan.Disabled,
            tokenHandler,
            jwksHandler,
            new MaterialSource(),
            resolver);

        Assert.False(result.IsValid);
        Assert.Null(result.Composition);
        Assert.Empty(resolver.References);
        Assert.Equal(1, tokenHandler.DisposeCount);
        Assert.Equal(1, jwksHandler.DisposeCount);
    }

    [Fact]
    public async Task DisabledPlanWithAliasedHandlersDisposesExactlyOnce()
    {
        var handler = new Handler();
        var resolver = new Resolver();

        var result = await CreateAsync(
            CommunityGoogleAuthenticatedRuntimeActivationPlan.Disabled,
            handler,
            handler,
            new MaterialSource(),
            resolver);

        Assert.False(result.IsValid);
        Assert.Empty(resolver.References);
        Assert.Equal(1, handler.DisposeCount);
    }

    [Fact]
    public async Task MissingPortDisposesHandlersBeforeResolution()
    {
        var tokenHandler = new Handler();
        var jwksHandler = new Handler();
        var resolver = new Resolver();

        var result = await CreateAsync(
            Plan(),
            tokenHandler,
            jwksHandler,
            materialSource: null,
            resolver);

        Assert.False(result.IsValid);
        Assert.Empty(resolver.References);
        Assert.Equal(1, tokenHandler.DisposeCount);
        Assert.Equal(1, jwksHandler.DisposeCount);
    }

    [Fact]
    public async Task DownstreamFailurePreservesFinalBuilderCleanup()
    {
        var tokenHandler = new Handler();
        var jwksHandler = new Handler();
        var resolver = new Resolver();

        var result = await CreateAsync(
            Plan(),
            tokenHandler,
            jwksHandler,
            new MaterialSource(),
            resolver);

        Assert.False(result.IsValid);
        Assert.Equal([ConnectionReference], resolver.References);
        Assert.Equal(1, tokenHandler.DisposeCount);
        Assert.Equal(1, jwksHandler.DisposeCount);
    }

    [Fact]
    public async Task CancellationPreservesPartialBuilderCleanup()
    {
        using var cancellation = new CancellationTokenSource();
        var tokenHandler = new Handler();
        var jwksHandler = new Handler();
        var resolver = new Resolver(
            cancellation,
            (ConnectionReference, ConnectionSecret()));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            async () => await CreateAsync(
                Plan(),
                tokenHandler,
                jwksHandler,
                new MaterialSource(),
                resolver,
                cancellation.Token));

        Assert.Equal(2, resolver.References.Count);
        Assert.Equal(1, tokenHandler.DisposeCount);
        Assert.Equal(1, jwksHandler.DisposeCount);
    }

    [Fact]
    public void DiagnosticsExposeNoPlanOrCompositionDetails()
    {
        var result =
            CommunityGoogleAuthenticatedRuntimeBootstrapResult.Invalid();

        var text = result.ToString();

        Assert.DoesNotContain("runtime-bootstrap", text);
        Assert.DoesNotContain("identity.example.test", text);
    }

    private static ValueTask<
        CommunityGoogleAuthenticatedRuntimeBootstrapResult> CreateAsync(
            CommunityGoogleAuthenticatedRuntimeActivationPlan plan,
            Handler tokenHandler,
            Handler jwksHandler,
            ICommunityExternalIdentityRegistrationMaterialSource? materialSource,
            Resolver resolver,
            CancellationToken? cancellationToken = null) =>
        CommunityGoogleAuthenticatedRuntimeBootstrap.CreateAsync(
            plan,
            tokenHandler,
            jwksHandler,
            materialSource,
            resolver,
            new TimeSource(),
            new IdSource(),
            new FixedTimeProvider(Now),
            new EntropySource(),
            cancellationToken ?? TestContext.Current.CancellationToken);

    private static CommunityGoogleAuthenticatedRuntimeActivationPlan Plan() =>
        CommunityGoogleAuthenticatedRuntimeActivationAdmission.Evaluate(
            Capability(),
            Persistence(),
            Activation());

    private static IdentityCapabilityConfiguration Capability() =>
        new(
            IdentityContractValidator.CurrentVersion,
            AccountsEnabled: true,
            RepositoryReady: false,
            TokenIssuanceEnabled: true,
            SigningReference,
            ExternalProviderEnabled: true,
            ProviderReference,
            AuthorizationCallbacksEnabled: true,
            new Uri("https://identity.example.test/"),
            MigrationsCurrent: false);

    private static CommunityIdentityPersistenceIntentConfiguration
        Persistence() =>
        new(
            CommunityIdentityPersistenceIntentConfigurationLoader.CurrentVersion,
            CommunityIdentityPersistenceProvider.PostgreSql,
            ConnectionReference,
            CommandTimeoutSeconds: 5,
            MaximumPoolSize: 10);

    private static CommunityGoogleAuthenticatedRuntimeActivationIntent
        Activation() =>
        new(
            CommunityGoogleAuthenticatedRuntimeActivationIntentLoader
                .CurrentVersion,
            "1234567890-runtime-bootstrap.apps.googleusercontent.com",
            new Uri("https://identity.example.test/"),
            new Uri("https://api.example.test/"),
            "signing_key_01",
            ProviderReference,
            ConnectionReference,
            SigningReference,
            RefreshReference,
            TimeSpan.FromSeconds(1),
            TimeSpan.FromSeconds(1),
            TimeSpan.FromSeconds(1),
            TimeSpan.FromSeconds(1),
            TimeSpan.FromSeconds(1));

    private static CommunityGoogleAuthorizationPreparationRequest
        PreparationRequest() =>
        new(
            new Uri("https://identity.example.test/"),
            "1234567890-runtime-bootstrap.apps.googleusercontent.com",
            new Uri("http://127.0.0.1:49152/callback/runtime-bootstrap"),
            new PkceChallenge(
                IdentityContractValidator.CurrentVersion,
                PkceChallengeMethod.S256,
                Encode(0x22)));

    private static string Encode(byte value) =>
        Convert.ToBase64String(Enumerable.Repeat(value, 32).ToArray())
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');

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
