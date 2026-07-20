using System.Collections.ObjectModel;
using System.Security.Cryptography;
using System.Text;

namespace KeyDeckStudio.Identity;

/// <summary>Identity operations that receive independent abuse budgets.</summary>
public enum IdentityApiOperation
{
    /// <summary>Starts an external authorization attempt.</summary>
    AuthorizationStart = 0,
    /// <summary>Completes an already verified provider callback.</summary>
    ProviderCallback = 1,
    /// <summary>Redeems a one-time authorization code.</summary>
    AuthorizationCodeRedemption = 2,
    /// <summary>Refreshes an existing session.</summary>
    RefreshSession = 3,
    /// <summary>Logs out one authenticated session.</summary>
    Logout = 4,
    /// <summary>Logs out every session for an authenticated account.</summary>
    LogoutAll = 5,
}

/// <summary>A privacy-preserving classification for an abuse-policy key.</summary>
public enum IdentityClientClass
{
    /// <summary>A client without an authenticated principal.</summary>
    Anonymous = 0,
    /// <summary>A client with an authenticated principal.</summary>
    Authenticated = 1,
}

/// <summary>An internal abuse-policy key containing only a derived hash.</summary>
/// <param name="Version">The policy version.</param>
/// <param name="Operation">The independently limited operation.</param>
/// <param name="ClientClass">The coarse client classification.</param>
/// <param name="ClientKeyHash">A keyed, bounded Base64url hash derived outside this contract.</param>
public sealed record IdentityAbuseKey(
    int Version,
    IdentityApiOperation Operation,
    IdentityClientClass ClientClass,
    string ClientKeyHash)
{
    /// <inheritdoc />
    public override string ToString() =>
        $"{nameof(IdentityAbuseKey)} {{ Operation = {Operation}, ClientClass = {ClientClass}, ClientKeyHash = [REDACTED] }}";
}

/// <summary>A bounded rate-limit rule for one operation.</summary>
/// <param name="Version">The policy version.</param>
/// <param name="Operation">The independently limited operation.</param>
/// <param name="PermitLimit">The maximum attempts in the window.</param>
/// <param name="Window">The fixed window duration.</param>
public sealed record IdentityRateLimitRule(
    int Version,
    IdentityApiOperation Operation,
    int PermitLimit,
    TimeSpan Window);

/// <summary>A snapshot supplied to the pure fixed-window policy.</summary>
/// <param name="Version">The policy version.</param>
/// <param name="Operation">The independently limited operation.</param>
/// <param name="WindowStartedAt">The UTC fixed-window start.</param>
/// <param name="AttemptCount">The attempts already consumed.</param>
public sealed record IdentityRateLimitSnapshot(
    int Version,
    IdentityApiOperation Operation,
    DateTimeOffset WindowStartedAt,
    int AttemptCount);

/// <summary>A generic rate-limit decision that contains no account or client key.</summary>
/// <param name="Allowed">Whether the current attempt may proceed.</param>
/// <param name="Remaining">The remaining permits after this decision.</param>
/// <param name="RetryAfter">The bounded delay when denied.</param>
public sealed record IdentityRateLimitDecision(bool Allowed, int Remaining, TimeSpan? RetryAfter);

/// <summary>The decision and next snapshot produced atomically by the pure policy.</summary>
/// <param name="Decision">The safe decision.</param>
/// <param name="UpdatedSnapshot">The next state to persist.</param>
public sealed record IdentityRateLimitEvaluation(
    IdentityRateLimitDecision Decision,
    IdentityRateLimitSnapshot UpdatedSnapshot);

/// <summary>Safe retry metadata for a future transport adapter.</summary>
/// <param name="Version">The protocol version.</param>
/// <param name="RequestId">The correlated request ID.</param>
/// <param name="ErrorCode">The generic public error.</param>
/// <param name="RetryAfter">The bounded retry delay.</param>
public sealed record IdentityPublicThrottleResult(
    int Version,
    Guid RequestId,
    IdentityPublicErrorCode ErrorCode,
    TimeSpan RetryAfter);

/// <summary>Atomic persistence boundary for one rate-limit consumption.</summary>
public interface IIdentityRateLimitGuard
{
    /// <summary>Atomically consumes one operation permit for a derived client key.</summary>
    /// <param name="key">The privacy-preserving client and operation key.</param>
    /// <param name="rule">The independent operation budget.</param>
    /// <param name="observedAt">The current UTC time.</param>
    /// <param name="cancellationToken">Cancellation observed before mutation.</param>
    /// <returns>The atomic decision and updated snapshot.</returns>
    ValueTask<IdentityRateLimitEvaluation> ConsumeAsync(
        IdentityAbuseKey key,
        IdentityRateLimitRule rule,
        DateTimeOffset observedAt,
        CancellationToken cancellationToken);
}

/// <summary>Default independent budgets for identity operations.</summary>
public static class IdentityRateLimitDefaults
{
    private static readonly ReadOnlyDictionary<IdentityApiOperation, IdentityRateLimitRule> RulesValue =
        new(new Dictionary<IdentityApiOperation, IdentityRateLimitRule>
        {
            [IdentityApiOperation.AuthorizationStart] = Rule(IdentityApiOperation.AuthorizationStart, 5),
            [IdentityApiOperation.ProviderCallback] = Rule(IdentityApiOperation.ProviderCallback, 8),
            [IdentityApiOperation.AuthorizationCodeRedemption] = Rule(IdentityApiOperation.AuthorizationCodeRedemption, 5),
            [IdentityApiOperation.RefreshSession] = Rule(IdentityApiOperation.RefreshSession, 10),
            [IdentityApiOperation.Logout] = Rule(IdentityApiOperation.Logout, 30),
            [IdentityApiOperation.LogoutAll] = Rule(IdentityApiOperation.LogoutAll, 20),
        });

    /// <summary>Gets immutable rules keyed by operation.</summary>
    public static IReadOnlyDictionary<IdentityApiOperation, IdentityRateLimitRule> Rules => RulesValue;

    /// <summary>Gets the rule for an operation.</summary>
    /// <param name="operation">The operation.</param>
    /// <returns>The independent rule.</returns>
    public static IdentityRateLimitRule Get(IdentityApiOperation operation) =>
        RulesValue.TryGetValue(operation, out var rule)
            ? rule
            : throw new ArgumentOutOfRangeException(nameof(operation), operation, "Unknown Identity operation.");

    private static IdentityRateLimitRule Rule(IdentityApiOperation operation, int permits) =>
        new(IdentityContractValidator.CurrentVersion, operation, permits, TimeSpan.FromMinutes(5));
}

/// <summary>Pure deterministic fixed-window abuse policy.</summary>
public static class IdentityRateLimitPolicy
{
    private static readonly TimeSpan MaximumWindow = TimeSpan.FromHours(1);

    /// <summary>Validates a privacy-preserving internal abuse key.</summary>
    /// <param name="key">The untrusted derived key.</param>
    public static void Validate(IdentityAbuseKey key)
    {
        ArgumentNullException.ThrowIfNull(key);
        if (key.Version != IdentityContractValidator.CurrentVersion ||
            !Enum.IsDefined(key.Operation) ||
            !Enum.IsDefined(key.ClientClass))
        {
            throw new ArgumentException("Abuse key identity is invalid.", nameof(key));
        }

        ValidateHash(key.ClientKeyHash, nameof(key.ClientKeyHash));
    }

    /// <summary>Consumes one attempt or returns bounded retry metadata.</summary>
    /// <param name="rule">The operation rule.</param>
    /// <param name="snapshot">The current persisted snapshot.</param>
    /// <param name="observedAt">The current UTC time.</param>
    /// <returns>The decision and next snapshot.</returns>
    public static IdentityRateLimitEvaluation Evaluate(
        IdentityRateLimitRule rule,
        IdentityRateLimitSnapshot snapshot,
        DateTimeOffset observedAt)
    {
        Validate(rule, snapshot, observedAt);
        var windowEnd = snapshot.WindowStartedAt + rule.Window;
        if (observedAt >= windowEnd)
        {
            var reset = snapshot with { WindowStartedAt = observedAt, AttemptCount = 1 };
            return new(new(true, rule.PermitLimit - 1, null), reset);
        }

        if (snapshot.AttemptCount < rule.PermitLimit)
        {
            var updated = snapshot with { AttemptCount = snapshot.AttemptCount + 1 };
            return new(new(true, rule.PermitLimit - updated.AttemptCount, null), updated);
        }

        return new(new(false, 0, windowEnd - observedAt), snapshot);
    }

    /// <summary>Creates generic public throttling metadata.</summary>
    /// <param name="context">The correlated request.</param>
    /// <param name="decision">A denied rate-limit decision.</param>
    /// <returns>Safe retry metadata.</returns>
    public static IdentityPublicThrottleResult CreatePublicResult(
        IdentityApiRequestContext context,
        IdentityRateLimitDecision decision)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(decision);
        if (context.Version != IdentityContractValidator.CurrentVersion || context.RequestId == Guid.Empty)
        {
            throw new ArgumentException("Request context is invalid.", nameof(context));
        }

        if (decision.Allowed ||
            decision.RetryAfter is null ||
            decision.RetryAfter <= TimeSpan.Zero ||
            decision.RetryAfter > MaximumWindow)
        {
            throw new ArgumentException("Only a bounded denied decision can become public retry metadata.", nameof(decision));
        }

        return new(
            IdentityContractValidator.CurrentVersion,
            context.RequestId,
            IdentityPublicErrorCode.TemporarilyUnavailable,
            decision.RetryAfter.Value);
    }

    private static void Validate(
        IdentityRateLimitRule rule,
        IdentityRateLimitSnapshot snapshot,
        DateTimeOffset observedAt)
    {
        ArgumentNullException.ThrowIfNull(rule);
        ArgumentNullException.ThrowIfNull(snapshot);
        if (rule.Version != IdentityContractValidator.CurrentVersion ||
            snapshot.Version != IdentityContractValidator.CurrentVersion)
        {
            throw new ArgumentOutOfRangeException(nameof(rule), "Unsupported rate-limit version.");
        }

        if (!Enum.IsDefined(rule.Operation) || snapshot.Operation != rule.Operation)
        {
            throw new ArgumentException("Rate-limit operation is invalid or mismatched.", nameof(snapshot));
        }

        if (rule.PermitLimit is < 1 or > 1_000 ||
            rule.Window < TimeSpan.FromSeconds(1) ||
            rule.Window > MaximumWindow ||
            snapshot.AttemptCount is < 0 or > 1_000_000)
        {
            throw new ArgumentException("Rate-limit bounds are invalid.");
        }

        ValidateUtc(snapshot.WindowStartedAt, nameof(snapshot));
        ValidateUtc(observedAt, nameof(observedAt));
        if (observedAt < snapshot.WindowStartedAt)
        {
            throw new ArgumentException("Observed time cannot precede the fixed window.", nameof(observedAt));
        }
    }

    private static void ValidateUtc(DateTimeOffset value, string parameterName)
    {
        if (value.Offset != TimeSpan.Zero)
        {
            throw new ArgumentException("Timestamp must be UTC.", parameterName);
        }
    }

    private static void ValidateHash(string value, string parameterName)
    {
        if (string.IsNullOrWhiteSpace(value) ||
            value.Length is < 32 or > 512 ||
            value.Any(character => !char.IsAsciiLetterOrDigit(character) && character is not '-' and not '_'))
        {
            throw new ArgumentException("Hash must be bounded, unpadded Base64url text.", parameterName);
        }
    }
}

/// <summary>The durable state of one replay entry.</summary>
public enum IdentityReplayState
{
    /// <summary>The request is registered but not complete.</summary>
    InProgress = 0,
    /// <summary>The request completed and must not execute again.</summary>
    Completed = 1,
}

/// <summary>The atomic outcome of replay registration.</summary>
public enum IdentityReplayRegistrationStatus
{
    /// <summary>The caller won registration and may execute.</summary>
    Registered = 0,
    /// <summary>An equivalent request is already executing.</summary>
    InProgress = 1,
    /// <summary>An equivalent completed request was replayed.</summary>
    Replayed = 2,
    /// <summary>The request ID was reused with different content or operation.</summary>
    FingerprintMismatch = 3,
    /// <summary>The submitted replay lifetime already elapsed.</summary>
    Expired = 4,
}

/// <summary>An attempt to atomically register a request ID and hashed fingerprint.</summary>
/// <param name="Version">The policy version.</param>
/// <param name="RequestId">The unique request ID.</param>
/// <param name="Operation">The independently replay-protected operation.</param>
/// <param name="FingerprintHash">A bounded unpadded Base64url request hash.</param>
/// <param name="RequestedAt">The UTC registration time.</param>
/// <param name="ExpiresAt">The UTC expiration, at most ten minutes later.</param>
public sealed record IdentityReplayRegistration(
    int Version,
    Guid RequestId,
    IdentityApiOperation Operation,
    string FingerprintHash,
    DateTimeOffset RequestedAt,
    DateTimeOffset ExpiresAt)
{
    /// <inheritdoc />
    public override string ToString() =>
        $"{nameof(IdentityReplayRegistration)} {{ RequestId = {RequestId}, Operation = {Operation}, FingerprintHash = [REDACTED] }}";
}

/// <summary>A durable replay entry containing no raw request content.</summary>
/// <param name="Version">The policy version.</param>
/// <param name="RequestId">The unique request ID.</param>
/// <param name="Operation">The protected operation.</param>
/// <param name="FingerprintHash">A bounded request hash.</param>
/// <param name="RegisteredAt">The UTC registration time.</param>
/// <param name="ExpiresAt">The UTC expiration.</param>
/// <param name="State">The current replay state.</param>
/// <param name="CompletedAt">The UTC completion time when completed.</param>
public sealed record IdentityReplayRecord(
    int Version,
    Guid RequestId,
    IdentityApiOperation Operation,
    string FingerprintHash,
    DateTimeOffset RegisteredAt,
    DateTimeOffset ExpiresAt,
    IdentityReplayState State,
    DateTimeOffset? CompletedAt)
{
    /// <inheritdoc />
    public override string ToString() =>
        $"{nameof(IdentityReplayRecord)} {{ RequestId = {RequestId}, Operation = {Operation}, State = {State}, FingerprintHash = [REDACTED] }}";
}

/// <summary>The safe atomic registration result.</summary>
/// <param name="Status">The replay outcome.</param>
/// <param name="Record">The current record.</param>
public sealed record IdentityReplayRegistrationResult(
    IdentityReplayRegistrationStatus Status,
    IdentityReplayRecord? Record);

/// <summary>Atomic persistence boundary for replay and idempotency state.</summary>
public interface IIdentityReplayGuard
{
    /// <summary>Atomically registers one request or reports its existing state.</summary>
    /// <param name="registration">The validated registration.</param>
    /// <param name="observedAt">The current UTC time.</param>
    /// <param name="cancellationToken">Cancellation observed before mutation.</param>
    /// <returns>The atomic registration result.</returns>
    ValueTask<IdentityReplayRegistrationResult> RegisterAsync(
        IdentityReplayRegistration registration,
        DateTimeOffset observedAt,
        CancellationToken cancellationToken);

    /// <summary>Atomically marks the matching in-progress request complete.</summary>
    /// <param name="requestId">The registered request ID.</param>
    /// <param name="operation">The registered operation.</param>
    /// <param name="fingerprintHash">The matching hashed fingerprint.</param>
    /// <param name="completedAt">The UTC completion time.</param>
    /// <param name="cancellationToken">Cancellation observed before mutation.</param>
    /// <returns>The completed record.</returns>
    ValueTask<IdentityReplayRecord> CompleteAsync(
        Guid requestId,
        IdentityApiOperation operation,
        string fingerprintHash,
        DateTimeOffset completedAt,
        CancellationToken cancellationToken);
}

/// <summary>Pure deterministic replay state transitions.</summary>
public static class IdentityReplayPolicy
{
    private static readonly TimeSpan MaximumLifetime = TimeSpan.FromMinutes(10);

    /// <summary>Evaluates an atomic registration against an optional current entry.</summary>
    /// <param name="registration">The untrusted registration.</param>
    /// <param name="existing">The current entry, if any.</param>
    /// <param name="observedAt">The current UTC time.</param>
    /// <returns>The next replay outcome.</returns>
    public static IdentityReplayRegistrationResult Register(
        IdentityReplayRegistration registration,
        IdentityReplayRecord? existing,
        DateTimeOffset observedAt)
    {
        Validate(registration, observedAt);
        if (observedAt >= registration.ExpiresAt)
        {
            return new(IdentityReplayRegistrationStatus.Expired, null);
        }

        if (existing is null)
        {
            var created = new IdentityReplayRecord(
                registration.Version,
                registration.RequestId,
                registration.Operation,
                registration.FingerprintHash,
                observedAt,
                registration.ExpiresAt,
                IdentityReplayState.InProgress,
                null);
            return new(IdentityReplayRegistrationStatus.Registered, created);
        }

        Validate(existing);
        if (existing.ExpiresAt <= observedAt)
        {
            var replacement = new IdentityReplayRecord(
                registration.Version,
                registration.RequestId,
                registration.Operation,
                registration.FingerprintHash,
                observedAt,
                registration.ExpiresAt,
                IdentityReplayState.InProgress,
                null);
            return new(IdentityReplayRegistrationStatus.Registered, replacement);
        }

        if (existing.RequestId != registration.RequestId ||
            existing.Operation != registration.Operation ||
            !FixedTimeEquals(existing.FingerprintHash, registration.FingerprintHash))
        {
            return new(IdentityReplayRegistrationStatus.FingerprintMismatch, existing);
        }

        return new(
            existing.State == IdentityReplayState.Completed
                ? IdentityReplayRegistrationStatus.Replayed
                : IdentityReplayRegistrationStatus.InProgress,
            existing);
    }

    /// <summary>Marks an exact live registration complete.</summary>
    /// <param name="existing">The current entry.</param>
    /// <param name="operation">The expected operation.</param>
    /// <param name="fingerprintHash">The expected hashed fingerprint.</param>
    /// <param name="completedAt">The current UTC completion time.</param>
    /// <returns>The completed entry.</returns>
    public static IdentityReplayRecord Complete(
        IdentityReplayRecord existing,
        IdentityApiOperation operation,
        string fingerprintHash,
        DateTimeOffset completedAt)
    {
        ArgumentNullException.ThrowIfNull(existing);
        Validate(existing);
        ValidateHash(fingerprintHash, nameof(fingerprintHash));
        ValidateUtc(completedAt, nameof(completedAt));
        if (completedAt < existing.RegisteredAt || completedAt >= existing.ExpiresAt)
        {
            throw new InvalidOperationException("Replay entry is not live at completion.");
        }

        if (existing.Operation != operation || !FixedTimeEquals(existing.FingerprintHash, fingerprintHash))
        {
            throw new InvalidOperationException("Replay completion does not match the registered request.");
        }

        return existing.State == IdentityReplayState.Completed
            ? existing
            : existing with { State = IdentityReplayState.Completed, CompletedAt = completedAt };
    }

    private static void Validate(IdentityReplayRegistration value, DateTimeOffset observedAt)
    {
        ArgumentNullException.ThrowIfNull(value);
        if (value.Version != IdentityContractValidator.CurrentVersion ||
            value.RequestId == Guid.Empty ||
            !Enum.IsDefined(value.Operation))
        {
            throw new ArgumentException("Replay registration identity is invalid.", nameof(value));
        }

        ValidateHash(value.FingerprintHash, nameof(value.FingerprintHash));
        ValidateUtc(value.RequestedAt, nameof(value.RequestedAt));
        ValidateUtc(value.ExpiresAt, nameof(value.ExpiresAt));
        ValidateUtc(observedAt, nameof(observedAt));
        if (value.ExpiresAt <= value.RequestedAt ||
            value.ExpiresAt - value.RequestedAt > MaximumLifetime ||
            observedAt < value.RequestedAt)
        {
            throw new ArgumentException("Replay registration lifetime is invalid.", nameof(value));
        }
    }

    private static void Validate(IdentityReplayRecord value)
    {
        if (value.Version != IdentityContractValidator.CurrentVersion ||
            value.RequestId == Guid.Empty ||
            !Enum.IsDefined(value.Operation) ||
            !Enum.IsDefined(value.State))
        {
            throw new ArgumentException("Replay record identity is invalid.", nameof(value));
        }

        ValidateHash(value.FingerprintHash, nameof(value.FingerprintHash));
        ValidateUtc(value.RegisteredAt, nameof(value.RegisteredAt));
        ValidateUtc(value.ExpiresAt, nameof(value.ExpiresAt));
        if (value.ExpiresAt <= value.RegisteredAt || value.ExpiresAt - value.RegisteredAt > MaximumLifetime)
        {
            throw new ArgumentException("Replay record lifetime is invalid.", nameof(value));
        }

        if ((value.State == IdentityReplayState.Completed) != value.CompletedAt.HasValue)
        {
            throw new ArgumentException("Replay completion state is inconsistent.", nameof(value));
        }

        if (value.CompletedAt is { } completedAt)
        {
            ValidateUtc(completedAt, nameof(value.CompletedAt));
            if (completedAt < value.RegisteredAt || completedAt >= value.ExpiresAt)
            {
                throw new ArgumentException("Replay completion time is outside its lifetime.", nameof(value));
            }
        }
    }

    private static void ValidateHash(string value, string parameterName)
    {
        if (string.IsNullOrWhiteSpace(value) ||
            value.Length is < 32 or > 512 ||
            value.Any(character => !char.IsAsciiLetterOrDigit(character) && character is not '-' and not '_'))
        {
            throw new ArgumentException("Hash must be bounded, unpadded Base64url text.", parameterName);
        }
    }

    private static bool FixedTimeEquals(string left, string right) =>
        CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(left), Encoding.ASCII.GetBytes(right));

    private static void ValidateUtc(DateTimeOffset value, string parameterName)
    {
        if (value.Offset != TimeSpan.Zero)
        {
            throw new ArgumentException("Timestamp must be UTC.", parameterName);
        }
    }
}
