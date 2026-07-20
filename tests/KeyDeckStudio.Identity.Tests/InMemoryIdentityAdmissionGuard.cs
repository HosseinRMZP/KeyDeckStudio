namespace KeyDeckStudio.Identity.Tests;

internal sealed class InMemoryIdentityAdmissionGuard : IIdentityAdmissionGuard
{
    private readonly object sync = new();
    private readonly Dictionary<Guid, IdentityReplayRecord> replayRecords = [];
    private readonly Dictionary<IdentityAbuseKey, IdentityRateLimitSnapshot> rateSnapshots = [];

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
                return ValueTask.FromResult(new IdentityAdmissionDecision(replayStatus, null));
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
                    rate.Decision));
            }

            replayRecords[request.ReplayRegistration.RequestId] = replay.Record!;
            rateSnapshots[request.AbuseKey] = rate.UpdatedSnapshot;
            ReplayConsumptionCount++;
            RateConsumptionCount++;
            return ValueTask.FromResult(new IdentityAdmissionDecision(IdentityAdmissionStatus.Admitted, null));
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
