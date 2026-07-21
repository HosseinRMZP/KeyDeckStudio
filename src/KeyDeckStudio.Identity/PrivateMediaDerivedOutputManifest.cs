using System.Collections.ObjectModel;

namespace KeyDeckStudio.Identity;

/// <summary>Allowlisted roles for server-produced derived media outputs.</summary>
public enum PrivateMediaDerivedOutputRole
{
    /// <summary>No output role is selected.</summary>
    None = 0,
    /// <summary>The bounded processed sound clip.</summary>
    ProcessedAudio = 1,
    /// <summary>The bounded audio preview.</summary>
    AudioPreview = 2,
    /// <summary>The bounded waveform representation.</summary>
    Waveform = 3,
    /// <summary>The bounded processed video meme.</summary>
    ProcessedVideo = 4,
    /// <summary>The bounded video preview.</summary>
    VideoPreview = 5,
    /// <summary>The inert bounded video thumbnail.</summary>
    Thumbnail = 6,
}

/// <summary>One immutable server-observed derived output descriptor.</summary>
/// <param name="Version">The contract version.</param>
/// <param name="Role">The allowlisted profile output role.</param>
/// <param name="ObjectId">The opaque server-generated derived object ID.</param>
/// <param name="ObservedSizeBytes">The positive server-observed byte count.</param>
/// <param name="ServerContentSha256">The lowercase SHA-256 calculated by the server.</param>
public sealed record PrivateMediaDerivedOutput(
    int Version,
    PrivateMediaDerivedOutputRole Role,
    Guid ObjectId,
    long ObservedSizeBytes,
    string ServerContentSha256)
{
    /// <inheritdoc />
    public override string ToString() =>
        $"{nameof(PrivateMediaDerivedOutput)} {{ Role = {Role}, Object = [REDACTED], Size = [REDACTED], Hash = [REDACTED] }}";
}

/// <summary>An immutable server-owned manifest for one successfully completed processing job.</summary>
/// <param name="Version">The contract version.</param>
/// <param name="ManifestId">The opaque server-generated manifest ID.</param>
/// <param name="JobId">The completed processing job ID.</param>
/// <param name="ReservationId">The bound reservation ID.</param>
/// <param name="ExpectedJobRevision">The exact completed job revision.</param>
/// <param name="Profile">The exact allowlisted processing profile.</param>
/// <param name="Outputs">The distinct complete output-role set.</param>
/// <param name="CreatedAt">The UTC server manifest creation time.</param>
public sealed record PrivateMediaDerivedOutputManifest(
    int Version,
    Guid ManifestId,
    Guid JobId,
    Guid ReservationId,
    long ExpectedJobRevision,
    PrivateMediaProcessingProfile Profile,
    IReadOnlyList<PrivateMediaDerivedOutput> Outputs,
    DateTimeOffset CreatedAt)
{
    /// <inheritdoc />
    public override string ToString() =>
        $"{nameof(PrivateMediaDerivedOutputManifest)} {{ Target = [REDACTED], Profile = {Profile}, Outputs = [REDACTED] }}";
}

/// <summary>A completed processing state and its optional immutable derived-output manifest.</summary>
/// <param name="Version">The contract version.</param>
/// <param name="Processing">The validated processing state.</param>
/// <param name="Manifest">The snapshotted server manifest, or null before recording.</param>
public sealed record PrivateMediaDerivedOutputState(
    int Version,
    PrivateMediaProcessingState Processing,
    PrivateMediaDerivedOutputManifest? Manifest)
{
    /// <inheritdoc />
    public override string ToString() =>
        $"{nameof(PrivateMediaDerivedOutputState)} {{ Processing = [REDACTED], Manifest = [REDACTED] }}";
}

internal enum PrivateMediaDerivedOutputTransitionStatus
{
    Applied = 0,
    Replayed = 1,
    ReplayConflict = 2,
    ProcessingNotCompleted = 3,
    TargetMismatch = 4,
    RevisionConflict = 5,
    ProfileMismatch = 6,
    OutputLimitExceeded = 7,
    InvalidTimeline = 8,
}

internal sealed record PrivateMediaDerivedOutputTransitionResult(
    PrivateMediaDerivedOutputTransitionStatus Status,
    PrivateMediaDerivedOutputState? State);

internal static class PrivateMediaDerivedOutputTransition
{
    public static PrivateMediaDerivedOutputTransitionResult Record(
        PrivateMediaDerivedOutputState state,
        PrivateMediaDerivedOutputManifest manifest)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(manifest);
        PrivateMediaDerivedOutputContractValidator.Validate(state);
        PrivateMediaDerivedOutputContractValidator.Validate(manifest);

        var lease = state.Processing.Lease;
        if (lease is null || lease.Status != PrivateMediaProcessingLeaseStatus.Completed)
        {
            return Result(PrivateMediaDerivedOutputTransitionStatus.ProcessingNotCompleted);
        }

        if (state.Manifest is not null)
        {
            return ManifestsEqual(state.Manifest, manifest)
                ? Result(PrivateMediaDerivedOutputTransitionStatus.Replayed, state)
                : Result(PrivateMediaDerivedOutputTransitionStatus.ReplayConflict);
        }

        if (manifest.JobId != lease.JobId || manifest.ReservationId != lease.ReservationId)
        {
            return Result(PrivateMediaDerivedOutputTransitionStatus.TargetMismatch);
        }

        if (manifest.ExpectedJobRevision != lease.Revision)
        {
            return Result(PrivateMediaDerivedOutputTransitionStatus.RevisionConflict);
        }

        if (manifest.Profile != lease.Profile)
        {
            return Result(PrivateMediaDerivedOutputTransitionStatus.ProfileMismatch);
        }

        if (manifest.Outputs.Sum(output => output.ObservedSizeBytes) > lease.Limits.MaximumOutputBytes)
        {
            return Result(PrivateMediaDerivedOutputTransitionStatus.OutputLimitExceeded);
        }

        if (manifest.CreatedAt < lease.UpdatedAt)
        {
            return Result(PrivateMediaDerivedOutputTransitionStatus.InvalidTimeline);
        }

        var snapshot = PrivateMediaDerivedOutputContractValidator.Snapshot(manifest);
        var recorded = state with { Manifest = snapshot };
        PrivateMediaDerivedOutputContractValidator.Validate(recorded);
        return Result(PrivateMediaDerivedOutputTransitionStatus.Applied, recorded);
    }

    private static bool ManifestsEqual(
        PrivateMediaDerivedOutputManifest existing,
        PrivateMediaDerivedOutputManifest candidate) =>
        existing.Version == candidate.Version &&
        existing.ManifestId == candidate.ManifestId &&
        existing.JobId == candidate.JobId &&
        existing.ReservationId == candidate.ReservationId &&
        existing.ExpectedJobRevision == candidate.ExpectedJobRevision &&
        existing.Profile == candidate.Profile &&
        existing.CreatedAt == candidate.CreatedAt &&
        existing.Outputs.SequenceEqual(candidate.Outputs);

    private static PrivateMediaDerivedOutputTransitionResult Result(
        PrivateMediaDerivedOutputTransitionStatus status,
        PrivateMediaDerivedOutputState? state = null) =>
        new(status, state);
}

/// <summary>Pure validation and snapshotting for server-owned derived-output manifests.</summary>
public static class PrivateMediaDerivedOutputContractValidator
{
    private const int RequiredOutputCount = 3;
    private const long AbsoluteMaximumOutputBytes = 500L * 1024 * 1024;

    /// <summary>Validates one server-observed derived output.</summary>
    /// <param name="value">The untrusted persisted descriptor.</param>
    public static void Validate(PrivateMediaDerivedOutput value)
    {
        ArgumentNullException.ThrowIfNull(value);
        ValidateVersion(value.Version);
        if (!Enum.IsDefined(value.Role) || value.Role == PrivateMediaDerivedOutputRole.None ||
            value.ObjectId == Guid.Empty ||
            value.ObservedSizeBytes is < 1 or > AbsoluteMaximumOutputBytes ||
            value.ServerContentSha256 is null ||
            value.ServerContentSha256.Length != 64 ||
            value.ServerContentSha256.Any(character =>
                character is not (>= '0' and <= '9') and not (>= 'a' and <= 'f')))
        {
            throw new ArgumentException("Derived output descriptor is invalid.", nameof(value));
        }
    }

    /// <summary>Validates a complete allowlisted server output manifest.</summary>
    /// <param name="value">The untrusted persisted manifest.</param>
    public static void Validate(PrivateMediaDerivedOutputManifest value)
    {
        ArgumentNullException.ThrowIfNull(value);
        ValidateVersion(value.Version);
        ValidateId(value.ManifestId, nameof(value.ManifestId));
        ValidateId(value.JobId, nameof(value.JobId));
        ValidateId(value.ReservationId, nameof(value.ReservationId));
        if (value.ExpectedJobRevision < 1 ||
            !Enum.IsDefined(value.Profile) || value.Profile == PrivateMediaProcessingProfile.None)
        {
            throw new ArgumentException("Derived manifest binding is invalid.", nameof(value));
        }

        ArgumentNullException.ThrowIfNull(value.Outputs);
        foreach (var output in value.Outputs)
        {
            Validate(output);
        }

        var requiredRoles = RequiredRoles(value.Profile);
        if (value.Outputs.Count != RequiredOutputCount ||
            value.Outputs.Select(output => output.Role).Distinct().Count() != RequiredOutputCount ||
            value.Outputs.Select(output => output.ObjectId).Distinct().Count() != RequiredOutputCount ||
            !requiredRoles.SetEquals(value.Outputs.Select(output => output.Role)))
        {
            throw new ArgumentException("Derived manifest output roles are incomplete or duplicated.", nameof(value));
        }

        ValidateUtc(value.CreatedAt, nameof(value.CreatedAt));
    }

    /// <summary>Validates completed processing and optional manifest consistency.</summary>
    /// <param name="value">The untrusted persisted state.</param>
    public static void Validate(PrivateMediaDerivedOutputState value)
    {
        ArgumentNullException.ThrowIfNull(value);
        ValidateVersion(value.Version);
        PrivateMediaProcessingContractValidator.Validate(value.Processing);
        if (value.Manifest is null)
        {
            return;
        }

        var lease = value.Processing.Lease;
        if (lease is null || lease.Status != PrivateMediaProcessingLeaseStatus.Completed)
        {
            throw new ArgumentException("Derived manifest requires successful processing.", nameof(value));
        }

        var manifest = value.Manifest;
        Validate(manifest);
        if (manifest.JobId != lease.JobId ||
            manifest.ReservationId != lease.ReservationId ||
            manifest.ExpectedJobRevision != lease.Revision ||
            manifest.Profile != lease.Profile ||
            manifest.CreatedAt < lease.UpdatedAt ||
            manifest.Outputs.Sum(output => output.ObservedSizeBytes) > lease.Limits.MaximumOutputBytes)
        {
            throw new ArgumentException("Derived manifest does not match completed processing.", nameof(value));
        }
    }

    internal static PrivateMediaDerivedOutputManifest Snapshot(PrivateMediaDerivedOutputManifest value)
    {
        Validate(value);
        return value with
        {
            Outputs = new ReadOnlyCollection<PrivateMediaDerivedOutput>([.. value.Outputs]),
        };
    }

    private static HashSet<PrivateMediaDerivedOutputRole> RequiredRoles(PrivateMediaProcessingProfile profile) =>
        profile switch
        {
            PrivateMediaProcessingProfile.SoundClipStandardV1 =>
                [
                    PrivateMediaDerivedOutputRole.ProcessedAudio,
                    PrivateMediaDerivedOutputRole.AudioPreview,
                    PrivateMediaDerivedOutputRole.Waveform,
                ],
            PrivateMediaProcessingProfile.VideoMemeStandardV1 =>
                [
                    PrivateMediaDerivedOutputRole.ProcessedVideo,
                    PrivateMediaDerivedOutputRole.VideoPreview,
                    PrivateMediaDerivedOutputRole.Thumbnail,
                ],
            _ => [],
        };

    private static void ValidateVersion(int version)
    {
        if (version != IdentityContractValidator.CurrentVersion)
        {
            throw new ArgumentOutOfRangeException(nameof(version), version, "Unsupported derived-output version.");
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
