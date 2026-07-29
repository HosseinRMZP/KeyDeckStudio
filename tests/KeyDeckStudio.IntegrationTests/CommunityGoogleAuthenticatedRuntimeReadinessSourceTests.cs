using System.Security.Cryptography;
using System.Text;
using KeyDeckStudio.Community.Api;
using KeyDeckStudio.Identity;

namespace KeyDeckStudio.IntegrationTests;

public sealed class CommunityGoogleAuthenticatedRuntimeReadinessSourceTests
{
    private static readonly DateTimeOffset Now =
        new(2026, 7, 29, 23, 30, 0, TimeSpan.Zero);
    private static readonly ProtectedConfigurationReference Provider =
        Reference("community/google/readiness-source/provider");
    private static readonly ProtectedConfigurationReference Connection =
        Reference("community/google/readiness-source/connection");
    private static readonly ProtectedConfigurationReference Signing =
        Reference("community/google/readiness-source/signing");
    private static readonly ProtectedConfigurationReference Refresh =
        Reference("community/google/readiness-source/refresh");

    [Fact]
    public async Task ExactFourReferencesAndSchemaProduceDisposableEvidence()
    {
        var created = new List<ProtectedConfigurationSecret>();
        var resolver = new Resolver(
            (reference, _) =>
            {
                var secret = ValidSecret(reference);
                created.Add(secret);
                return ValueTask.FromResult<ProtectedConfigurationSecret?>(
                    secret);
            });
        var probe = new Probe(new(true, true));

        var evidence = await Source(resolver, probe).ReadAsync(
            TestContext.Current.CancellationToken);

        Assert.True(evidence.RepositoryReady);
        Assert.True(evidence.MigrationsCurrent);
        Assert.Equal(Provider, evidence.ProviderRegistrationReference);
        Assert.Equal(Connection, evidence.ConnectionReference);
        Assert.Equal(Signing, evidence.SigningKeyReference);
        Assert.Equal(Refresh, evidence.RefreshHashKeyReference);
        Assert.Equal([Provider, Connection, Signing, Refresh], resolver.Calls);
        Assert.Equal(1, probe.Calls);
        Assert.All(created, secret => Assert.True(secret.IsDisposed));
    }

    [Theory]
    [InlineData("provider")]
    [InlineData("connection")]
    [InlineData("signing")]
    [InlineData("refresh")]
    public async Task MissingReferenceFailsClosedAndSkipsSchema(string missing)
    {
        var resolver = new Resolver(
            (reference, _) => ValueTask.FromResult(
                ReferenceName(reference) == missing
                    ? null
                    : ValidSecret(reference)));
        var probe = new Probe(new(true, true));

        var evidence = await Source(resolver, probe).ReadAsync(
            TestContext.Current.CancellationToken);

        Assert.Same(
            CommunityGoogleAuthenticatedRuntimeReadinessEvidence.Unavailable,
            evidence);
        Assert.Equal(0, probe.Calls);
    }

    [Theory]
    [InlineData("provider")]
    [InlineData("signing")]
    [InlineData("refresh")]
    public async Task InvalidTypedPayloadFailsClosed(string invalid)
    {
        var resolver = new Resolver(
            (reference, _) => ValueTask.FromResult<
                ProtectedConfigurationSecret?>(
                ReferenceName(reference) == invalid
                    ? Secret("invalid")
                    : ValidSecret(reference)));
        var probe = new Probe(new(true, true));

        var evidence = await Source(resolver, probe).ReadAsync(
            TestContext.Current.CancellationToken);

        Assert.Same(
            CommunityGoogleAuthenticatedRuntimeReadinessEvidence.Unavailable,
            evidence);
        Assert.Equal(0, probe.Calls);
    }

    [Fact]
    public async Task SchemaStateIsPreservedForPureAdmission()
    {
        var evidence = await Source(
                Resolver.Valid(),
                new Probe(new(true, false)))
            .ReadAsync(TestContext.Current.CancellationToken);

        Assert.True(evidence.RepositoryReady);
        Assert.False(evidence.MigrationsCurrent);
        Assert.False(
            CommunityGoogleAuthenticatedRuntimeReadinessAdmission.Evaluate(
                Plan(),
                evidence,
                Now).IsReady);
    }

    [Fact]
    public async Task InternalTimeoutReturnsUnavailableAndClearsLateValues()
    {
        var resolver = new Resolver(
            async (_, cancellationToken) =>
            {
                await Task.Delay(
                    Timeout.InfiniteTimeSpan,
                    cancellationToken);
                return null;
            });

        var evidence = await Source(
                resolver,
                new Probe(new(true, true)),
                TimeSpan.FromMilliseconds(20))
            .ReadAsync(TestContext.Current.CancellationToken);

        Assert.Same(
            CommunityGoogleAuthenticatedRuntimeReadinessEvidence.Unavailable,
            evidence);
    }

    [Fact]
    public async Task CallerCancellationPropagates()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => Source(
                    Resolver.Valid(),
                    new Probe(new(true, true)))
                .ReadAsync(cancellation.Token).AsTask());
    }

    [Fact]
    public async Task ProbeFailureReturnsUnavailableAndSecretsAreCleared()
    {
        var created = new List<ProtectedConfigurationSecret>();
        var resolver = new Resolver(
            (reference, _) =>
            {
                var secret = ValidSecret(reference);
                created.Add(secret);
                return ValueTask.FromResult<ProtectedConfigurationSecret?>(
                    secret);
            });

        var evidence = await Source(resolver, new Probe(exception: true))
            .ReadAsync(TestContext.Current.CancellationToken);

        Assert.Same(
            CommunityGoogleAuthenticatedRuntimeReadinessEvidence.Unavailable,
            evidence);
        Assert.All(created, secret => Assert.True(secret.IsDisposed));
    }

    [Fact]
    public void BoundsPlanAndDiagnosticsFailClosed()
    {
        Assert.Throws<ArgumentException>(
            () => new CommunityGoogleAuthenticatedRuntimeReadinessSource(
                CommunityGoogleAuthenticatedRuntimeActivationPlan.Disabled,
                Resolver.Valid(),
                new Probe(new(true, true)),
                new FixedTimeProvider(Now),
                TimeSpan.FromSeconds(1),
                TimeSpan.FromMinutes(1)));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => Source(
                Resolver.Valid(),
                new Probe(new(true, true)),
                TimeSpan.Zero));
        Assert.Equal(
            "CommunityGoogleAuthenticatedRuntimeReadinessSource { " +
            "References = [REDACTED], Bounds = [BOUNDED], " +
            "Resolver = [REDACTED], Probe = [REDACTED] }",
            Source(
                Resolver.Valid(),
                new Probe(new(true, true))).ToString());
    }

    private static CommunityGoogleAuthenticatedRuntimeReadinessSource Source(
        Resolver resolver,
        Probe probe,
        TimeSpan? timeout = null) =>
        new(
            Plan(),
            resolver,
            probe,
            new FixedTimeProvider(Now),
            timeout ?? TimeSpan.FromSeconds(1),
            TimeSpan.FromMinutes(1));

    private static CommunityGoogleAuthenticatedRuntimeActivationPlan Plan() =>
        CommunityGoogleAuthenticatedRuntimeActivationAdmission.Evaluate(
            new(
                IdentityContractValidator.CurrentVersion,
                true,
                false,
                true,
                Signing,
                true,
                Provider,
                true,
                new Uri("https://identity.example.test/"),
                false),
            new(
                CommunityIdentityPersistenceIntentConfigurationLoader
                    .CurrentVersion,
                CommunityIdentityPersistenceProvider.PostgreSql,
                Connection,
                5,
                20),
            new(
                CommunityGoogleAuthenticatedRuntimeActivationIntentLoader
                    .CurrentVersion,
                "1234567890-readiness.apps.googleusercontent.com",
                new Uri("https://identity.example.test/"),
                new Uri("https://api.example.test/"),
                "signing_key_01",
                Provider,
                Connection,
                Signing,
                Refresh,
                TimeSpan.FromSeconds(1),
                TimeSpan.FromSeconds(1),
                TimeSpan.FromSeconds(1),
                TimeSpan.FromSeconds(1),
                TimeSpan.FromSeconds(1)));

    private static ProtectedConfigurationReference Reference(string id) =>
        new(
            IdentityContractValidator.CurrentVersion,
            ProtectedConfigurationReferenceKind.ManagedSecretStore,
            id);

    private static ProtectedConfigurationSecret ValidSecret(
        ProtectedConfigurationReference reference)
    {
        if (reference == Provider)
        {
            return Secret(
                """
                {"version":1,"provider":"Google","clientId":"1234567890-readiness.apps.googleusercontent.com","clientSecret":"GOCSPX-fake-secret"}
                """);
        }

        if (reference == Signing)
        {
            using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
            return ProtectedConfigurationSecret.Create(
                key.ExportPkcs8PrivateKey());
        }

        return reference == Refresh
            ? ProtectedConfigurationSecret.Create(new byte[32])
            : Secret("fake-postgresql-connection-payload");
    }

    private static string ReferenceName(
        ProtectedConfigurationReference reference) =>
        reference == Provider ? "provider" :
        reference == Connection ? "connection" :
        reference == Signing ? "signing" : "refresh";

    private static ProtectedConfigurationSecret Secret(string value) =>
        ProtectedConfigurationSecret.Create(Encoding.UTF8.GetBytes(value));

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private sealed class Resolver(
        Func<ProtectedConfigurationReference, CancellationToken,
            ValueTask<ProtectedConfigurationSecret?>> resolve) :
        IProtectedConfigurationReferenceResolver
    {
        internal List<ProtectedConfigurationReference> Calls { get; } = [];

        internal static Resolver Valid() =>
            new(
                (reference, _) => ValueTask.FromResult<
                    ProtectedConfigurationSecret?>(ValidSecret(reference)));

        public ValueTask<ProtectedConfigurationSecret?> ResolveAsync(
            ProtectedConfigurationReference reference,
            CancellationToken cancellationToken)
        {
            Calls.Add(reference);
            return resolve(reference, cancellationToken);
        }
    }

    private sealed class Probe(
        CommunityGoogleConnectionSchemaProbeResult? result = null,
        bool exception = false) :
        ICommunityGoogleConnectionSchemaReadinessProbe
    {
        internal int Calls { get; private set; }

        public ValueTask<CommunityGoogleConnectionSchemaProbeResult> ReadAsync(
            ProtectedConfigurationSecret connectionSecret,
            CommunityIdentityPersistenceIntentConfiguration persistenceIntent,
            CancellationToken cancellationToken)
        {
            Calls++;
            cancellationToken.ThrowIfCancellationRequested();
            if (exception)
            {
                throw new InvalidOperationException("fake probe failure");
            }

            return ValueTask.FromResult(result!);
        }
    }
}
