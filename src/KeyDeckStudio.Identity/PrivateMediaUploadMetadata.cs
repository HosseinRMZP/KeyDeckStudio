using KeyDeckStudio.Core.Future;

namespace KeyDeckStudio.Identity;

/// <summary>Initial bounded metadata limits for future private media processing.</summary>
public static class PrivateMediaUploadMetadataLimits
{
    /// <summary>Maximum duration of a short sound clip.</summary>
    public const long MaximumSoundClipDurationMilliseconds = 5 * 60 * 1000;

    /// <summary>Maximum duration of a video meme.</summary>
    public const long MaximumVideoMemeDurationMilliseconds = 2 * 60 * 1000;

    /// <summary>Maximum width or height accepted for a video meme.</summary>
    public const int MaximumVideoDimensionPixels = 4096;

    /// <summary>Maximum total pixel count accepted for a video meme.</summary>
    public const long MaximumVideoPixelCount = 3840L * 2160;
}

/// <summary>Immutable server-extracted bounded media metadata facts.</summary>
/// <param name="Version">The contract version.</param>
/// <param name="ReservationId">The bound quarantined reservation ID.</param>
/// <param name="UserAccountId">The reservation owner ID.</param>
/// <param name="ExpectedReservationRevision">The exact quarantined reservation revision.</param>
/// <param name="QuarantineObjectId">The opaque completed quarantine object ID.</param>
/// <param name="ExpectedInspectedAt">The exact accepted inspection timestamp.</param>
/// <param name="DurationMilliseconds">The positive server-extracted duration.</param>
/// <param name="AudioStreamCount">The server-extracted audio stream count.</param>
/// <param name="VideoStreamCount">The server-extracted video stream count.</param>
/// <param name="WidthPixels">The optional positive video width.</param>
/// <param name="HeightPixels">The optional positive video height.</param>
/// <param name="ExtractedAt">The UTC server extraction time.</param>
public sealed record PrivateMediaUploadMetadataFacts(
    int Version,
    Guid ReservationId,
    Guid UserAccountId,
    long ExpectedReservationRevision,
    Guid QuarantineObjectId,
    DateTimeOffset ExpectedInspectedAt,
    long DurationMilliseconds,
    int AudioStreamCount,
    int VideoStreamCount,
    int? WidthPixels,
    int? HeightPixels,
    DateTimeOffset ExtractedAt)
{
    /// <inheritdoc />
    public override string ToString() =>
        $"{nameof(PrivateMediaUploadMetadataFacts)} {{ Target = [REDACTED], Duration = [REDACTED], Streams = [REDACTED], Dimensions = [REDACTED] }}";
}

/// <summary>An inspected quarantine state and its optional immutable extracted metadata.</summary>
/// <param name="Version">The contract version.</param>
/// <param name="Inspection">The validated quarantine inspection state.</param>
/// <param name="MetadataFacts">The server-extracted facts, or null before extraction.</param>
public sealed record PrivateMediaUploadMetadataState(
    int Version,
    PrivateMediaUploadQuarantineInspectionState Inspection,
    PrivateMediaUploadMetadataFacts? MetadataFacts)
{
    /// <inheritdoc />
    public override string ToString() =>
        $"{nameof(PrivateMediaUploadMetadataState)} {{ Inspection = [REDACTED], Metadata = [REDACTED] }}";
}

internal enum PrivateMediaUploadMetadataStatus
{
    Applied = 0,
    Replayed = 1,
    ReplayConflict = 2,
    InspectionNotAccepted = 3,
    TargetMismatch = 4,
    RevisionConflict = 5,
    InspectionMismatch = 6,
    InvalidTimeline = 7,
}

internal enum PrivateMediaUploadMetadataDisposition
{
    Rejected = 0,
    AcceptedForProcessing = 1,
}

internal sealed record PrivateMediaUploadMetadataResult(
    PrivateMediaUploadMetadataStatus Status,
    PrivateMediaUploadMetadataDisposition? Disposition,
    PrivateMediaUploadMetadataState? State);

internal static class PrivateMediaUploadMetadataTransition
{
    public static PrivateMediaUploadMetadataResult Record(
        PrivateMediaUploadMetadataState state,
        PrivateMediaUploadMetadataFacts facts)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(facts);
        PrivateMediaUploadMetadataContractValidator.Validate(state);
        PrivateMediaUploadMetadataContractValidator.Validate(facts);

        var inspectionFacts = state.Inspection.InspectionFacts;
        var reservation = state.Inspection.Completion.Reservation;
        var completion = state.Inspection.Completion.QuarantineCompletion!;
        if (inspectionFacts is null || !InspectionIsAccepted(reservation, inspectionFacts))
        {
            return Result(PrivateMediaUploadMetadataStatus.InspectionNotAccepted);
        }

        if (facts.ReservationId != reservation.ReservationId ||
            facts.UserAccountId != reservation.Intent.UserAccountId ||
            facts.QuarantineObjectId != completion.QuarantineObjectId)
        {
            return Result(PrivateMediaUploadMetadataStatus.TargetMismatch);
        }

        if (state.MetadataFacts is not null)
        {
            if (state.MetadataFacts != facts)
            {
                return Result(PrivateMediaUploadMetadataStatus.ReplayConflict);
            }

            return new(PrivateMediaUploadMetadataStatus.Replayed, Evaluate(reservation.Intent.AssetType, facts), state);
        }

        if (facts.ExpectedReservationRevision != reservation.Revision)
        {
            return Result(PrivateMediaUploadMetadataStatus.RevisionConflict);
        }

        if (facts.ExpectedInspectedAt != inspectionFacts.InspectedAt)
        {
            return Result(PrivateMediaUploadMetadataStatus.InspectionMismatch);
        }

        if (facts.ExtractedAt < inspectionFacts.InspectedAt)
        {
            return Result(PrivateMediaUploadMetadataStatus.InvalidTimeline);
        }

        var recorded = state with { MetadataFacts = facts };
        PrivateMediaUploadMetadataContractValidator.Validate(recorded);
        return new(PrivateMediaUploadMetadataStatus.Applied, Evaluate(reservation.Intent.AssetType, facts), recorded);
    }

    internal static bool InspectionIsAccepted(
        PrivateMediaUploadReservation reservation,
        PrivateMediaUploadQuarantineInspectionFacts facts) =>
        string.Equals(facts.DetectedMimeType, reservation.Intent.DeclaredMimeType, StringComparison.Ordinal) &&
        facts.SignatureMatchesDetectedMime &&
        facts.MalwareOutcome == PrivateMediaMalwareInspectionOutcome.Clean &&
        facts.DecodeOutcome == PrivateMediaDecodeInspectionOutcome.Valid;

    internal static bool MetadataIsAccepted(
        MediaAssetType assetType,
        PrivateMediaUploadMetadataFacts facts)
    {
        return assetType switch
        {
            MediaAssetType.SoundClip =>
                facts.DurationMilliseconds <= PrivateMediaUploadMetadataLimits.MaximumSoundClipDurationMilliseconds &&
                facts.AudioStreamCount == 1 &&
                facts.VideoStreamCount == 0 &&
                facts.WidthPixels is null &&
                facts.HeightPixels is null,
            MediaAssetType.VideoMeme =>
                facts.DurationMilliseconds <= PrivateMediaUploadMetadataLimits.MaximumVideoMemeDurationMilliseconds &&
                facts.AudioStreamCount is 0 or 1 &&
                facts.VideoStreamCount == 1 &&
                facts.WidthPixels is > 0 and <= PrivateMediaUploadMetadataLimits.MaximumVideoDimensionPixels &&
                facts.HeightPixels is > 0 and <= PrivateMediaUploadMetadataLimits.MaximumVideoDimensionPixels &&
                (long)facts.WidthPixels.Value * facts.HeightPixels.Value <=
                    PrivateMediaUploadMetadataLimits.MaximumVideoPixelCount,
            _ => false,
        };
    }

    private static PrivateMediaUploadMetadataDisposition Evaluate(
        MediaAssetType assetType,
        PrivateMediaUploadMetadataFacts facts) =>
        MetadataIsAccepted(assetType, facts)
            ? PrivateMediaUploadMetadataDisposition.AcceptedForProcessing
            : PrivateMediaUploadMetadataDisposition.Rejected;

    private static PrivateMediaUploadMetadataResult Result(PrivateMediaUploadMetadataStatus status) =>
        new(status, Disposition: null, State: null);
}

/// <summary>Pure validation for server-owned extracted media metadata contracts.</summary>
public static class PrivateMediaUploadMetadataContractValidator
{
    private const long AbsoluteMaximumDurationMilliseconds = 24L * 60 * 60 * 1000;
    private const int AbsoluteMaximumStreamCount = 32;
    private const int AbsoluteMaximumDimensionPixels = 16384;

    /// <summary>Validates immutable server-extracted metadata facts.</summary>
    /// <param name="value">The untrusted persisted or wire value.</param>
    public static void Validate(PrivateMediaUploadMetadataFacts value)
    {
        ArgumentNullException.ThrowIfNull(value);
        ValidateVersion(value.Version);
        ValidateId(value.ReservationId, nameof(value.ReservationId));
        ValidateId(value.UserAccountId, nameof(value.UserAccountId));
        ValidateId(value.QuarantineObjectId, nameof(value.QuarantineObjectId));
        if (value.ExpectedReservationRevision < 1 ||
            value.DurationMilliseconds is < 1 or > AbsoluteMaximumDurationMilliseconds ||
            value.AudioStreamCount is < 0 or > AbsoluteMaximumStreamCount ||
            value.VideoStreamCount is < 0 or > AbsoluteMaximumStreamCount)
        {
            throw new ArgumentException("Extracted metadata values are outside absolute bounds.", nameof(value));
        }

        var hasWidth = value.WidthPixels.HasValue;
        var hasHeight = value.HeightPixels.HasValue;
        if (hasWidth != hasHeight ||
            value.WidthPixels is < 1 or > AbsoluteMaximumDimensionPixels ||
            value.HeightPixels is < 1 or > AbsoluteMaximumDimensionPixels)
        {
            throw new ArgumentException("Extracted dimensions are incomplete or outside absolute bounds.", nameof(value));
        }

        ValidateUtc(value.ExpectedInspectedAt, nameof(value.ExpectedInspectedAt));
        ValidateUtc(value.ExtractedAt, nameof(value.ExtractedAt));
    }

    /// <summary>Validates inspection and optional extracted-metadata consistency.</summary>
    /// <param name="value">The untrusted persisted state.</param>
    public static void Validate(PrivateMediaUploadMetadataState value)
    {
        ArgumentNullException.ThrowIfNull(value);
        ValidateVersion(value.Version);
        PrivateMediaUploadQuarantineInspectionContractValidator.Validate(value.Inspection);
        if (value.MetadataFacts is null)
        {
            return;
        }

        var inspectionFacts = value.Inspection.InspectionFacts;
        if (inspectionFacts is null)
        {
            throw new ArgumentException("Extracted metadata requires completed inspection facts.", nameof(value));
        }

        var reservation = value.Inspection.Completion.Reservation;
        if (!PrivateMediaUploadMetadataTransition.InspectionIsAccepted(reservation, inspectionFacts))
        {
            throw new ArgumentException("Extracted metadata requires an accepted inspection.", nameof(value));
        }

        var facts = value.MetadataFacts;
        Validate(facts);
        var completion = value.Inspection.Completion.QuarantineCompletion!;
        if (facts.ReservationId != reservation.ReservationId ||
            facts.UserAccountId != reservation.Intent.UserAccountId ||
            facts.ExpectedReservationRevision != reservation.Revision ||
            facts.QuarantineObjectId != completion.QuarantineObjectId ||
            facts.ExpectedInspectedAt != inspectionFacts.InspectedAt ||
            facts.ExtractedAt < inspectionFacts.InspectedAt)
        {
            throw new ArgumentException("Extracted metadata does not match its accepted inspection.", nameof(value));
        }
    }

    private static void ValidateVersion(int version)
    {
        if (version != IdentityContractValidator.CurrentVersion)
        {
            throw new ArgumentOutOfRangeException(nameof(version), version, "Unsupported extracted-metadata version.");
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
