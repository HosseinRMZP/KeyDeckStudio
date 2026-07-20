namespace KeyDeckStudio.Identity.Tests;

public sealed class IdentityRequestCompletionTests
{
    private const string Fingerprint = "abcdefghijklmnopqrstuvwxyzABCDE_0123456789";
    private const string OtherFingerprint = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcde_0123456789";
    private static readonly DateTimeOffset Now = new(2026, 7, 21, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task SuccessfulCompletionIsIdempotentAndPreventsReplay()
    {
        var guard = new InMemoryIdentityAdmissionGuard();
        var admission = CreateAdmission();
        var admitted = await guard.AdmitAsync(admission, Now, CancellationToken.None);
        var completion = CreateCompletion(admitted.Lease!, IdentityCompletionOutcome.Success);

        var completed = await guard.CompleteAsync(completion, CancellationToken.None);
        var duplicate = await guard.CompleteAsync(completion, CancellationToken.None);
        var replay = await guard.AdmitAsync(admission, Now.AddSeconds(2), CancellationToken.None);

        Assert.Equal(IdentityCompletionStatus.Completed, completed.Status);
        Assert.Equal(IdentityReplayCompletionEffect.Complete, completed.ReplayEffect);
        Assert.Equal(IdentityRequestLifecycleState.Succeeded, completed.UpdatedRecord?.State);
        Assert.Equal(IdentityCompletionStatus.AlreadyApplied, duplicate.Status);
        Assert.Equal(IdentityReplayCompletionEffect.None, duplicate.ReplayEffect);
        Assert.Equal(IdentityAdmissionStatus.Replayed, replay.Status);
    }

    [Fact]
    public async Task DifferentOutcomeAfterCompletionIsAConflict()
    {
        var guard = new InMemoryIdentityAdmissionGuard();
        var admitted = await guard.AdmitAsync(CreateAdmission(), Now, CancellationToken.None);
        await guard.CompleteAsync(
            CreateCompletion(admitted.Lease!, IdentityCompletionOutcome.Success),
            CancellationToken.None);

        var conflict = await guard.CompleteAsync(
            CreateCompletion(admitted.Lease!, IdentityCompletionOutcome.TerminalFailure),
            CancellationToken.None);

        Assert.Equal(IdentityCompletionStatus.OutcomeConflict, conflict.Status);
        Assert.Equal(IdentityReplayCompletionEffect.None, conflict.ReplayEffect);
        Assert.Null(conflict.UpdatedRecord);
    }

    [Fact]
    public async Task RetryableFailureReleasesReplayForAnotherAdmission()
    {
        var guard = new InMemoryIdentityAdmissionGuard();
        var admission = CreateAdmission();
        var admitted = await guard.AdmitAsync(admission, Now, CancellationToken.None);

        var released = await guard.CompleteAsync(
            CreateCompletion(admitted.Lease!, IdentityCompletionOutcome.RetryableFailure),
            CancellationToken.None);
        var retried = await guard.AdmitAsync(admission, Now.AddSeconds(2), CancellationToken.None);

        Assert.Equal(IdentityCompletionStatus.ReleasedForRetry, released.Status);
        Assert.Equal(IdentityReplayCompletionEffect.Release, released.ReplayEffect);
        Assert.Equal(IdentityRequestLifecycleState.RetryableFailure, released.UpdatedRecord?.State);
        Assert.Equal(IdentityAdmissionStatus.Admitted, retried.Status);
        Assert.NotEqual(admitted.Lease?.AdmittedAt, retried.Lease?.AdmittedAt);
    }

    [Fact]
    public async Task TerminalFailureCompletesReplayWithoutClaimingSuccess()
    {
        var guard = new InMemoryIdentityAdmissionGuard();
        var admission = CreateAdmission();
        var admitted = await guard.AdmitAsync(admission, Now, CancellationToken.None);

        var terminal = await guard.CompleteAsync(
            CreateCompletion(admitted.Lease!, IdentityCompletionOutcome.TerminalFailure),
            CancellationToken.None);
        var replay = await guard.AdmitAsync(admission, Now.AddSeconds(2), CancellationToken.None);

        Assert.Equal(IdentityCompletionStatus.Completed, terminal.Status);
        Assert.Equal(IdentityRequestLifecycleState.TerminalFailure, terminal.UpdatedRecord?.State);
        Assert.Equal(IdentityAdmissionStatus.Replayed, replay.Status);
    }

    [Fact]
    public async Task ExpiredOrMismatchedLeaseDoesNotChangeActiveState()
    {
        var guard = new InMemoryIdentityAdmissionGuard();
        var admitted = await guard.AdmitAsync(CreateAdmission(), Now, CancellationToken.None);
        var mismatch = CreateCompletion(
            admitted.Lease! with { FingerprintHash = OtherFingerprint },
            IdentityCompletionOutcome.Success);
        var expired = new IdentityRequestCompletion(
            1,
            admitted.Lease!,
            IdentityCompletionOutcome.Success,
            admitted.Lease!.ExpiresAt);

        var mismatchResult = await guard.CompleteAsync(mismatch, CancellationToken.None);
        var expiredResult = await guard.CompleteAsync(expired, CancellationToken.None);
        var valid = await guard.CompleteAsync(
            CreateCompletion(admitted.Lease, IdentityCompletionOutcome.Success),
            CancellationToken.None);

        Assert.Equal(IdentityCompletionStatus.LeaseMismatch, mismatchResult.Status);
        Assert.Equal(IdentityCompletionStatus.LeaseExpired, expiredResult.Status);
        Assert.Equal(IdentityCompletionStatus.Completed, valid.Status);
    }

    [Fact]
    public async Task CancellationBeforeCompletionLeavesStateUnchanged()
    {
        var guard = new InMemoryIdentityAdmissionGuard();
        var admitted = await guard.AdmitAsync(CreateAdmission(), Now, CancellationToken.None);
        var completion = CreateCompletion(admitted.Lease!, IdentityCompletionOutcome.Success);
        using var source = new CancellationTokenSource();
        source.Cancel();

        await Assert.ThrowsAsync<OperationCanceledException>(async () =>
            await guard.CompleteAsync(completion, source.Token));
        var valid = await guard.CompleteAsync(completion, CancellationToken.None);

        Assert.Equal(IdentityCompletionStatus.Completed, valid.Status);
    }

    [Fact]
    public void MissingLifecycleAndMalformedLeaseFailClosed()
    {
        var lease = CreateLease();
        var missing = IdentityRequestCompletionPolicy.Evaluate(
            null,
            CreateCompletion(lease, IdentityCompletionOutcome.Success));

        Assert.Equal(IdentityCompletionStatus.NotFound, missing.Status);
        Assert.Throws<ArgumentException>(() => IdentityRequestCompletionPolicy.Start(
            lease with { FingerprintHash = "127.0.0.1" }));
        Assert.Throws<ArgumentException>(() => IdentityRequestCompletionPolicy.Evaluate(
            IdentityRequestCompletionPolicy.Start(lease),
            CreateCompletion(lease, IdentityCompletionOutcome.Success) with
            {
                OccurredAt = lease.AdmittedAt.AddSeconds(-1),
            }));
    }

    [Fact]
    public void LifecycleDiagnosticsAndAuditExposeNoSensitiveFields()
    {
        var lease = CreateLease();
        var completion = CreateCompletion(lease, IdentityCompletionOutcome.Success);
        var transition = IdentityRequestCompletionPolicy.Evaluate(
            IdentityRequestCompletionPolicy.Start(lease),
            completion);
        var auditProperties = typeof(IdentityRequestAuditEvent)
            .GetProperties()
            .Select(property => property.Name)
            .ToArray();

        Assert.DoesNotContain(Fingerprint, lease.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(Fingerprint, completion.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(Fingerprint, transition.UpdatedRecord!.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(auditProperties, name =>
            name.Contains("Fingerprint", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("Credential", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("Body", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("Client", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("Address", StringComparison.OrdinalIgnoreCase));
    }

    private static IdentityAdmissionRequest CreateAdmission()
    {
        var registration = new IdentityReplayRegistration(
            1,
            Guid.NewGuid(),
            IdentityApiOperation.RefreshSession,
            Fingerprint,
            Now,
            Now.AddMinutes(1));
        var key = new IdentityAbuseKey(
            1,
            registration.Operation,
            IdentityClientClass.Authenticated,
            Fingerprint);
        return new(registration, key, IdentityRateLimitDefaults.Get(registration.Operation));
    }

    private static IdentityAdmissionLease CreateLease() =>
        new(
            1,
            Guid.NewGuid(),
            IdentityApiOperation.RefreshSession,
            Fingerprint,
            Now,
            Now.AddMinutes(1));

    private static IdentityRequestCompletion CreateCompletion(
        IdentityAdmissionLease lease,
        IdentityCompletionOutcome outcome) =>
        new(1, lease, outcome, lease.AdmittedAt.AddSeconds(1));
}
