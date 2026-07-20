namespace KeyDeckStudio.Identity.Tests;

internal sealed class InMemoryIdentityRateLimitGuard : IIdentityRateLimitGuard
{
    private readonly object sync = new();
    private readonly Dictionary<IdentityAbuseKey, IdentityRateLimitSnapshot> snapshots = [];

    public ValueTask<IdentityRateLimitEvaluation> ConsumeAsync(
        IdentityAbuseKey key,
        IdentityRateLimitRule rule,
        DateTimeOffset observedAt,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        IdentityRateLimitPolicy.Validate(key);
        if (key.Operation != rule.Operation)
        {
            throw new ArgumentException("Abuse key and rule operations must match.", nameof(rule));
        }

        lock (sync)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!snapshots.TryGetValue(key, out var snapshot))
            {
                snapshot = new IdentityRateLimitSnapshot(rule.Version, rule.Operation, observedAt, 0);
            }

            var evaluation = IdentityRateLimitPolicy.Evaluate(rule, snapshot, observedAt);
            snapshots[key] = evaluation.UpdatedSnapshot;
            return ValueTask.FromResult(evaluation);
        }
    }
}
