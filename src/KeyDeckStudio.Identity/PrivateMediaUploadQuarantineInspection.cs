namespace KeyDeckStudio.Identity;

/// <summary>Server-owned malware inspection outcomes.</summary>
public enum PrivateMediaMalwareInspectionOutcome
{
    /// <summary>No server inspection result exists.</summary>
    NotInspected = 0,
    /// <summary>The server scanner reported no detected malware.</summary>
    Clean = 1,
    /// <summary>The server scanner detected malware.</summary>
    Detected = 2,
    /// <summary>The server scanner could not produce a trustworthy result.</summary>
    Failed = 3,
}

/// <summary>Server-owned bounded decode inspection outcomes.</summary>
public enum PrivateMediaDecodeInspectionOutcome
{
    /// <summary>No bounded server decode result exists.</summary>
    NotInspected = 0,
    /// <summary>The bounded server decode was valid.</summary>
    Valid = 1,
    /// <summary>The bounded server decode rejected the media.</summary>
    Invalid = 2,
    /// <summary>The bounded server decode could not produce a trustworthy result.</summary>
    Failed = 3,
}

/// <summary>Immutable server-authored quarantine inspection facts.</summary>
/// <param name="Version">The contract version.</param>
/// <param name="ReservationId">The bound quarantined reservation ID.</param>
/// <param name="UserAccountId">The reservation owner ID.</param>
/// <param name="ExpectedReservationRevision">The exact quarantined reservation revision.</param>
/// <param name="QuarantineObjectId">The opaque completed quarantine object ID.</param>
/// <param name="DetectedMimeType">The bounded lowercase MIME independently detected by the server.</param>
/// <param name="SignatureMatchesDetectedMime">Whether server signature inspection matched detected MIME.</param>
/// <param name="MalwareOutcome">The server malware inspection outcome.</param>
/// <param name="DecodeOutcome">The bounded server decode inspection outcome.</param>
/// <param name="InspectedAt">The UTC server inspection time.</param>
public sealed record PrivateMediaUploadQuarantineInspectionFacts(
    int Version,
    Guid ReservationId,
    Guid UserAccountId,
    long ExpectedReservationRevision,
    Guid QuarantineObjectId,
    string DetectedMimeType,
    bool SignatureMatchesDetectedMime,
    PrivateMediaMalwareInspectionOutcome MalwareOutcome,
    PrivateMediaDecodeInspectionOutcome DecodeOutcome,
    DateTimeOffset InspectedAt)
{
    /// <inheritdoc />
    public override string ToString() =>
        $"{nameof(PrivateMediaUploadQuarantineInspectionFacts)} {{ Target = [REDACTED], DetectedMime = [REDACTED], Malware = {MalwareOutcome}, Decode = {DecodeOutcome} }}";
}

/// <summary>A completed quarantine reservation and its optional immutable inspection facts.</summary>
/// <param name="Version">The contract version.</param>
/// <param name="Completion">The validated quarantine completion state.</param>
/// <param name="InspectionFacts">The server facts after inspection, or null before inspection.</param>
public sealed record PrivateMediaUploadQuarantineInspectionState(
    int Version,
    PrivateMediaUploadReservationAggregate Completion,
    PrivateMediaUploadQuarantineInspectionFacts? InspectionFacts)
{
    /// <inheritdoc />
    public override string ToString() =>
        $"{nameof(PrivateMediaUploadQuarantineInspectionState)} {{ Completion = [REDACTED], Inspection = [REDACTED] }}";
}

internal enum PrivateMediaUploadQuarantineInspectionStatus
{
    Applied = 0,
    Replayed = 1,
    ReplayConflict = 2,
    TargetMismatch = 3,
    RevisionConflict = 4,
    InvalidTimeline = 5,
}

internal enum PrivateMediaUploadQuarantineInspectionDisposition
{
    Rejected = 0,
    AcceptedForProcessing = 1,
}

internal sealed record PrivateMediaUploadQuarantineInspectionResult(
    PrivateMediaUploadQuarantineInspectionStatus Status,
    PrivateMediaUploadQuarantineInspectionDisposition? Disposition,
    PrivateMediaUploadQuarantineInspectionState? State);

internal static class PrivateMediaUploadQuarantineInspectionTransition
{
    public static PrivateMediaUploadQuarantineInspectionResult Inspect(
        PrivateMediaUploadQuarantineInspectionState state,
        PrivateMediaUploadQuarantineInspectionFacts facts)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(facts);
        PrivateMediaUploadQuarantineInspectionContractValidator.Validate(state);
        PrivateMediaUploadQuarantineInspectionContractValidator.Validate(facts);

        var reservation = state.Completion.Reservation;
        var completion = state.Completion.QuarantineCompletion!;
        if (facts.ReservationId != reservation.ReservationId ||
            facts.UserAccountId != reservation.Intent.UserAccountId ||
            facts.QuarantineObjectId != completion.QuarantineObjectId)
        {
            return Result(PrivateMediaUploadQuarantineInspectionStatus.TargetMismatch);
        }

        if (state.InspectionFacts is not null)
        {
            if (state.InspectionFacts != facts)
            {
                return Result(PrivateMediaUploadQuarantineInspectionStatus.ReplayConflict);
            }

            return new(
                PrivateMediaUploadQuarantineInspectionStatus.Replayed,
                Evaluate(reservation, facts),
                state);
        }

        if (facts.ExpectedReservationRevision != reservation.Revision)
        {
            return Result(PrivateMediaUploadQuarantineInspectionStatus.RevisionConflict);
        }

        if (facts.InspectedAt < completion.CompletedAt)
        {
            return Result(PrivateMediaUploadQuarantineInspectionStatus.InvalidTimeline);
        }

        var inspected = state with { InspectionFacts = facts };
        PrivateMediaUploadQuarantineInspectionContractValidator.Validate(inspected);
        return new(
            PrivateMediaUploadQuarantineInspectionStatus.Applied,
            Evaluate(reservation, facts),
            inspected);
    }

    private static PrivateMediaUploadQuarantineInspectionDisposition Evaluate(
        PrivateMediaUploadReservation reservation,
        PrivateMediaUploadQuarantineInspectionFacts facts) =>
        string.Equals(
            facts.DetectedMimeType,
            reservation.Intent.DeclaredMimeType,
            StringComparison.Ordinal) &&
        facts.SignatureMatchesDetectedMime &&
        facts.MalwareOutcome == PrivateMediaMalwareInspectionOutcome.Clean &&
        facts.DecodeOutcome == PrivateMediaDecodeInspectionOutcome.Valid
            ? PrivateMediaUploadQuarantineInspectionDisposition.AcceptedForProcessing
            : PrivateMediaUploadQuarantineInspectionDisposition.Rejected;

    private static PrivateMediaUploadQuarantineInspectionResult Result(
        PrivateMediaUploadQuarantineInspectionStatus status) =>
        new(status, Disposition: null, State: null);
}

/// <summary>Pure validation for server-owned quarantine inspection contracts.</summary>
public static class PrivateMediaUploadQuarantineInspectionContractValidator
{
    /// <summary>Validates immutable server inspection facts.</summary>
    /// <param name="value">The untrusted persisted or wire value.</param>
    public static void Validate(PrivateMediaUploadQuarantineInspectionFacts value)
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

        if (value.DetectedMimeType is null ||
            value.DetectedMimeType.Length is < 3 or > 64 ||
            value.DetectedMimeType.Any(character =>
                !char.IsAsciiLetterOrDigit(character) && character is not '/' and not '+' and not '-' and not '.') ||
            value.DetectedMimeType.Any(char.IsUpper))
        {
            throw new ArgumentException("Detected MIME must be bounded lowercase ASCII.", nameof(value));
        }

        if (!Enum.IsDefined(value.MalwareOutcome) ||
            value.MalwareOutcome == PrivateMediaMalwareInspectionOutcome.NotInspected ||
            !Enum.IsDefined(value.DecodeOutcome) ||
            value.DecodeOutcome == PrivateMediaDecodeInspectionOutcome.NotInspected)
        {
            throw new ArgumentException("Inspection facts must contain explicit server outcomes.", nameof(value));
        }

        ValidateUtc(value.InspectedAt, nameof(value.InspectedAt));
    }

    /// <summary>Validates quarantine completion and optional inspection consistency.</summary>
    /// <param name="value">The untrusted persisted state.</param>
    public static void Validate(PrivateMediaUploadQuarantineInspectionState value)
    {
        ArgumentNullException.ThrowIfNull(value);
        ValidateVersion(value.Version);
        PrivateMediaUploadQuarantineCompletionContractValidator.Validate(value.Completion);
        if (value.InspectionFacts is null)
        {
            return;
        }

        var facts = value.InspectionFacts;
        Validate(facts);
        var reservation = value.Completion.Reservation;
        var completion = value.Completion.QuarantineCompletion!;
        if (facts.ReservationId != reservation.ReservationId ||
            facts.UserAccountId != reservation.Intent.UserAccountId ||
            facts.ExpectedReservationRevision != reservation.Revision ||
            facts.QuarantineObjectId != completion.QuarantineObjectId ||
            facts.InspectedAt < completion.CompletedAt)
        {
            throw new ArgumentException("Quarantine inspection does not match its completed reservation.", nameof(value));
        }
    }

    private static void ValidateVersion(int version)
    {
        if (version != IdentityContractValidator.CurrentVersion)
        {
            throw new ArgumentOutOfRangeException(nameof(version), version, "Unsupported quarantine-inspection version.");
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
