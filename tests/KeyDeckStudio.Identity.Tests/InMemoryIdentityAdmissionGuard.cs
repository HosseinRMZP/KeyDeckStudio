namespace KeyDeckStudio.Identity.Tests;

internal sealed class InMemoryIdentityAdmissionGuard : IIdentityAdmissionLifecycle
{
    private readonly object sync = new();
    private readonly Dictionary<Guid, IdentityReplayRecord> replayRecords = [];
    private readonly Dictionary<IdentityAbuseKey, IdentityRateLimitSnapshot> rateSnapshots = [];
    private readonly Dictionary<Guid, IdentityRequestLifecycleRecord> lifecycleRecords = [];

    public int AdmissionCallCount { get; private set; }

    public int ReplayConsumptionCount { get; private set; }

    public int RateConsumptionCount { get; private set; }

    public ValueTask<IdentityAdmissionDecision> AdmitAsync(
        IdentityAdmissionRequest request,
        DateTimeOffset observedAt,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(request);
        IdentityRateLimitPolicy.Validate(request.AbuseKey);
        if (request.AbuseKey.Operation != request.RateLimitRule.Operation ||
            request.ReplayRegistration.Operation != request.RateLimitRule.Operation)
        {
            throw new ArgumentException("Admission operation identities must match.", nameof(request));
        }

        lock (sync)
        {
            cancellationToken.ThrowIfCancellationRequested();
            AdmissionCallCount++;
            replayRecords.TryGetValue(request.ReplayRegistration.RequestId, out var existingReplay);
            var replay = IdentityReplayPolicy.Register(request.ReplayRegistration, existingReplay, observedAt);
            var replayStatus = Map(replay.Status);
            if (replayStatus != IdentityAdmissionStatus.Admitted)
            {
                return ValueTask.FromResult(new IdentityAdmissionDecision(replayStatus, null, null));
            }

            if (!rateSnapshots.TryGetValue(request.AbuseKey, out var snapshot))
            {
                snapshot = new IdentityRateLimitSnapshot(
                    request.RateLimitRule.Version,
                    request.RateLimitRule.Operation,
                    observedAt,
                    0);
            }

            var rate = IdentityRateLimitPolicy.Evaluate(request.RateLimitRule, snapshot, observedAt);
            if (!rate.Decision.Allowed)
            {
                return ValueTask.FromResult(new IdentityAdmissionDecision(
                    IdentityAdmissionStatus.RateLimited,
                    rate.Decision,
                    null));
            }

            var lease = new IdentityAdmissionLease(
                request.ReplayRegistration.Version,
                request.ReplayRegistration.RequestId,
                request.ReplayRegistration.Operation,
                request.ReplayRegistration.FingerprintHash,
                observedAt,
                request.ReplayRegistration.ExpiresAt);
            replayRecords[request.ReplayRegistration.RequestId] = replay.Record!;
            rateSnapshots[request.AbuseKey] = rate.UpdatedSnapshot;
            lifecycleRecords[request.ReplayRegistration.RequestId] = IdentityRequestCompletionPolicy.Start(lease);
            ReplayConsumptionCount++;
            RateConsumptionCount++;
            return ValueTask.FromResult(new IdentityAdmissionDecision(IdentityAdmissionStatus.Admitted, null, lease));
        }
    }

    public ValueTask<IdentityCompletionTransition> CompleteAsync(
        IdentityRequestCompletion completion,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(completion);
        lock (sync)
        {
            cancellationToken.ThrowIfCancellationRequested();
            lifecycleRecords.TryGetValue(completion.Lease.RequestId, out var current);
            var transition = IdentityRequestCompletionPolicy.Evaluate(current, completion);
            if (transition.UpdatedRecord is null)
            {
                return ValueTask.FromResult(transition);
            }

            if (!replayRecords.TryGetValue(completion.Lease.RequestId, out var replay))
            {
                throw new InvalidOperationException("Lifecycle and replay state are inconsistent.");
            }

            if (transition.ReplayEffect == IdentityReplayCompletionEffect.Complete)
            {
                replayRecords[completion.Lease.RequestId] = IdentityReplayPolicy.Complete(
                    replay,
                    completion.Lease.Operation,
                    completion.Lease.FingerprintHash,
                    completion.OccurredAt);
            }
            else if (transition.ReplayEffect == IdentityReplayCompletionEffect.Release)
            {
                replayRecords.Remove(completion.Lease.RequestId);
            }
            else
            {
                throw new InvalidOperationException("A changed lifecycle record requires a replay effect.");
            }

            lifecycleRecords[completion.Lease.RequestId] = transition.UpdatedRecord;
            return ValueTask.FromResult(transition);
        }
    }

    private static IdentityAdmissionStatus Map(IdentityReplayRegistrationStatus status) => status switch
    {
        IdentityReplayRegistrationStatus.Registered => IdentityAdmissionStatus.Admitted,
        IdentityReplayRegistrationStatus.InProgress => IdentityAdmissionStatus.ReplayInProgress,
        IdentityReplayRegistrationStatus.Replayed => IdentityAdmissionStatus.Replayed,
        IdentityReplayRegistrationStatus.FingerprintMismatch => IdentityAdmissionStatus.FingerprintMismatch,
        IdentityReplayRegistrationStatus.Expired => IdentityAdmissionStatus.Expired,
        _ => throw new ArgumentOutOfRangeException(nameof(status), status, "Unknown replay status."),
    };
}
