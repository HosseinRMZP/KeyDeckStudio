using System.Collections.ObjectModel;
using KeyDeckStudio.Core.Future;

namespace KeyDeckStudio.Identity;

/// <summary>One opaque derived-output reference retained by a private asset draft.</summary>
/// <param name="Version">The contract version.</param>
/// <param name="Role">The allowlisted derived-output role.</param>
/// <param name="ObjectId">The opaque derived object ID.</param>
public sealed record PrivateProcessedMediaOutputReference(
    int Version,
    PrivateMediaDerivedOutputRole Role,
    Guid ObjectId);

/// <summary>A server-owned private processed-media asset draft.</summary>
/// <param name="Version">The contract version.</param>
/// <param name="AssetId">The opaque server-generated asset ID.</param>
/// <param name="UserAccountId">The exact owner account ID.</param>
/// <param name="AssetType">The existing media taxonomy value.</param>
/// <param name="ExpectedManifestId">The exact derived-output manifest ID.</param>
/// <param name="ExpectedManifestCreatedAt">The exact manifest creation timestamp.</param>
/// <param name="ExpectedJobRevision">The exact successfully completed processing revision.</param>
/// <param name="OutputReferences">The complete snapshotted opaque output references.</param>
/// <param name="Visibility">The initial visibility, which must remain Private.</param>
/// <param name="ModerationStatus">The initial moderation status, which must remain Pending.</param>
/// <param name="Revision">The optimistic draft revision.</param>
/// <param name="CreatedAt">The UTC server creation time.</param>
/// <param name="UpdatedAt">The UTC server last-update time.</param>
public sealed record PrivateProcessedMediaAssetDraft(
    int Version,
    Guid AssetId,
    Guid UserAccountId,
    MediaAssetType AssetType,
    Guid ExpectedManifestId,
    DateTimeOffset ExpectedManifestCreatedAt,
    long ExpectedJobRevision,
    IReadOnlyList<PrivateProcessedMediaOutputReference> OutputReferences,
    ContentVisibility Visibility,
    MediaModerationStatus ModerationStatus,
    long Revision,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt)
{
    /// <inheritdoc />
    public override string ToString() =>
        $"{nameof(PrivateProcessedMediaAssetDraft)} {{ Asset = [REDACTED], Owner = [REDACTED], Type = {AssetType}, Outputs = [REDACTED], Visibility = {Visibility}, Moderation = {ModerationStatus}, Revision = {Revision} }}";
}

/// <summary>A derived-output state and its optional private-only asset draft.</summary>
/// <param name="Version">The contract version.</param>
/// <param name="DerivedOutputs">The validated derived-output manifest state.</param>
/// <param name="Draft">The snapshotted draft, or null before creation.</param>
public sealed record PrivateProcessedMediaAssetDraftState(
    int Version,
    PrivateMediaDerivedOutputState DerivedOutputs,
    PrivateProcessedMediaAssetDraft? Draft)
{
    /// <inheritdoc />
    public override string ToString() =>
        $"{nameof(PrivateProcessedMediaAssetDraftState)} {{ Outputs = [REDACTED], Draft = [REDACTED] }}";
}

internal enum PrivateProcessedMediaAssetDraftTransitionStatus
{
    Applied = 0,
    Replayed = 1,
    ReplayConflict = 2,
    ManifestMissing = 3,
    TargetMismatch = 4,
    RevisionConflict = 5,
    OutputMismatch = 6,
    InvalidState = 7,
}

internal sealed record PrivateProcessedMediaAssetDraftTransitionResult(
    PrivateProcessedMediaAssetDraftTransitionStatus Status,
    PrivateProcessedMediaAssetDraftState? State);

internal static class PrivateProcessedMediaAssetDraftTransition
{
    public static PrivateProcessedMediaAssetDraftTransitionResult Create(
        PrivateProcessedMediaAssetDraftState state,
        PrivateProcessedMediaAssetDraft proposedDraft)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(proposedDraft);
        PrivateProcessedMediaAssetDraftContractValidator.Validate(state);
        PrivateProcessedMediaAssetDraftContractValidator.Validate(proposedDraft);
        var manifest = state.DerivedOutputs.Manifest;
        if (manifest is null)
        {
            return Result(PrivateProcessedMediaAssetDraftTransitionStatus.ManifestMissing);
        }

        if (proposedDraft.Revision != 1 ||
            proposedDraft.CreatedAt != proposedDraft.UpdatedAt ||
            proposedDraft.CreatedAt < manifest.CreatedAt)
        {
            return Result(PrivateProcessedMediaAssetDraftTransitionStatus.InvalidState);
        }

        var snapshot = PrivateProcessedMediaAssetDraftContractValidator.Snapshot(proposedDraft);
        if (state.Draft is not null)
        {
            return DraftsEqual(state.Draft, snapshot)
                ? Result(PrivateProcessedMediaAssetDraftTransitionStatus.Replayed, state)
                : Result(PrivateProcessedMediaAssetDraftTransitionStatus.ReplayConflict);
        }

        var reservation = state.DerivedOutputs.Processing.Metadata.Inspection.Completion.Reservation;
        if (snapshot.UserAccountId != reservation.Intent.UserAccountId ||
            snapshot.AssetType != reservation.Intent.AssetType ||
            snapshot.ExpectedManifestId != manifest.ManifestId ||
            snapshot.ExpectedManifestCreatedAt != manifest.CreatedAt)
        {
            return Result(PrivateProcessedMediaAssetDraftTransitionStatus.TargetMismatch);
        }

        if (snapshot.ExpectedJobRevision != manifest.ExpectedJobRevision)
        {
            return Result(PrivateProcessedMediaAssetDraftTransitionStatus.RevisionConflict);
        }

        if (!ReferencesMatchManifest(snapshot.OutputReferences, manifest.Outputs))
        {
            return Result(PrivateProcessedMediaAssetDraftTransitionStatus.OutputMismatch);
        }

        var created = state with { Draft = snapshot };
        PrivateProcessedMediaAssetDraftContractValidator.Validate(created);
        return Result(PrivateProcessedMediaAssetDraftTransitionStatus.Applied, created);
    }

    internal static bool ReferencesMatchManifest(
        IReadOnlyList<PrivateProcessedMediaOutputReference> references,
        IReadOnlyList<PrivateMediaDerivedOutput> outputs)
    {
        var expected = outputs.Select(output => (output.Role, output.ObjectId)).ToHashSet();
        return expected.SetEquals(references.Select(reference => (reference.Role, reference.ObjectId)));
    }

    private static bool DraftsEqual(
        PrivateProcessedMediaAssetDraft existing,
        PrivateProcessedMediaAssetDraft candidate) =>
        existing.Version == candidate.Version &&
        existing.AssetId == candidate.AssetId &&
        existing.UserAccountId == candidate.UserAccountId &&
        existing.AssetType == candidate.AssetType &&
        existing.ExpectedManifestId == candidate.ExpectedManifestId &&
        existing.ExpectedManifestCreatedAt == candidate.ExpectedManifestCreatedAt &&
        existing.ExpectedJobRevision == candidate.ExpectedJobRevision &&
        existing.OutputReferences.SequenceEqual(candidate.OutputReferences) &&
        existing.Visibility == candidate.Visibility &&
        existing.ModerationStatus == candidate.ModerationStatus &&
        existing.Revision == candidate.Revision &&
        existing.CreatedAt == candidate.CreatedAt &&
        existing.UpdatedAt == candidate.UpdatedAt;

    private static PrivateProcessedMediaAssetDraftTransitionResult Result(
        PrivateProcessedMediaAssetDraftTransitionStatus status,
        PrivateProcessedMediaAssetDraftState? state = null) =>
        new(status, state);
}

/// <summary>Pure validation and snapshotting for private processed-media asset drafts.</summary>
public static class PrivateProcessedMediaAssetDraftContractValidator
{
    private const int RequiredReferenceCount = 3;

    /// <summary>Validates one opaque derived-output reference.</summary>
    /// <param name="value">The untrusted persisted reference.</param>
    public static void Validate(PrivateProcessedMediaOutputReference value)
    {
        ArgumentNullException.ThrowIfNull(value);
        ValidateVersion(value.Version);
        if (!Enum.IsDefined(value.Role) || value.Role == PrivateMediaDerivedOutputRole.None ||
            value.ObjectId == Guid.Empty)
        {
            throw new ArgumentException("Private asset output reference is invalid.", nameof(value));
        }
    }

    /// <summary>Validates a private-only pending asset draft.</summary>
    /// <param name="value">The untrusted persisted draft.</param>
    public static void Validate(PrivateProcessedMediaAssetDraft value)
    {
        ArgumentNullException.ThrowIfNull(value);
        ValidateVersion(value.Version);
        ValidateId(value.AssetId, nameof(value.AssetId));
        ValidateId(value.UserAccountId, nameof(value.UserAccountId));
        ValidateId(value.ExpectedManifestId, nameof(value.ExpectedManifestId));
        if (value.AssetType is not (MediaAssetType.SoundClip or MediaAssetType.VideoMeme) ||
            value.Visibility != ContentVisibility.Private ||
            value.ModerationStatus != MediaModerationStatus.Pending ||
            value.ExpectedJobRevision < 1 || value.Revision < 1)
        {
            throw new ArgumentException("Private asset draft state is not an allowed initial state.", nameof(value));
        }

        ArgumentNullException.ThrowIfNull(value.OutputReferences);
        foreach (var reference in value.OutputReferences)
        {
            Validate(reference);
        }

        var requiredRoles = RequiredRoles(value.AssetType);
        if (value.OutputReferences.Count != RequiredReferenceCount ||
            value.OutputReferences.Select(reference => reference.Role).Distinct().Count() != RequiredReferenceCount ||
            value.OutputReferences.Select(reference => reference.ObjectId).Distinct().Count() != RequiredReferenceCount ||
            !requiredRoles.SetEquals(value.OutputReferences.Select(reference => reference.Role)))
        {
            throw new ArgumentException("Private asset output references are incomplete or duplicated.", nameof(value));
        }

        ValidateUtc(value.ExpectedManifestCreatedAt, nameof(value.ExpectedManifestCreatedAt));
        ValidateUtc(value.CreatedAt, nameof(value.CreatedAt));
        ValidateUtc(value.UpdatedAt, nameof(value.UpdatedAt));
        if (value.UpdatedAt < value.CreatedAt)
        {
            throw new ArgumentException("Private asset draft timeline is invalid.", nameof(value));
        }
    }

    /// <summary>Validates derived outputs and optional private draft consistency.</summary>
    /// <param name="value">The untrusted persisted state.</param>
    public static void Validate(PrivateProcessedMediaAssetDraftState value)
    {
        ArgumentNullException.ThrowIfNull(value);
        ValidateVersion(value.Version);
        PrivateMediaDerivedOutputContractValidator.Validate(value.DerivedOutputs);
        if (value.Draft is null)
        {
            return;
        }

        var manifest = value.DerivedOutputs.Manifest;
        if (manifest is null)
        {
            throw new ArgumentException("Private asset draft requires a derived-output manifest.", nameof(value));
        }

        var draft = value.Draft;
        Validate(draft);
        var reservation = value.DerivedOutputs.Processing.Metadata.Inspection.Completion.Reservation;
        if (draft.UserAccountId != reservation.Intent.UserAccountId ||
            draft.AssetType != reservation.Intent.AssetType ||
            draft.ExpectedManifestId != manifest.ManifestId ||
            draft.ExpectedManifestCreatedAt != manifest.CreatedAt ||
            draft.ExpectedJobRevision != manifest.ExpectedJobRevision ||
            draft.CreatedAt < manifest.CreatedAt ||
            !PrivateProcessedMediaAssetDraftTransition.ReferencesMatchManifest(
                draft.OutputReferences,
                manifest.Outputs))
        {
            throw new ArgumentException("Private asset draft does not match its derived outputs.", nameof(value));
        }
    }

    internal static PrivateProcessedMediaAssetDraft Snapshot(PrivateProcessedMediaAssetDraft value)
    {
        Validate(value);
        return value with
        {
            OutputReferences = new ReadOnlyCollection<PrivateProcessedMediaOutputReference>(
                [.. value.OutputReferences.OrderBy(reference => reference.Role)]),
        };
    }

    private static HashSet<PrivateMediaDerivedOutputRole> RequiredRoles(MediaAssetType assetType) =>
        assetType switch
        {
            MediaAssetType.SoundClip =>
                [
                    PrivateMediaDerivedOutputRole.ProcessedAudio,
                    PrivateMediaDerivedOutputRole.AudioPreview,
                    PrivateMediaDerivedOutputRole.Waveform,
                ],
            MediaAssetType.VideoMeme =>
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
            throw new ArgumentOutOfRangeException(nameof(version), version, "Unsupported private-asset-draft version.");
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
