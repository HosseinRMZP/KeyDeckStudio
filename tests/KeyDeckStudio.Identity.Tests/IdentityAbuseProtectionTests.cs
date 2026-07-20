namespace KeyDeckStudio.Identity.Tests;

public sealed class IdentityAbuseProtectionTests
{
    private const string Fingerprint = "abcdefghijklmnopqrstuvwxyzABCDE_0123456789";
    private const string OtherFingerprint = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcde_0123456789";
    private static readonly DateTimeOffset Now = new(2026, 7, 21, 8, 0, 0, TimeSpan.Zero);

    [Fact]
    public void SensitiveOperationsHaveIndependentStricterBudgetsThanLogout()
    {
        var sensitive = new[]
        {
            IdentityApiOperation.AuthorizationStart,
            IdentityApiOperation.ProviderCallback,
            IdentityApiOperation.AuthorizationCodeRedemption,
            IdentityApiOperation.RefreshSession,
        };
        var logout = IdentityRateLimitDefaults.Get(IdentityApiOperation.Logout);
        var logoutAll = IdentityRateLimitDefaults.Get(IdentityApiOperation.LogoutAll);

        Assert.Equal(Enum.GetValues<IdentityApiOperation>().Length, IdentityRateLimitDefaults.Rules.Count);
        Assert.All(sensitive, operation =>
        {
            var rule = IdentityRateLimitDefaults.Get(operation);
            Assert.True(rule.PermitLimit < logout.PermitLimit);
            Assert.True(rule.PermitLimit < logoutAll.PermitLimit);
            Assert.Equal(TimeSpan.FromMinutes(5), rule.Window);
        });
    }

    [Fact]
    public void FixedWindowBoundaryAndResetAreDeterministic()
    {
        var rule = new IdentityRateLimitRule(1, IdentityApiOperation.AuthorizationStart, 2, TimeSpan.FromMinutes(1));
        var snapshot = new IdentityRateLimitSnapshot(1, rule.Operation, Now, 1);

        var lastPermit = IdentityRateLimitPolicy.Evaluate(rule, snapshot, Now.AddSeconds(30));
        var denied = IdentityRateLimitPolicy.Evaluate(rule, lastPermit.UpdatedSnapshot, Now.AddSeconds(45));
        var reset = IdentityRateLimitPolicy.Evaluate(rule, denied.UpdatedSnapshot, Now.AddMinutes(1));

        Assert.True(lastPermit.Decision.Allowed);
        Assert.Equal(0, lastPermit.Decision.Remaining);
        Assert.False(denied.Decision.Allowed);
        Assert.Equal(TimeSpan.FromSeconds(15), denied.Decision.RetryAfter);
        Assert.True(reset.Decision.Allowed);
        Assert.Equal(1, reset.Decision.Remaining);
        Assert.Equal(Now.AddMinutes(1), reset.UpdatedSnapshot.WindowStartedAt);
        Assert.Equal(1, reset.UpdatedSnapshot.AttemptCount);
    }

    [Fact]
    public void PublicThrottleResultIsGenericAndBounded()
    {
        var context = new IdentityApiRequestContext(1, Guid.NewGuid(), Now, Now.AddMinutes(1), Guid.NewGuid());
        var result = IdentityRateLimitPolicy.CreatePublicResult(
            context,
            new IdentityRateLimitDecision(false, 0, TimeSpan.FromSeconds(15)));

        Assert.Equal(IdentityPublicErrorCode.TemporarilyUnavailable, result.ErrorCode);
        Assert.Equal(context.RequestId, result.RequestId);
        Assert.DoesNotContain("Account", result.ToString(), StringComparison.OrdinalIgnoreCase);
        Assert.Throws<ArgumentException>(() => IdentityRateLimitPolicy.CreatePublicResult(
            context,
            new IdentityRateLimitDecision(true, 1, null)));
    }

    [Fact]
    public void InternalAbuseKeyRequiresDerivedHashAndRedactsDiagnostics()
    {
        var key = new IdentityAbuseKey(
            1,
            IdentityApiOperation.RefreshSession,
            IdentityClientClass.Authenticated,
            Fingerprint);

        IdentityRateLimitPolicy.Validate(key);

        Assert.DoesNotContain(Fingerprint, key.ToString(), StringComparison.Ordinal);
        Assert.Throws<ArgumentException>(() => IdentityRateLimitPolicy.Validate(
            key with { ClientKeyHash = "127.0.0.1" }));
    }

    [Fact]
    public async Task ConcurrentRateLimitConsumptionHonorsExactBudget()
    {
        var guard = new InMemoryIdentityRateLimitGuard();
        var key = new IdentityAbuseKey(
            1,
            IdentityApiOperation.AuthorizationCodeRedemption,
            IdentityClientClass.Anonymous,
            Fingerprint);
        var rule = new IdentityRateLimitRule(1, key.Operation, 5, TimeSpan.FromMinutes(1));
        var tasks = Enumerable.Range(0, 32)
            .Select(_ => guard.ConsumeAsync(key, rule, Now, CancellationToken.None).AsTask())
            .ToArray();

        var results = await Task.WhenAll(tasks);

        Assert.Equal(5, results.Count(result => result.Decision.Allowed));
        Assert.Equal(27, results.Count(result => !result.Decision.Allowed));
        Assert.All(results.Where(result => !result.Decision.Allowed), result =>
            Assert.Equal(TimeSpan.FromMinutes(1), result.Decision.RetryAfter));
    }

    [Fact]
    public async Task ConcurrentReplayRegistrationHasOneWinner()
    {
        var guard = new InMemoryIdentityReplayGuard();
        var registration = CreateRegistration();
        var tasks = Enumerable.Range(0, 32)
            .Select(_ => guard.RegisterAsync(registration, Now, CancellationToken.None).AsTask())
            .ToArray();

        var results = await Task.WhenAll(tasks);

        Assert.Single(results, result => result.Status == IdentityReplayRegistrationStatus.Registered);
        Assert.Equal(31, results.Count(result => result.Status == IdentityReplayRegistrationStatus.InProgress));
    }

    [Fact]
    public async Task CompletedRequestIsReportedAsReplay()
    {
        var guard = new InMemoryIdentityReplayGuard();
        var registration = CreateRegistration();
        await guard.RegisterAsync(registration, Now, CancellationToken.None);

        var completed = await guard.CompleteAsync(
            registration.RequestId,
            registration.Operation,
            registration.FingerprintHash,
            Now.AddSeconds(1),
            CancellationToken.None);
        var replay = await guard.RegisterAsync(registration, Now.AddSeconds(2), CancellationToken.None);

        Assert.Equal(IdentityReplayState.Completed, completed.State);
        Assert.Equal(IdentityReplayRegistrationStatus.Replayed, replay.Status);
    }

    [Fact]
    public async Task ReusedRequestIdWithDifferentFingerprintFailsClosed()
    {
        var guard = new InMemoryIdentityReplayGuard();
        var registration = CreateRegistration();
        await guard.RegisterAsync(registration, Now, CancellationToken.None);

        var mismatch = await guard.RegisterAsync(
            registration with { FingerprintHash = OtherFingerprint },
            Now.AddSeconds(1),
            CancellationToken.None);

        Assert.Equal(IdentityReplayRegistrationStatus.FingerprintMismatch, mismatch.Status);
    }

    [Fact]
    public async Task ExpiredEntryCanBeAtomicallyReplaced()
    {
        var guard = new InMemoryIdentityReplayGuard();
        var first = CreateRegistration() with { ExpiresAt = Now.AddSeconds(1) };
        await guard.RegisterAsync(first, Now, CancellationToken.None);
        var replacement = first with
        {
            FingerprintHash = OtherFingerprint,
            RequestedAt = Now.AddSeconds(2),
            ExpiresAt = Now.AddMinutes(1),
        };

        var result = await guard.RegisterAsync(replacement, Now.AddSeconds(2), CancellationToken.None);

        Assert.Equal(IdentityReplayRegistrationStatus.Registered, result.Status);
        Assert.Equal(OtherFingerprint, result.Record?.FingerprintHash);
    }

    [Fact]
    public void ExpiredSubmissionAndMalformedFingerprintFailClosed()
    {
        var expired = CreateRegistration() with { ExpiresAt = Now.AddSeconds(1) };
        var malformed = CreateRegistration() with { FingerprintHash = new string('!', 32) };

        Assert.Equal(
            IdentityReplayRegistrationStatus.Expired,
            IdentityReplayPolicy.Register(expired, null, Now.AddSeconds(1)).Status);
        Assert.Throws<ArgumentException>(() => IdentityReplayPolicy.Register(malformed, null, Now));
    }

    [Fact]
    public async Task CancellationOccursBeforeReplayMutation()
    {
        var guard = new InMemoryIdentityReplayGuard();
        var registration = CreateRegistration();
        using var source = new CancellationTokenSource();
        source.Cancel();

        await Assert.ThrowsAsync<OperationCanceledException>(async () =>
            await guard.RegisterAsync(registration, Now, source.Token));
        var result = await guard.RegisterAsync(registration, Now, CancellationToken.None);

        Assert.Equal(IdentityReplayRegistrationStatus.Registered, result.Status);
    }

    [Fact]
    public void ReplayDiagnosticsRedactFingerprintAndContractsExposeNoRawAddress()
    {
        var registration = CreateRegistration();
        var record = IdentityReplayPolicy.Register(registration, null, Now).Record!;
        var propertyNames = typeof(IdentityReplayRegistration).Assembly
            .GetExportedTypes()
            .Where(type => type.Namespace == typeof(IdentityReplayRegistration).Namespace)
            .SelectMany(type => type.GetProperties())
            .Select(property => property.Name)
            .ToArray();

        Assert.DoesNotContain(Fingerprint, registration.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(Fingerprint, record.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(propertyNames, name =>
            name.Contains("IpAddress", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("RemoteAddress", StringComparison.OrdinalIgnoreCase));
    }

    private static IdentityReplayRegistration CreateRegistration() =>
        new(
            IdentityContractValidator.CurrentVersion,
            Guid.NewGuid(),
            IdentityApiOperation.AuthorizationStart,
            Fingerprint,
            Now,
            Now.AddMinutes(5));
}
