namespace KeyDeckStudio.Identity.Tests;

internal sealed class InMemoryIdentityReplayGuard : IIdentityReplayGuard
{
    private readonly object sync = new();
    private readonly Dictionary<Guid, IdentityReplayRecord> records = [];

    public ValueTask<IdentityReplayRegistrationResult> RegisterAsync(
        IdentityReplayRegistration registration,
        DateTimeOffset observedAt,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (sync)
        {
            cancellationToken.ThrowIfCancellationRequested();
            records.TryGetValue(registration.RequestId, out var existing);
            var result = IdentityReplayPolicy.Register(registration, existing, observedAt);
            if (result.Status == IdentityReplayRegistrationStatus.Registered && result.Record is not null)
            {
                records[registration.RequestId] = result.Record;
            }

            return ValueTask.FromResult(result);
        }
    }

    public ValueTask<IdentityReplayRecord> CompleteAsync(
        Guid requestId,
        IdentityApiOperation operation,
        string fingerprintHash,
        DateTimeOffset completedAt,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (sync)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!records.TryGetValue(requestId, out var existing))
            {
                throw new InvalidOperationException("Replay entry does not exist.");
            }

            var completed = IdentityReplayPolicy.Complete(existing, operation, fingerprintHash, completedAt);
            records[requestId] = completed;
            return ValueTask.FromResult(completed);
        }
    }
}
