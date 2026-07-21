namespace KeyDeckStudio.Identity;

/// <summary>A server-authored receipt for bytes completed into private quarantine.</summary>
/// <param name="Version">The contract version.</param>
/// <param name="ReservationId">The bound upload reservation ID.</param>
/// <param name="UserAccountId">The reservation owner ID.</param>
/// <param name="ExpectedReservationRevision">The exact active reservation revision.</param>
/// <param name="QuarantineObjectId">An opaque server-generated quarantine object ID.</param>
/// <param name="ObservedSizeBytes">The byte count observed by the server.</param>
/// <param name="ServerContentSha256">The lowercase SHA-256 calculated by the server.</param>
/// <param name="CompletedAt">The UTC server completion time.</param>
public sealed record PrivateMediaUploadQuarantineCompletionReceipt(
    int Version,
    Guid ReservationId,
    Guid UserAccountId,
    long ExpectedReservationRevision,
    Guid QuarantineObjectId,
    long ObservedSizeBytes,
    string ServerContentSha256,
    DateTimeOffset CompletedAt)
{
    /// <inheritdoc />
    public override string ToString() =>
        $"{nameof(PrivateMediaUploadQuarantineCompletionReceipt)} {{ Reservation = [REDACTED], Owner = [REDACTED], Object = [REDACTED], Hash = [REDACTED] }}";
}

/// <summary>A reservation and its optional immutable quarantine-completion receipt.</summary>
/// <param name="Version">The contract version.</param>
/// <param name="Reservation">The reservation state.</param>
/// <param name="QuarantineCompletion">The server receipt after successful completion.</param>
public sealed record PrivateMediaUploadReservationAggregate(
    int Version,
    PrivateMediaUploadReservation Reservation,
    PrivateMediaUploadQuarantineCompletionReceipt? QuarantineCompletion)
{
    /// <inheritdoc />
    public override string ToString() =>
        $"{nameof(PrivateMediaUploadReservationAggregate)} {{ Reservation = [REDACTED], Completion = [REDACTED] }}";
}

internal enum PrivateMediaUploadQuarantineCompletionStatus
{
    Applied = 0,
    Replayed = 1,
    ReplayConflict = 2,
    ReservationMismatch = 3,
    RevisionConflict = 4,
    InvalidState = 5,
    ObservedSizeMismatch = 6,
}

internal sealed record PrivateMediaUploadQuotaRelease(
    int Version,
    Guid ReservationId,
    Guid UserAccountId,
    long ReservedBytes,
    long ReservationRevision,
    DateTimeOffset ReleasedAt);

internal sealed record PrivateMediaUploadQuarantineCompletionResult(
    PrivateMediaUploadQuarantineCompletionStatus Status,
    PrivateMediaUploadReservationAggregate? Aggregate,
    PrivateMediaUploadQuotaRelease? QuotaRelease);

internal static class PrivateMediaUploadQuarantineCompletionTransition
{
    public static PrivateMediaUploadQuarantineCompletionResult Complete(
        PrivateMediaUploadReservationAggregate aggregate,
        PrivateMediaUploadQuarantineCompletionReceipt receipt)
    {
        ArgumentNullException.ThrowIfNull(aggregate);
        ArgumentNullException.ThrowIfNull(receipt);
        PrivateMediaUploadQuarantineCompletionContractValidator.Validate(aggregate);
        PrivateMediaUploadQuarantineCompletionContractValidator.Validate(receipt);

        var reservation = aggregate.Reservation;
        if (receipt.ReservationId != reservation.ReservationId ||
            receipt.UserAccountId != reservation.Intent.UserAccountId)
        {
            return Result(PrivateMediaUploadQuarantineCompletionStatus.ReservationMismatch);
        }

        if (reservation.Status == PrivateMediaUploadReservationStatus.Quarantined)
        {
            return aggregate.QuarantineCompletion == receipt
                ? Result(PrivateMediaUploadQuarantineCompletionStatus.Replayed, aggregate)
                : Result(PrivateMediaUploadQuarantineCompletionStatus.ReplayConflict);
        }

        if (receipt.ExpectedReservationRevision != reservation.Revision)
        {
            return Result(PrivateMediaUploadQuarantineCompletionStatus.RevisionConflict);
        }

        if (reservation.Status != PrivateMediaUploadReservationStatus.Active ||
            receipt.CompletedAt < reservation.UpdatedAt ||
            receipt.CompletedAt >= reservation.ExpiresAt)
        {
            return Result(PrivateMediaUploadQuarantineCompletionStatus.InvalidState);
        }

        if (receipt.ObservedSizeBytes != reservation.Intent.DeclaredSizeBytes)
        {
            return Result(PrivateMediaUploadQuarantineCompletionStatus.ObservedSizeMismatch);
        }

        var completedReservation = reservation with
        {
            Status = PrivateMediaUploadReservationStatus.Quarantined,
            Revision = reservation.Revision + 1,
            UpdatedAt = receipt.CompletedAt,
        };
        var completedAggregate = aggregate with
        {
            Reservation = completedReservation,
            QuarantineCompletion = receipt,
        };
        PrivateMediaUploadQuarantineCompletionContractValidator.Validate(completedAggregate);

        var release = new PrivateMediaUploadQuotaRelease(
            IdentityContractValidator.CurrentVersion,
            reservation.ReservationId,
            reservation.Intent.UserAccountId,
            reservation.Intent.DeclaredSizeBytes,
            completedReservation.Revision,
            receipt.CompletedAt);
        return new(PrivateMediaUploadQuarantineCompletionStatus.Applied, completedAggregate, release);
    }

    private static PrivateMediaUploadQuarantineCompletionResult Result(
        PrivateMediaUploadQuarantineCompletionStatus status,
        PrivateMediaUploadReservationAggregate? aggregate = null) =>
        new(status, aggregate, QuotaRelease: null);
}

/// <summary>Pure validation for server-owned quarantine-completion contracts.</summary>
public static class PrivateMediaUploadQuarantineCompletionContractValidator
{
    /// <summary>Validates a server-authored quarantine-completion receipt.</summary>
    /// <param name="value">The untrusted persisted or wire value.</param>
    public static void Validate(PrivateMediaUploadQuarantineCompletionReceipt value)
    {
        ArgumentNullException.ThrowIfNull(value);
        ValidateVersion(value.Version);
        ValidateId(value.ReservationId, nameof(value.ReservationId));
        ValidateId(value.UserAccountId, nameof(value.UserAccountId));
        ValidateId(value.QuarantineObjectId, nameof(value.QuarantineObjectId));
        if (value.ExpectedReservationRevision < 1)
        {
            throw new ArgumentException("Expected reservation revision must be positive.", nameof(value));
        }

        if (value.ObservedSizeBytes < 1)
        {
            throw new ArgumentException("Observed size must be positive.", nameof(value));
        }

        if (value.ServerContentSha256 is null ||
            value.ServerContentSha256.Length != 64 ||
            value.ServerContentSha256.Any(character => character is not (>= '0' and <= '9') and not (>= 'a' and <= 'f')))
        {
            throw new ArgumentException("Server SHA-256 must be 64 lowercase hexadecimal characters.", nameof(value));
        }

        ValidateUtc(value.CompletedAt, nameof(value.CompletedAt));
    }

    /// <summary>Validates reservation and completion-receipt consistency.</summary>
    /// <param name="value">The untrusted persisted aggregate.</param>
    public static void Validate(PrivateMediaUploadReservationAggregate value)
    {
        ArgumentNullException.ThrowIfNull(value);
        ValidateVersion(value.Version);
        PrivateMediaUploadReservationContractValidator.Validate(value.Reservation);

        if (value.Reservation.Status != PrivateMediaUploadReservationStatus.Quarantined)
        {
            if (value.QuarantineCompletion is not null)
            {
                throw new ArgumentException("Only a quarantined reservation may contain a completion receipt.", nameof(value));
            }

            return;
        }

        if (value.QuarantineCompletion is null)
        {
            throw new ArgumentException("A quarantined reservation requires a completion receipt.", nameof(value));
        }

        var receipt = value.QuarantineCompletion;
        Validate(receipt);
        if (receipt.ReservationId != value.Reservation.ReservationId ||
            receipt.UserAccountId != value.Reservation.Intent.UserAccountId ||
            receipt.ExpectedReservationRevision + 1 != value.Reservation.Revision ||
            receipt.ObservedSizeBytes != value.Reservation.Intent.DeclaredSizeBytes ||
            receipt.CompletedAt != value.Reservation.UpdatedAt ||
            receipt.CompletedAt >= value.Reservation.ExpiresAt)
        {
            throw new ArgumentException("Quarantine completion does not match its reservation.", nameof(value));
        }
    }

    private static void ValidateVersion(int version)
    {
        if (version != IdentityContractValidator.CurrentVersion)
        {
            throw new ArgumentOutOfRangeException(nameof(version), version, "Unsupported quarantine-completion version.");
        }
    }

    private static void ValidateId(Guid value, string parameterName)
    {
        if (value == Guid.Empty)
        {
            throw new ArgumentException("An opaque ID cannot be empty.", parameterName);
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
