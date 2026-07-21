using KeyDeckStudio.Core.Future;

namespace KeyDeckStudio.Identity;

/// <summary>Allowlisted server-owned media processing profiles.</summary>
public enum PrivateMediaProcessingProfile
{
    /// <summary>No processing profile is selected.</summary>
    None = 0,
    /// <summary>The version-one bounded sound-clip profile.</summary>
    SoundClipStandardV1 = 1,
    /// <summary>The version-one bounded video-meme profile.</summary>
    VideoMemeStandardV1 = 2,
}

/// <summary>Lifecycle states of a future bounded processing lease.</summary>
public enum PrivateMediaProcessingLeaseStatus
{
    /// <summary>No server lease has been initialized.</summary>
    Uninitialized = 0,
    /// <summary>The bounded lease is active.</summary>
    Active = 1,
    /// <summary>The server reported successful bounded processing.</summary>
    Completed = 2,
    /// <summary>The server reported bounded processing failure.</summary>
    Failed = 3,
    /// <summary>The server observed the lease after expiry.</summary>
    Expired = 4,
}

/// <summary>Server-defined resource limits for one processing lease.</summary>
/// <param name="Version">The contract version.</param>
/// <param name="MaximumExecutionSeconds">The maximum worker execution time.</param>
/// <param name="MaximumMemoryBytes">The maximum worker memory allowance.</param>
/// <param name="MaximumOutputBytes">The maximum total derived output size.</param>
/// <param name="MaximumAttempts">The maximum bounded attempts.</param>
/// <param name="LeaseDurationSeconds">The exact lease lifetime.</param>
public sealed record PrivateMediaProcessingResourceLimits(
    int Version,
    int MaximumExecutionSeconds,
    long MaximumMemoryBytes,
    long MaximumOutputBytes,
    int MaximumAttempts,
    int LeaseDurationSeconds);

/// <summary>A server-generated bounded processing lease with no executable command.</summary>
/// <param name="Version">The contract version.</param>
/// <param name="JobId">The opaque server-generated processing job ID.</param>
/// <param name="ReservationId">The bound reservation ID.</param>
/// <param name="UserAccountId">The reservation owner ID.</param>
/// <param name="ExpectedReservationRevision">The exact reservation revision.</param>
/// <param name="QuarantineObjectId">The opaque quarantine object ID.</param>
/// <param name="ExpectedMetadataExtractedAt">The exact accepted metadata timestamp.</param>
/// <param name="Profile">The allowlisted server processing profile.</param>
/// <param name="Limits">The snapshotted server resource limits.</param>
/// <param name="Status">The lease lifecycle state.</param>
/// <param name="Revision">The monotonic lease revision.</param>
/// <param name="Attempt">The bounded current attempt number.</param>
/// <param name="CreatedAt">The UTC creation time.</param>
/// <param name="UpdatedAt">The UTC last-update time.</param>
/// <param name="ExpiresAt">The exact UTC lease expiry.</param>
public sealed record PrivateMediaProcessingLease(
    int Version,
    Guid JobId,
    Guid ReservationId,
    Guid UserAccountId,
    long ExpectedReservationRevision,
    Guid QuarantineObjectId,
    DateTimeOffset ExpectedMetadataExtractedAt,
    PrivateMediaProcessingProfile Profile,
    PrivateMediaProcessingResourceLimits Limits,
    PrivateMediaProcessingLeaseStatus Status,
    long Revision,
    int Attempt,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    DateTimeOffset ExpiresAt)
{
    /// <inheritdoc />
    public override string ToString() =>
        $"{nameof(PrivateMediaProcessingLease)} {{ Target = [REDACTED], Profile = {Profile}, Limits = [REDACTED], Status = {Status}, Revision = {Revision} }}";
}

/// <summary>One accepted metadata state and its optional bounded processing lease.</summary>
/// <param name="Version">The contract version.</param>
/// <param name="Metadata">The validated server-extracted metadata state.</param>
/// <param name="Lease">The server lease, or null before creation.</param>
public sealed record PrivateMediaProcessingState(
    int Version,
    PrivateMediaUploadMetadataState Metadata,
    PrivateMediaProcessingLease? Lease)
{
    /// <inheritdoc />
    public override string ToString() =>
        $"{nameof(PrivateMediaProcessingState)} {{ Metadata = [REDACTED], Lease = [REDACTED] }}";
}

/// <summary>Server processing completion outcomes.</summary>
public enum PrivateMediaProcessingCompletionOutcome
{
    /// <summary>Bounded processing failed.</summary>
    Failed = 0,
    /// <summary>Bounded processing succeeded.</summary>
    Succeeded = 1,
}

/// <summary>A server-owned processing completion observation.</summary>
/// <param name="Version">The contract version.</param>
/// <param name="JobId">The processing job ID.</param>
/// <param name="ReservationId">The bound reservation ID.</param>
/// <param name="ExpectedRevision">The exact active lease revision.</param>
/// <param name="Attempt">The exact active attempt.</param>
/// <param name="Outcome">The generic processing outcome.</param>
/// <param name="CompletedAt">The UTC completion time before lease expiry.</param>
public sealed record PrivateMediaProcessingCompletionObservation(
    int Version,
    Guid JobId,
    Guid ReservationId,
    long ExpectedRevision,
    int Attempt,
    PrivateMediaProcessingCompletionOutcome Outcome,
    DateTimeOffset CompletedAt);

/// <summary>A server-owned processing lease-expiry observation.</summary>
/// <param name="Version">The contract version.</param>
/// <param name="JobId">The processing job ID.</param>
/// <param name="ReservationId">The bound reservation ID.</param>
/// <param name="ExpectedRevision">The exact active lease revision.</param>
/// <param name="ObservedAt">The UTC time at or after expiry.</param>
public sealed record PrivateMediaProcessingExpiryObservation(
    int Version,
    Guid JobId,
    Guid ReservationId,
    long ExpectedRevision,
    DateTimeOffset ObservedAt);

internal enum PrivateMediaProcessingTransitionStatus
{
    Applied = 0,
    Replayed = 1,
    ReplayConflict = 2,
    MetadataNotAccepted = 3,
    TargetMismatch = 4,
    ProfileMismatch = 5,
    RevisionConflict = 6,
    InvalidState = 7,
}

internal sealed record PrivateMediaProcessingTransitionResult(
    PrivateMediaProcessingTransitionStatus Status,
    PrivateMediaProcessingState? State);

internal static class PrivateMediaProcessingTransition
{
    public static PrivateMediaProcessingTransitionResult Create(
        PrivateMediaProcessingState state,
        PrivateMediaProcessingLease proposedLease)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(proposedLease);
        PrivateMediaProcessingContractValidator.Validate(state);
        PrivateMediaProcessingContractValidator.Validate(proposedLease);

        var metadataFacts = state.Metadata.MetadataFacts;
        var reservation = state.Metadata.Inspection.Completion.Reservation;
        if (metadataFacts is null ||
            !PrivateMediaUploadMetadataTransition.MetadataIsAccepted(
                reservation.Intent.AssetType,
                metadataFacts))
        {
            return Result(PrivateMediaProcessingTransitionStatus.MetadataNotAccepted);
        }

        if (proposedLease.Status != PrivateMediaProcessingLeaseStatus.Active ||
            proposedLease.Revision != 1 ||
            proposedLease.Attempt != 1 ||
            proposedLease.CreatedAt != proposedLease.UpdatedAt ||
            proposedLease.CreatedAt < metadataFacts.ExtractedAt)
        {
            return Result(PrivateMediaProcessingTransitionStatus.InvalidState);
        }

        if (state.Lease is not null)
        {
            return SameCreation(state.Lease, proposedLease)
                ? Result(PrivateMediaProcessingTransitionStatus.Replayed, state)
                : Result(PrivateMediaProcessingTransitionStatus.ReplayConflict);
        }

        var completion = state.Metadata.Inspection.Completion.QuarantineCompletion!;
        if (proposedLease.ReservationId != reservation.ReservationId ||
            proposedLease.UserAccountId != reservation.Intent.UserAccountId ||
            proposedLease.QuarantineObjectId != completion.QuarantineObjectId ||
            proposedLease.ExpectedMetadataExtractedAt != metadataFacts.ExtractedAt)
        {
            return Result(PrivateMediaProcessingTransitionStatus.TargetMismatch);
        }

        if (proposedLease.ExpectedReservationRevision != reservation.Revision)
        {
            return Result(PrivateMediaProcessingTransitionStatus.RevisionConflict);
        }

        if (proposedLease.Profile != RequiredProfile(reservation.Intent.AssetType))
        {
            return Result(PrivateMediaProcessingTransitionStatus.ProfileMismatch);
        }

        var created = state with { Lease = proposedLease };
        PrivateMediaProcessingContractValidator.Validate(created);
        return Result(PrivateMediaProcessingTransitionStatus.Applied, created);
    }

    public static PrivateMediaProcessingTransitionResult Complete(
        PrivateMediaProcessingState state,
        PrivateMediaProcessingCompletionObservation observation)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(observation);
        PrivateMediaProcessingContractValidator.Validate(state);
        PrivateMediaProcessingContractValidator.Validate(observation);
        var lease = state.Lease;
        if (lease is null ||
            observation.JobId != lease.JobId ||
            observation.ReservationId != lease.ReservationId)
        {
            return Result(PrivateMediaProcessingTransitionStatus.TargetMismatch);
        }

        var targetStatus = observation.Outcome == PrivateMediaProcessingCompletionOutcome.Succeeded
            ? PrivateMediaProcessingLeaseStatus.Completed
            : PrivateMediaProcessingLeaseStatus.Failed;
        if (lease.Status is PrivateMediaProcessingLeaseStatus.Completed or PrivateMediaProcessingLeaseStatus.Failed)
        {
            return lease.Status == targetStatus &&
                   observation.ExpectedRevision + 1 == lease.Revision &&
                   observation.Attempt == lease.Attempt &&
                   observation.CompletedAt == lease.UpdatedAt
                ? Result(PrivateMediaProcessingTransitionStatus.Replayed, state)
                : Result(PrivateMediaProcessingTransitionStatus.ReplayConflict);
        }

        if (observation.ExpectedRevision != lease.Revision)
        {
            return Result(PrivateMediaProcessingTransitionStatus.RevisionConflict);
        }

        if (lease.Status != PrivateMediaProcessingLeaseStatus.Active ||
            observation.Attempt != lease.Attempt ||
            observation.CompletedAt < lease.UpdatedAt ||
            observation.CompletedAt >= lease.ExpiresAt)
        {
            return Result(PrivateMediaProcessingTransitionStatus.InvalidState);
        }

        var completed = lease with
        {
            Status = targetStatus,
            Revision = lease.Revision + 1,
            UpdatedAt = observation.CompletedAt,
        };
        var result = state with { Lease = completed };
        PrivateMediaProcessingContractValidator.Validate(result);
        return Result(PrivateMediaProcessingTransitionStatus.Applied, result);
    }

    public static PrivateMediaProcessingTransitionResult Expire(
        PrivateMediaProcessingState state,
        PrivateMediaProcessingExpiryObservation observation)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(observation);
        PrivateMediaProcessingContractValidator.Validate(state);
        PrivateMediaProcessingContractValidator.Validate(observation);
        var lease = state.Lease;
        if (lease is null ||
            observation.JobId != lease.JobId ||
            observation.ReservationId != lease.ReservationId)
        {
            return Result(PrivateMediaProcessingTransitionStatus.TargetMismatch);
        }

        if (lease.Status == PrivateMediaProcessingLeaseStatus.Expired)
        {
            return observation.ExpectedRevision + 1 == lease.Revision &&
                   observation.ObservedAt == lease.UpdatedAt
                ? Result(PrivateMediaProcessingTransitionStatus.Replayed, state)
                : Result(PrivateMediaProcessingTransitionStatus.ReplayConflict);
        }

        if (observation.ExpectedRevision != lease.Revision)
        {
            return Result(PrivateMediaProcessingTransitionStatus.RevisionConflict);
        }

        if (lease.Status != PrivateMediaProcessingLeaseStatus.Active ||
            observation.ObservedAt < lease.ExpiresAt)
        {
            return Result(PrivateMediaProcessingTransitionStatus.InvalidState);
        }

        var expired = lease with
        {
            Status = PrivateMediaProcessingLeaseStatus.Expired,
            Revision = lease.Revision + 1,
            UpdatedAt = observation.ObservedAt,
        };
        var result = state with { Lease = expired };
        PrivateMediaProcessingContractValidator.Validate(result);
        return Result(PrivateMediaProcessingTransitionStatus.Applied, result);
    }

    internal static PrivateMediaProcessingProfile RequiredProfile(MediaAssetType assetType) =>
        assetType switch
        {
            MediaAssetType.SoundClip => PrivateMediaProcessingProfile.SoundClipStandardV1,
            MediaAssetType.VideoMeme => PrivateMediaProcessingProfile.VideoMemeStandardV1,
            _ => PrivateMediaProcessingProfile.None,
        };

    private static bool SameCreation(
        PrivateMediaProcessingLease existing,
        PrivateMediaProcessingLease proposed) =>
        existing.Version == proposed.Version &&
        existing.JobId == proposed.JobId &&
        existing.ReservationId == proposed.ReservationId &&
        existing.UserAccountId == proposed.UserAccountId &&
        existing.ExpectedReservationRevision == proposed.ExpectedReservationRevision &&
        existing.QuarantineObjectId == proposed.QuarantineObjectId &&
        existing.ExpectedMetadataExtractedAt == proposed.ExpectedMetadataExtractedAt &&
        existing.Profile == proposed.Profile &&
        existing.Limits == proposed.Limits &&
        existing.Attempt == proposed.Attempt &&
        existing.CreatedAt == proposed.CreatedAt &&
        existing.ExpiresAt == proposed.ExpiresAt;

    private static PrivateMediaProcessingTransitionResult Result(
        PrivateMediaProcessingTransitionStatus status,
        PrivateMediaProcessingState? state = null) =>
        new(status, state);
}

/// <summary>Pure validation for bounded server processing leases.</summary>
public static class PrivateMediaProcessingContractValidator
{
    /// <summary>Validates server processing resource limits.</summary>
    /// <param name="value">The untrusted persisted limits.</param>
    public static void Validate(PrivateMediaProcessingResourceLimits value)
    {
        ArgumentNullException.ThrowIfNull(value);
        ValidateVersion(value.Version);
        if (value.MaximumExecutionSeconds is < 1 or > 300 ||
            value.MaximumMemoryBytes is < 64L * 1024 * 1024 or > 2L * 1024 * 1024 * 1024 ||
            value.MaximumOutputBytes is < 1 or > 500L * 1024 * 1024 ||
            value.MaximumAttempts is < 1 or > 3 ||
            value.LeaseDurationSeconds is < 30 or > 600 ||
            value.MaximumExecutionSeconds > value.LeaseDurationSeconds)
        {
            throw new ArgumentException("Processing resource limits are invalid.", nameof(value));
        }
    }

    /// <summary>Validates one bounded server processing lease.</summary>
    /// <param name="value">The untrusted persisted lease.</param>
    public static void Validate(PrivateMediaProcessingLease value)
    {
        ArgumentNullException.ThrowIfNull(value);
        ValidateVersion(value.Version);
        ValidateId(value.JobId, nameof(value.JobId));
        ValidateId(value.ReservationId, nameof(value.ReservationId));
        ValidateId(value.UserAccountId, nameof(value.UserAccountId));
        ValidateId(value.QuarantineObjectId, nameof(value.QuarantineObjectId));
        Validate(value.Limits);
        if (!Enum.IsDefined(value.Profile) || value.Profile == PrivateMediaProcessingProfile.None ||
            !Enum.IsDefined(value.Status) || value.Status == PrivateMediaProcessingLeaseStatus.Uninitialized ||
            value.ExpectedReservationRevision < 1 || value.Revision < 1 ||
            value.Attempt < 1 || value.Attempt > value.Limits.MaximumAttempts)
        {
            throw new ArgumentException("Processing lease discriminators or revisions are invalid.", nameof(value));
        }

        ValidateUtc(value.ExpectedMetadataExtractedAt, nameof(value.ExpectedMetadataExtractedAt));
        ValidateUtc(value.CreatedAt, nameof(value.CreatedAt));
        ValidateUtc(value.UpdatedAt, nameof(value.UpdatedAt));
        ValidateUtc(value.ExpiresAt, nameof(value.ExpiresAt));
        if (value.UpdatedAt < value.CreatedAt ||
            value.ExpiresAt != value.CreatedAt.AddSeconds(value.Limits.LeaseDurationSeconds))
        {
            throw new ArgumentException("Processing lease timeline is invalid.", nameof(value));
        }
    }

    /// <summary>Validates accepted metadata and optional processing lease consistency.</summary>
    /// <param name="value">The untrusted persisted state.</param>
    public static void Validate(PrivateMediaProcessingState value)
    {
        ArgumentNullException.ThrowIfNull(value);
        ValidateVersion(value.Version);
        PrivateMediaUploadMetadataContractValidator.Validate(value.Metadata);
        if (value.Lease is null)
        {
            return;
        }

        var metadataFacts = value.Metadata.MetadataFacts;
        var reservation = value.Metadata.Inspection.Completion.Reservation;
        if (metadataFacts is null ||
            !PrivateMediaUploadMetadataTransition.MetadataIsAccepted(reservation.Intent.AssetType, metadataFacts))
        {
            throw new ArgumentException("Processing lease requires accepted metadata.", nameof(value));
        }

        var lease = value.Lease;
        Validate(lease);
        var completion = value.Metadata.Inspection.Completion.QuarantineCompletion!;
        if (lease.ReservationId != reservation.ReservationId ||
            lease.UserAccountId != reservation.Intent.UserAccountId ||
            lease.ExpectedReservationRevision != reservation.Revision ||
            lease.QuarantineObjectId != completion.QuarantineObjectId ||
            lease.ExpectedMetadataExtractedAt != metadataFacts.ExtractedAt ||
            lease.Profile != PrivateMediaProcessingTransition.RequiredProfile(reservation.Intent.AssetType) ||
            lease.CreatedAt < metadataFacts.ExtractedAt)
        {
            throw new ArgumentException("Processing lease does not match accepted metadata.", nameof(value));
        }

        var terminalRevision = lease.Revision == 2;
        var validLifecycle = lease.Status switch
        {
            PrivateMediaProcessingLeaseStatus.Active =>
                lease.Revision == 1 && lease.UpdatedAt == lease.CreatedAt,
            PrivateMediaProcessingLeaseStatus.Completed or PrivateMediaProcessingLeaseStatus.Failed =>
                terminalRevision && lease.UpdatedAt < lease.ExpiresAt,
            PrivateMediaProcessingLeaseStatus.Expired =>
                terminalRevision && lease.UpdatedAt >= lease.ExpiresAt,
            _ => false,
        };
        if (!validLifecycle)
        {
            throw new ArgumentException("Processing lease lifecycle is inconsistent.", nameof(value));
        }
    }

    /// <summary>Validates a server processing completion observation.</summary>
    /// <param name="value">The untrusted observation.</param>
    public static void Validate(PrivateMediaProcessingCompletionObservation value)
    {
        ArgumentNullException.ThrowIfNull(value);
        ValidateVersion(value.Version);
        ValidateId(value.JobId, nameof(value.JobId));
        ValidateId(value.ReservationId, nameof(value.ReservationId));
        if (value.ExpectedRevision < 1 || value.Attempt < 1 || !Enum.IsDefined(value.Outcome))
        {
            throw new ArgumentException("Processing completion values are invalid.", nameof(value));
        }

        ValidateUtc(value.CompletedAt, nameof(value.CompletedAt));
    }

    /// <summary>Validates a server processing expiry observation.</summary>
    /// <param name="value">The untrusted observation.</param>
    public static void Validate(PrivateMediaProcessingExpiryObservation value)
    {
        ArgumentNullException.ThrowIfNull(value);
        ValidateVersion(value.Version);
        ValidateId(value.JobId, nameof(value.JobId));
        ValidateId(value.ReservationId, nameof(value.ReservationId));
        if (value.ExpectedRevision < 1)
        {
            throw new ArgumentException("Processing expiry revision is invalid.", nameof(value));
        }

        ValidateUtc(value.ObservedAt, nameof(value.ObservedAt));
    }

    private static void ValidateVersion(int version)
    {
        if (version != IdentityContractValidator.CurrentVersion)
        {
            throw new ArgumentOutOfRangeException(nameof(version), version, "Unsupported processing-lease version.");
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
