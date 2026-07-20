using KeyDeckStudio.Core.Future;

namespace KeyDeckStudio.Identity.Tests;

public sealed class IdentityRequestPipelineTests
{
    private const string Hash = "abcdefghijklmnopqrstuvwxyzABCDE_0123456789";
    private const string NonceHash = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcde_0123456789";
    private const string Challenge = "abcdefghijklmnopqrstuvwxyzABCDE_0123456789A";
    private static readonly DateTimeOffset Now = new(2026, 7, 21, 10, 0, 0, TimeSpan.Zero);
    private static readonly Uri RedirectUri = new("http://127.0.0.1:49152/callback/random-path");

    [Fact]
    public async Task DisabledStartupStopsBeforeRequestValidationAndStateMutation()
    {
        var guard = new InMemoryIdentityAdmissionGuard();
        var pipeline = new IdentityRequestPipeline(guard);
        var invalidRequest = new LogoutApiRequest(CreateContext() with { Version = 2 }, Guid.Empty);

        var result = await pipeline.EvaluateAsync(
            IdentityCapabilityConfiguration.Disabled,
            invalidRequest,
            CreateAbuseKey(IdentityApiOperation.Logout),
            Hash,
            Now,
            CancellationToken.None);

        Assert.Equal(IdentityPipelineStopReason.StartupBlocked, result.StopReason);
        Assert.Equal(IdentityPublicErrorCode.TemporarilyUnavailable, result.PublicResult.ErrorCode);
        Assert.Equal(0, guard.AdmissionCallCount);
        Assert.False(FutureFeatureDefaults.Values[FutureProductFeature.Accounts]);
    }

    [Fact]
    public async Task InvalidConfigurationFailsClosedBeforeAdmission()
    {
        var guard = new InMemoryIdentityAdmissionGuard();
        var pipeline = new IdentityRequestPipeline(guard);
        var configuration = CreateReadyConfiguration() with
        {
            PublicHttpsOrigin = new Uri("http://community.example.test"),
        };

        var result = await pipeline.EvaluateAsync(
            configuration,
            new LogoutApiRequest(CreateContext(), Guid.NewGuid()),
            CreateAbuseKey(IdentityApiOperation.Logout),
            Hash,
            Now,
            CancellationToken.None);

        Assert.Equal(IdentityPipelineStopReason.StartupConfigurationInvalid, result.StopReason);
        Assert.Equal(0, guard.AdmissionCallCount);
    }

    [Fact]
    public async Task InvalidRequestOrMismatchedOperationDoesNotMutateAdmissionState()
    {
        var guard = new InMemoryIdentityAdmissionGuard();
        var pipeline = new IdentityRequestPipeline(guard);
        var invalid = new RefreshSessionApiRequest(CreateContext(), Guid.Empty, Hash);

        var invalidResult = await pipeline.EvaluateAsync(
            CreateReadyConfiguration(),
            invalid,
            CreateAbuseKey(IdentityApiOperation.RefreshSession),
            Hash,
            Now,
            CancellationToken.None);
        var mismatchResult = await pipeline.EvaluateAsync(
            CreateReadyConfiguration(),
            new LogoutApiRequest(CreateContext(), Guid.NewGuid()),
            CreateAbuseKey(IdentityApiOperation.RefreshSession),
            Hash,
            Now,
            CancellationToken.None);

        Assert.Equal(IdentityPipelineStopReason.InvalidRequest, invalidResult.StopReason);
        Assert.Equal(IdentityPipelineStopReason.InvalidRequest, mismatchResult.StopReason);
        Assert.Equal(0, guard.AdmissionCallCount);
    }

    [Fact]
    public async Task AcceptedRequestConsumesReplayAndRateLimitExactlyOnce()
    {
        var guard = new InMemoryIdentityAdmissionGuard();
        var pipeline = new IdentityRequestPipeline(guard);
        var request = new LogoutApiRequest(CreateContext(), Guid.NewGuid());
        var key = CreateAbuseKey(IdentityApiOperation.Logout);

        var accepted = await pipeline.EvaluateAsync(
            CreateReadyConfiguration(), request, key, Hash, Now, CancellationToken.None);
        var repeated = await pipeline.EvaluateAsync(
            CreateReadyConfiguration(), request, key, Hash, Now.AddSeconds(1), CancellationToken.None);

        Assert.Equal(IdentityPublicOutcome.Accepted, accepted.PublicResult.Outcome);
        Assert.Equal(IdentityPipelineStopReason.None, accepted.StopReason);
        Assert.NotNull(accepted.AdmissionLease);
        Assert.Equal(IdentityPipelineStopReason.ReplayInProgress, repeated.StopReason);
        Assert.Equal(1, guard.ReplayConsumptionCount);
        Assert.Equal(1, guard.RateConsumptionCount);
    }

    [Fact]
    public async Task ReusedRequestIdWithDifferentFingerprintStopsWithoutAnotherConsumption()
    {
        var guard = new InMemoryIdentityAdmissionGuard();
        var pipeline = new IdentityRequestPipeline(guard);
        var request = new LogoutApiRequest(CreateContext(), Guid.NewGuid());
        var key = CreateAbuseKey(IdentityApiOperation.Logout);
        await pipeline.EvaluateAsync(
            CreateReadyConfiguration(), request, key, Hash, Now, CancellationToken.None);

        var mismatch = await pipeline.EvaluateAsync(
            CreateReadyConfiguration(), request, key, NonceHash, Now.AddSeconds(1), CancellationToken.None);

        Assert.Equal(IdentityPipelineStopReason.ReplayFingerprintMismatch, mismatch.StopReason);
        Assert.Equal(IdentityPublicErrorCode.RequestRejected, mismatch.PublicResult.ErrorCode);
        Assert.Equal(1, guard.ReplayConsumptionCount);
        Assert.Equal(1, guard.RateConsumptionCount);
    }

    [Fact]
    public async Task RateLimitRejectionDoesNotCreateReplayState()
    {
        var guard = new InMemoryIdentityAdmissionGuard();
        var pipeline = new IdentityRequestPipeline(guard);
        var key = CreateAbuseKey(IdentityApiOperation.AuthorizationStart);
        for (var index = 0; index < 5; index++)
        {
            var accepted = await pipeline.EvaluateAsync(
                CreateReadyConfiguration(),
                CreateAuthorizationStart(),
                key,
                Hash,
                Now,
                CancellationToken.None);
            Assert.Equal(IdentityPublicOutcome.Accepted, accepted.PublicResult.Outcome);
        }

        var rejectedRequest = CreateAuthorizationStart();
        var rejected = await pipeline.EvaluateAsync(
            CreateReadyConfiguration(), rejectedRequest, key, NonceHash, Now, CancellationToken.None);
        var retriedWithAnotherKey = await pipeline.EvaluateAsync(
            CreateReadyConfiguration(),
            rejectedRequest,
            key with { ClientKeyHash = NonceHash },
            NonceHash,
            Now,
            CancellationToken.None);

        Assert.Equal(IdentityPipelineStopReason.RateLimited, rejected.StopReason);
        Assert.Equal(IdentityPublicErrorCode.TemporarilyUnavailable, rejected.PublicResult.ErrorCode);
        Assert.NotNull(rejected.PublicThrottle);
        Assert.Equal(IdentityPublicOutcome.Accepted, retriedWithAnotherKey.PublicResult.Outcome);
        Assert.Equal(6, guard.ReplayConsumptionCount);
        Assert.Equal(6, guard.RateConsumptionCount);
    }

    [Fact]
    public async Task CancellationBeforeAdmissionLeavesAllStateUntouched()
    {
        var guard = new InMemoryIdentityAdmissionGuard();
        var pipeline = new IdentityRequestPipeline(guard);
        using var source = new CancellationTokenSource();
        source.Cancel();

        await Assert.ThrowsAsync<OperationCanceledException>(async () =>
            await pipeline.EvaluateAsync(
                CreateReadyConfiguration(),
                new LogoutApiRequest(CreateContext(), Guid.NewGuid()),
                CreateAbuseKey(IdentityApiOperation.Logout),
                Hash,
                Now,
                source.Token));

        Assert.Equal(0, guard.AdmissionCallCount);
        Assert.Equal(0, guard.ReplayConsumptionCount);
        Assert.Equal(0, guard.RateConsumptionCount);
    }

    [Fact]
    public async Task EveryRequestTypeUsesItsIndependentOperation()
    {
        var guard = new InMemoryIdentityAdmissionGuard();
        var pipeline = new IdentityRequestPipeline(guard);
        var context = CreateContext();
        var requests = new Func<ValueTask<IdentityRequestPipelineResult>>[]
        {
            () => pipeline.EvaluateAsync(CreateReadyConfiguration(), CreateAuthorizationStart(), CreateAbuseKey(IdentityApiOperation.AuthorizationStart), Hash, Now, CancellationToken.None),
            () => pipeline.EvaluateAsync(CreateReadyConfiguration(), new ProviderCallbackCompletionApiRequest(CreateContext(), Guid.NewGuid(), Hash, NonceHash, new ExternalIdentityKey(1, new Uri("https://accounts.example.test"), "provider-subject")), CreateAbuseKey(IdentityApiOperation.ProviderCallback), Hash, Now, CancellationToken.None),
            () => pipeline.EvaluateAsync(CreateReadyConfiguration(), new AuthorizationCodeRedeemApiRequest(context, new AuthorizationCodeRedemption(1, Hash, RedirectUri, Challenge, Now)), CreateAbuseKey(IdentityApiOperation.AuthorizationCodeRedemption), Hash, Now, CancellationToken.None),
            () => pipeline.EvaluateAsync(CreateReadyConfiguration(), new RefreshSessionApiRequest(CreateContext(), Guid.NewGuid(), Hash), CreateAbuseKey(IdentityApiOperation.RefreshSession), Hash, Now, CancellationToken.None),
            () => pipeline.EvaluateAsync(CreateReadyConfiguration(), new LogoutApiRequest(CreateContext(), Guid.NewGuid()), CreateAbuseKey(IdentityApiOperation.Logout), Hash, Now, CancellationToken.None),
            () => pipeline.EvaluateAsync(CreateReadyConfiguration(), new LogoutAllApiRequest(CreateContext(), Guid.NewGuid()), CreateAbuseKey(IdentityApiOperation.LogoutAll), Hash, Now, CancellationToken.None),
        };

        foreach (var evaluate in requests)
        {
            var result = await evaluate();
            Assert.Equal(IdentityPublicOutcome.Accepted, result.PublicResult.Outcome);
        }

        Assert.Equal(6, guard.ReplayConsumptionCount);
        Assert.Equal(6, guard.RateConsumptionCount);
    }

    [Fact]
    public async Task DiagnosticsContainNoFingerprintOrClientHash()
    {
        var guard = new InMemoryIdentityAdmissionGuard();
        var pipeline = new IdentityRequestPipeline(guard);
        var result = await pipeline.EvaluateAsync(
            CreateReadyConfiguration(),
            new LogoutApiRequest(CreateContext(), Guid.NewGuid()),
            CreateAbuseKey(IdentityApiOperation.Logout),
            Hash,
            Now,
            CancellationToken.None);
        var text = result.ToString();

        Assert.DoesNotContain(Hash, text, StringComparison.Ordinal);
        Assert.DoesNotContain("provider-subject", text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task InconsistentAdmissionResultFailsClosed()
    {
        var pipeline = new IdentityRequestPipeline(new InvalidAdmissionGuard());

        var result = await pipeline.EvaluateAsync(
            CreateReadyConfiguration(),
            new LogoutApiRequest(CreateContext(), Guid.NewGuid()),
            CreateAbuseKey(IdentityApiOperation.Logout),
            Hash,
            Now,
            CancellationToken.None);

        Assert.Equal(IdentityPipelineStopReason.AdmissionGuardInvalid, result.StopReason);
        Assert.Equal(IdentityPublicErrorCode.TemporarilyUnavailable, result.PublicResult.ErrorCode);
    }

    private static AuthorizationStartApiRequest CreateAuthorizationStart() =>
        new(
            CreateContext(),
            RedirectUri,
            new PkceChallenge(1, PkceChallengeMethod.S256, Challenge),
            Hash,
            NonceHash);

    private static IdentityApiRequestContext CreateContext() =>
        new(1, Guid.NewGuid(), Now, Now.AddMinutes(1), Guid.NewGuid());

    private static IdentityAbuseKey CreateAbuseKey(IdentityApiOperation operation) =>
        new(1, operation, IdentityClientClass.Anonymous, Hash);

    private static IdentityCapabilityConfiguration CreateReadyConfiguration() =>
        new(
            1,
            AccountsEnabled: true,
            RepositoryReady: true,
            TokenIssuanceEnabled: true,
            SigningKeyReference: new(1, ProtectedConfigurationReferenceKind.ManagedSecretStore, "identity/signing/current"),
            ExternalProviderEnabled: true,
            ProviderRegistrationReference: new(1, ProtectedConfigurationReferenceKind.DeploymentEnvironment, "GOOGLE_REGISTRATION_REF"),
            AuthorizationCallbacksEnabled: true,
            PublicHttpsOrigin: new Uri("https://community.example.test"),
            MigrationsCurrent: true);

    private sealed class InvalidAdmissionGuard : IIdentityAdmissionGuard
    {
        public ValueTask<IdentityAdmissionDecision> AdmitAsync(
            IdentityAdmissionRequest request,
            DateTimeOffset observedAt,
            CancellationToken cancellationToken) =>
            ValueTask.FromResult(new IdentityAdmissionDecision(
                IdentityAdmissionStatus.Admitted,
                new IdentityRateLimitDecision(false, 0, TimeSpan.FromSeconds(1)),
                null));
    }
}
