using System.Security.Cryptography;
using System.Text;

namespace KeyDeckStudio.Identity;

/// <summary>The future domain outcome reported after an admitted request finishes.</summary>
public enum IdentityCompletionOutcome
{
    /// <summary>The future atomic domain commit succeeded.</summary>
    Success = 0,
    /// <summary>No domain commit occurred and the request may be retried.</summary>
    RetryableFailure = 1,
    /// <summary>The request failed permanently and must not execute again.</summary>
    TerminalFailure = 2,
}

/// <summary>The deterministic result of applying a completion transition.</summary>
public enum IdentityCompletionStatus
{
    /// <summary>A success or terminal failure was completed.</summary>
    Completed = 0,
    /// <summary>A retryable failure released replay state.</summary>
    ReleasedForRetry = 1,
    /// <summary>The exact transition was already applied.</summary>
    AlreadyApplied = 2,
    /// <summary>The admitted lease elapsed before completion.</summary>
    LeaseExpired = 3,
    /// <summary>The supplied lease does not match active state.</summary>
    LeaseMismatch = 4,
    /// <summary>No admitted lifecycle record exists.</summary>
    NotFound = 5,
    /// <summary>The lease already completed with a different outcome.</summary>
    OutcomeConflict = 6,
}

/// <summary>The replay mutation required by a completion transition.</summary>
public enum IdentityReplayCompletionEffect
{
    /// <summary>No replay mutation is permitted.</summary>
    None = 0,
    /// <summary>Mark the replay entry complete.</summary>
    Complete = 1,
    /// <summary>Release the replay entry so a retry may register.</summary>
    Release = 2,
}

/// <summary>The lifecycle state of one admitted request.</summary>
public enum IdentityRequestLifecycleState
{
    /// <summary>The admitted request has not reported an outcome.</summary>
    Active = 0,
    /// <summary>The future atomic domain commit succeeded.</summary>
    Succeeded = 1,
    /// <summary>The request was released after a retryable failure.</summary>
    RetryableFailure = 2,
    /// <summary>The terminal failure prevents another execution.</summary>
    TerminalFailure = 3,
}

/// <summary>A short-lived handle for completing an admitted request.</summary>
/// <param name="Version">The lifecycle version.</param>
/// <param name="RequestId">The admitted request ID.</param>
/// <param name="Operation">The admitted operation.</param>
/// <param name="FingerprintHash">The matching bounded request hash.</param>
/// <param name="AdmittedAt">The UTC admission time.</param>
/// <param name="ExpiresAt">The UTC lease expiration.</param>
public sealed record IdentityAdmissionLease(
    int Version,
    Guid RequestId,
    IdentityApiOperation Operation,
    string FingerprintHash,
    DateTimeOffset AdmittedAt,
    DateTimeOffset ExpiresAt)
{
    /// <inheritdoc />
    public override string ToString() =>
        $"{nameof(IdentityAdmissionLease)} {{ RequestId = {RequestId}, Operation = {Operation}, FingerprintHash = [REDACTED] }}";
}

/// <summary>A reported outcome for one exact admission lease.</summary>
/// <param name="Version">The lifecycle version.</param>
/// <param name="Lease">The exact admission lease.</param>
/// <param name="Outcome">The future domain outcome.</param>
/// <param name="OccurredAt">The UTC transition time.</param>
public sealed record IdentityRequestCompletion(
    int Version,
    IdentityAdmissionLease Lease,
    IdentityCompletionOutcome Outcome,
    DateTimeOffset OccurredAt)
{
    /// <inheritdoc />
    public override string ToString() =>
        $"{nameof(IdentityRequestCompletion)} {{ RequestId = {Lease.RequestId}, Operation = {Lease.Operation}, Outcome = {Outcome}, Lease = [REDACTED] }}";
}

/// <summary>Persisted lifecycle state for one admission lease.</summary>
/// <param name="Version">The lifecycle version.</param>
/// <param name="Lease">The exact admission lease.</param>
/// <param name="State">The current lifecycle state.</param>
/// <param name="TransitionedAt">The UTC final transition time, or null while active.</param>
public sealed record IdentityRequestLifecycleRecord(
    int Version,
    IdentityAdmissionLease Lease,
    IdentityRequestLifecycleState State,
    DateTimeOffset? TransitionedAt)
{
    /// <inheritdoc />
    public override string ToString() =>
        $"{nameof(IdentityRequestLifecycleRecord)} {{ RequestId = {Lease.RequestId}, Operation = {Lease.Operation}, State = {State}, Lease = [REDACTED] }}";
}

/// <summary>Minimal structured metadata describing a lifecycle decision.</summary>
/// <param name="Version">The audit schema version.</param>
/// <param name="RequestId">The opaque request ID.</param>
/// <param name="Operation">The operation category.</param>
/// <param name="Outcome">The reported outcome.</param>
/// <param name="Status">The applied transition status.</param>
/// <param name="OccurredAt">The UTC decision time.</param>
public sealed record IdentityRequestAuditEvent(
    int Version,
    Guid RequestId,
    IdentityApiOperation Operation,
    IdentityCompletionOutcome Outcome,
    IdentityCompletionStatus Status,
    DateTimeOffset OccurredAt);

/// <summary>The pure completion decision and required replay effect.</summary>
/// <param name="Status">The deterministic transition status.</param>
/// <param name="ReplayEffect">The replay mutation to apply atomically.</param>
/// <param name="UpdatedRecord">The next lifecycle record only when state changes.</param>
/// <param name="AuditEvent">Minimal structured audit metadata.</param>
public sealed record IdentityCompletionTransition(
    IdentityCompletionStatus Status,
    IdentityReplayCompletionEffect ReplayEffect,
    IdentityRequestLifecycleRecord? UpdatedRecord,
    IdentityRequestAuditEvent AuditEvent);

/// <summary>Atomic admission and completion lifecycle boundary.</summary>
public interface IIdentityAdmissionLifecycle : IIdentityAdmissionGuard
{
    /// <summary>Atomically applies one completion and its replay effect.</summary>
    /// <param name="completion">The reported outcome for an exact lease.</param>
    /// <param name="cancellationToken">Cancellation observed before mutation.</param>
    /// <returns>The deterministic completion transition.</returns>
    ValueTask<IdentityCompletionTransition> CompleteAsync(
        IdentityRequestCompletion completion,
        CancellationToken cancellationToken);
}

/// <summary>Pure validation and transitions for an admitted request lifecycle.</summary>
public static class IdentityRequestCompletionPolicy
{
    private static readonly TimeSpan MaximumLeaseLifetime = TimeSpan.FromMinutes(2);

    /// <summary>Creates and validates an active lifecycle record after admission.</summary>
    /// <param name="lease">The admitted lease.</param>
    /// <returns>The active record.</returns>
    public static IdentityRequestLifecycleRecord Start(IdentityAdmissionLease lease)
    {
        Validate(lease);
        return new(
            IdentityContractValidator.CurrentVersion,
            lease,
            IdentityRequestLifecycleState.Active,
            null);
    }

    /// <summary>Evaluates a completion without persistence side effects.</summary>
    /// <param name="current">The persisted lifecycle record, if present.</param>
    /// <param name="completion">The untrusted completion.</param>
    /// <returns>The deterministic transition.</returns>
    public static IdentityCompletionTransition Evaluate(
        IdentityRequestLifecycleRecord? current,
        IdentityRequestCompletion completion)
    {
        Validate(completion);
        if (current is null)
        {
            return NoChange(IdentityCompletionStatus.NotFound, completion);
        }

        Validate(current);
        if (!LeaseEquals(current.Lease, completion.Lease))
        {
            return NoChange(IdentityCompletionStatus.LeaseMismatch, completion);
        }

        if (current.State != IdentityRequestLifecycleState.Active)
        {
            var appliedOutcome = current.State switch
            {
                IdentityRequestLifecycleState.Succeeded => IdentityCompletionOutcome.Success,
                IdentityRequestLifecycleState.RetryableFailure => IdentityCompletionOutcome.RetryableFailure,
                IdentityRequestLifecycleState.TerminalFailure => IdentityCompletionOutcome.TerminalFailure,
                _ => throw new ArgumentOutOfRangeException(nameof(current), "Unknown final lifecycle state."),
            };
            return NoChange(
                appliedOutcome == completion.Outcome
                    ? IdentityCompletionStatus.AlreadyApplied
                    : IdentityCompletionStatus.OutcomeConflict,
                completion);
        }

        if (completion.OccurredAt >= completion.Lease.ExpiresAt)
        {
            return NoChange(IdentityCompletionStatus.LeaseExpired, completion);
        }

        var state = completion.Outcome switch
        {
            IdentityCompletionOutcome.Success => IdentityRequestLifecycleState.Succeeded,
            IdentityCompletionOutcome.RetryableFailure => IdentityRequestLifecycleState.RetryableFailure,
            IdentityCompletionOutcome.TerminalFailure => IdentityRequestLifecycleState.TerminalFailure,
            _ => throw new ArgumentOutOfRangeException(nameof(completion), "Unknown completion outcome."),
        };
        var status = completion.Outcome == IdentityCompletionOutcome.RetryableFailure
            ? IdentityCompletionStatus.ReleasedForRetry
            : IdentityCompletionStatus.Completed;
        var effect = completion.Outcome == IdentityCompletionOutcome.RetryableFailure
            ? IdentityReplayCompletionEffect.Release
            : IdentityReplayCompletionEffect.Complete;
        var updated = current with { State = state, TransitionedAt = completion.OccurredAt };
        return new(status, effect, updated, Audit(completion, status));
    }

    /// <summary>Validates a short-lived admission lease.</summary>
    /// <param name="lease">The untrusted lease.</param>
    public static void Validate(IdentityAdmissionLease lease)
    {
        ArgumentNullException.ThrowIfNull(lease);
        if (lease.Version != IdentityContractValidator.CurrentVersion ||
            lease.RequestId == Guid.Empty ||
            !Enum.IsDefined(lease.Operation))
        {
            throw new ArgumentException("Admission lease identity is invalid.", nameof(lease));
        }

        ValidateHash(lease.FingerprintHash, nameof(lease.FingerprintHash));
        ValidateUtc(lease.AdmittedAt, nameof(lease.AdmittedAt));
        ValidateUtc(lease.ExpiresAt, nameof(lease.ExpiresAt));
        if (lease.ExpiresAt <= lease.AdmittedAt || lease.ExpiresAt - lease.AdmittedAt > MaximumLeaseLifetime)
        {
            throw new ArgumentException("Admission lease lifetime is invalid.", nameof(lease));
        }
    }

    private static void Validate(IdentityRequestCompletion completion)
    {
        ArgumentNullException.ThrowIfNull(completion);
        if (completion.Version != IdentityContractValidator.CurrentVersion || !Enum.IsDefined(completion.Outcome))
        {
            throw new ArgumentException("Completion identity is invalid.", nameof(completion));
        }

        Validate(completion.Lease);
        ValidateUtc(completion.OccurredAt, nameof(completion.OccurredAt));
        if (completion.OccurredAt < completion.Lease.AdmittedAt)
        {
            throw new ArgumentException("Completion cannot precede admission.", nameof(completion));
        }
    }

    private static void Validate(IdentityRequestLifecycleRecord record)
    {
        if (record.Version != IdentityContractValidator.CurrentVersion || !Enum.IsDefined(record.State))
        {
            throw new ArgumentException("Lifecycle record identity is invalid.", nameof(record));
        }

        Validate(record.Lease);
        if ((record.State == IdentityRequestLifecycleState.Active) != (record.TransitionedAt is null))
        {
            throw new ArgumentException("Lifecycle transition state is inconsistent.", nameof(record));
        }

        if (record.TransitionedAt is { } transitionedAt)
        {
            ValidateUtc(transitionedAt, nameof(record.TransitionedAt));
            if (transitionedAt < record.Lease.AdmittedAt || transitionedAt >= record.Lease.ExpiresAt)
            {
                throw new ArgumentException("Lifecycle transition time is outside its lease.", nameof(record));
            }
        }
    }

    private static IdentityCompletionTransition NoChange(
        IdentityCompletionStatus status,
        IdentityRequestCompletion completion) =>
        new(status, IdentityReplayCompletionEffect.None, null, Audit(completion, status));

    private static IdentityRequestAuditEvent Audit(
        IdentityRequestCompletion completion,
        IdentityCompletionStatus status) =>
        new(
            IdentityContractValidator.CurrentVersion,
            completion.Lease.RequestId,
            completion.Lease.Operation,
            completion.Outcome,
            status,
            completion.OccurredAt);

    private static bool LeaseEquals(IdentityAdmissionLease left, IdentityAdmissionLease right) =>
        left.Version == right.Version &&
        left.RequestId == right.RequestId &&
        left.Operation == right.Operation &&
        left.AdmittedAt == right.AdmittedAt &&
        left.ExpiresAt == right.ExpiresAt &&
        CryptographicOperations.FixedTimeEquals(
            Encoding.ASCII.GetBytes(left.FingerprintHash),
            Encoding.ASCII.GetBytes(right.FingerprintHash));

    private static void ValidateHash(string value, string parameterName)
    {
        if (string.IsNullOrWhiteSpace(value) ||
            value.Length is < 32 or > 512 ||
            value.Any(character => !char.IsAsciiLetterOrDigit(character) && character is not '-' and not '_'))
        {
            throw new ArgumentException("Hash must be bounded, unpadded Base64url text.", parameterName);
        }
    }

    private static void ValidateUtc(DateTimeOffset value, string parameterName)
    {
        if (value.Offset != TimeSpan.Zero)
        {
            throw new ArgumentException("Timestamp must be UTC.", parameterName);
        }
    }
}
