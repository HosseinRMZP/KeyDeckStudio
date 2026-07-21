using System.Collections.ObjectModel;
using KeyDeckStudio.Core.Future;

namespace KeyDeckStudio.Identity;

/// <summary>An exact-owner request to create a moderation-intake receipt.</summary>
/// <param name="Version">The contract version.</param>
/// <param name="RequestId">The opaque idempotency request ID.</param>
/// <param name="AssetId">The exact private asset ID.</param>
/// <param name="UserAccountId">The claimed owner account ID.</param>
/// <param name="ExpectedDraftRevision">The exact optimistic draft revision.</param>
/// <param name="RequestedAt">The UTC owner request time.</param>
public sealed record SubmitPrivateProcessedMediaForModerationCommand(
    int Version,
    Guid RequestId,
    Guid AssetId,
    Guid UserAccountId,
    long ExpectedDraftRevision,
    DateTimeOffset RequestedAt)
{
    /// <inheritdoc />
    public override string ToString() =>
        $"{nameof(SubmitPrivateProcessedMediaForModerationCommand)} {{ Request = [REDACTED], Asset = [REDACTED], Owner = [REDACTED], Revision = {ExpectedDraftRevision} }}";
}

/// <summary>An immutable server-owned snapshot received at the moderation boundary.</summary>
/// <param name="Version">The contract version.</param>
/// <param name="IntakeId">The opaque server-generated intake ID.</param>
/// <param name="RequestId">The exact owner request ID.</param>
/// <param name="AssetId">The exact private asset ID.</param>
/// <param name="UserAccountId">The exact owner account ID.</param>
/// <param name="AssetType">The snapshotted existing media type.</param>
/// <param name="DraftRevision">The exact submitted draft revision.</param>
/// <param name="DraftUpdatedAt">The exact submitted draft update time.</param>
/// <param name="ManifestId">The exact derived-output manifest ID.</param>
/// <param name="JobRevision">The exact completed processing job revision.</param>
/// <param name="OutputReferences">The snapshotted opaque processed outputs.</param>
/// <param name="Metadata">The snapshotted owner-editable metadata.</param>
/// <param name="RequestedAt">The exact owner request time.</param>
/// <param name="ReceivedAt">The UTC server receipt time.</param>
public sealed record PrivateProcessedMediaModerationIntakeReceipt(
    int Version,
    Guid IntakeId,
    Guid RequestId,
    Guid AssetId,
    Guid UserAccountId,
    MediaAssetType AssetType,
    long DraftRevision,
    DateTimeOffset DraftUpdatedAt,
    Guid ManifestId,
    long JobRevision,
    IReadOnlyList<PrivateProcessedMediaOutputReference> OutputReferences,
    PrivateProcessedMediaEditableMetadata Metadata,
    DateTimeOffset RequestedAt,
    DateTimeOffset ReceivedAt)
{
    /// <inheritdoc />
    public override string ToString() =>
        $"{nameof(PrivateProcessedMediaModerationIntakeReceipt)} {{ Intake = [REDACTED], Request = [REDACTED], Asset = [REDACTED], Owner = [REDACTED], Type = {AssetType}, Revision = {DraftRevision}, Outputs = [REDACTED], Metadata = [REDACTED] }}";
}

/// <summary>A private metadata state and its optional immutable intake receipt.</summary>
/// <param name="Version">The contract version.</param>
/// <param name="MetadataState">The validated private draft metadata state.</param>
/// <param name="Receipt">The immutable intake receipt, or null.</param>
public sealed record PrivateProcessedMediaModerationIntakeState(
    int Version,
    PrivateProcessedMediaMetadataState MetadataState,
    PrivateProcessedMediaModerationIntakeReceipt? Receipt)
{
    /// <inheritdoc />
    public override string ToString() =>
        $"{nameof(PrivateProcessedMediaModerationIntakeState)} {{ MetadataState = [REDACTED], Receipt = [REDACTED] }}";
}

internal enum PrivateProcessedMediaModerationIntakeTransitionStatus
{
    Applied = 0,
    Replayed = 1,
    ReplayConflict = 2,
    DraftMissing = 3,
    MetadataMissing = 4,
    NotOwner = 5,
    TargetMismatch = 6,
    RevisionConflict = 7,
    SnapshotMismatch = 8,
    InvalidState = 9,
}

internal sealed record PrivateProcessedMediaModerationIntakeTransitionResult(
    PrivateProcessedMediaModerationIntakeTransitionStatus Status,
    PrivateProcessedMediaModerationIntakeState? State);

internal static class PrivateProcessedMediaModerationIntakeTransition
{
    public static PrivateProcessedMediaModerationIntakeTransitionResult Submit(
        PrivateProcessedMediaModerationIntakeState state,
        PrivateProcessedMediaMetadataOwnerContext context,
        SubmitPrivateProcessedMediaForModerationCommand command,
        PrivateProcessedMediaModerationIntakeReceipt proposedReceipt)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(proposedReceipt);
        PrivateProcessedMediaModerationIntakeContractValidator.Validate(state);
        PrivateProcessedMediaEditableMetadataContractValidator.Validate(context);
        PrivateProcessedMediaModerationIntakeContractValidator.Validate(command);
        PrivateProcessedMediaModerationIntakeContractValidator.Validate(proposedReceipt);

        var draft = state.MetadataState.DraftState.Draft;
        if (draft is null)
        {
            return Result(PrivateProcessedMediaModerationIntakeTransitionStatus.DraftMissing);
        }

        var metadata = state.MetadataState.Metadata;
        if (metadata is null)
        {
            return Result(PrivateProcessedMediaModerationIntakeTransitionStatus.MetadataMissing);
        }

        if (context.CallerKind != CreatorProfileViewerKind.Authenticated ||
            context.AuthenticatedAccountId != draft.UserAccountId ||
            command.UserAccountId != draft.UserAccountId)
        {
            return Result(PrivateProcessedMediaModerationIntakeTransitionStatus.NotOwner);
        }

        if (command.AssetId != draft.AssetId)
        {
            return Result(PrivateProcessedMediaModerationIntakeTransitionStatus.TargetMismatch);
        }

        if (command.ExpectedDraftRevision != draft.Revision)
        {
            return Result(PrivateProcessedMediaModerationIntakeTransitionStatus.RevisionConflict);
        }

        var snapshot = PrivateProcessedMediaModerationIntakeContractValidator.Snapshot(proposedReceipt);
        if (!PrivateProcessedMediaModerationIntakeContractValidator.Matches(
                snapshot,
                command,
                draft,
                metadata))
        {
            return Result(PrivateProcessedMediaModerationIntakeTransitionStatus.SnapshotMismatch);
        }

        if (command.RequestedAt <= draft.UpdatedAt || snapshot.ReceivedAt < command.RequestedAt)
        {
            return Result(PrivateProcessedMediaModerationIntakeTransitionStatus.InvalidState);
        }

        if (state.Receipt is not null)
        {
            return PrivateProcessedMediaModerationIntakeContractValidator.ReceiptsEqual(state.Receipt, snapshot)
                ? Result(PrivateProcessedMediaModerationIntakeTransitionStatus.Replayed, state)
                : Result(PrivateProcessedMediaModerationIntakeTransitionStatus.ReplayConflict);
        }

        var updated = state with { Receipt = snapshot };
        PrivateProcessedMediaModerationIntakeContractValidator.Validate(updated);
        return Result(PrivateProcessedMediaModerationIntakeTransitionStatus.Applied, updated);
    }

    private static PrivateProcessedMediaModerationIntakeTransitionResult Result(
        PrivateProcessedMediaModerationIntakeTransitionStatus status,
        PrivateProcessedMediaModerationIntakeState? state = null) =>
        new(status, state);
}

/// <summary>Pure validation and snapshotting for private moderation intake.</summary>
public static class PrivateProcessedMediaModerationIntakeContractValidator
{
    /// <summary>Validates an exact-owner intake command.</summary>
    /// <param name="value">The untrusted command.</param>
    public static void Validate(SubmitPrivateProcessedMediaForModerationCommand value)
    {
        ArgumentNullException.ThrowIfNull(value);
        ValidateVersion(value.Version);
        ValidateId(value.RequestId, nameof(value.RequestId));
        ValidateId(value.AssetId, nameof(value.AssetId));
        ValidateId(value.UserAccountId, nameof(value.UserAccountId));
        if (value.ExpectedDraftRevision < 2)
        {
            throw new ArgumentException("Moderation intake requires an edited draft revision.", nameof(value));
        }

        ValidateUtc(value.RequestedAt, nameof(value.RequestedAt));
    }

    /// <summary>Validates an immutable server-owned intake receipt.</summary>
    /// <param name="value">The untrusted receipt.</param>
    public static void Validate(PrivateProcessedMediaModerationIntakeReceipt value)
    {
        ArgumentNullException.ThrowIfNull(value);
        ValidateVersion(value.Version);
        ValidateId(value.IntakeId, nameof(value.IntakeId));
        ValidateId(value.RequestId, nameof(value.RequestId));
        ValidateId(value.AssetId, nameof(value.AssetId));
        ValidateId(value.UserAccountId, nameof(value.UserAccountId));
        ValidateId(value.ManifestId, nameof(value.ManifestId));
        if (value.AssetType is not (MediaAssetType.SoundClip or MediaAssetType.VideoMeme) ||
            value.DraftRevision < 2 || value.JobRevision < 1)
        {
            throw new ArgumentException("Moderation intake binding is invalid.", nameof(value));
        }

        ArgumentNullException.ThrowIfNull(value.OutputReferences);
        foreach (var reference in value.OutputReferences)
        {
            PrivateProcessedMediaAssetDraftContractValidator.Validate(reference);
        }

        if (value.OutputReferences.Count != 3 ||
            value.OutputReferences.Select(reference => reference.Role).Distinct().Count() != 3 ||
            value.OutputReferences.Select(reference => reference.ObjectId).Distinct().Count() != 3)
        {
            throw new ArgumentException("Moderation intake outputs are incomplete or duplicated.", nameof(value));
        }

        PrivateProcessedMediaEditableMetadataContractValidator.Validate(value.Metadata);
        ValidateUtc(value.DraftUpdatedAt, nameof(value.DraftUpdatedAt));
        ValidateUtc(value.RequestedAt, nameof(value.RequestedAt));
        ValidateUtc(value.ReceivedAt, nameof(value.ReceivedAt));
        if (value.ReceivedAt < value.RequestedAt)
        {
            throw new ArgumentException("Moderation intake timeline is invalid.", nameof(value));
        }
    }

    /// <summary>Validates persisted intake state against its private draft snapshot.</summary>
    /// <param name="value">The untrusted persisted state.</param>
    public static void Validate(PrivateProcessedMediaModerationIntakeState value)
    {
        ArgumentNullException.ThrowIfNull(value);
        ValidateVersion(value.Version);
        PrivateProcessedMediaEditableMetadataContractValidator.Validate(value.MetadataState);
        if (value.Receipt is null)
        {
            return;
        }

        Validate(value.Receipt);
        var draft = value.MetadataState.DraftState.Draft;
        var metadata = value.MetadataState.Metadata;
        if (draft is null || metadata is null || value.Receipt.RequestedAt <= draft.UpdatedAt ||
            !ReceiptMatchesState(value.Receipt, draft, metadata))
        {
            throw new ArgumentException("Moderation intake receipt does not match its private draft.", nameof(value));
        }
    }

    internal static PrivateProcessedMediaModerationIntakeReceipt Snapshot(
        PrivateProcessedMediaModerationIntakeReceipt value)
    {
        Validate(value);
        return value with
        {
            OutputReferences = new ReadOnlyCollection<PrivateProcessedMediaOutputReference>(
                [.. value.OutputReferences.OrderBy(reference => reference.Role)]),
            Metadata = PrivateProcessedMediaEditableMetadataContractValidator.Snapshot(value.Metadata),
        };
    }

    internal static bool Matches(
        PrivateProcessedMediaModerationIntakeReceipt receipt,
        SubmitPrivateProcessedMediaForModerationCommand command,
        PrivateProcessedMediaAssetDraft draft,
        PrivateProcessedMediaEditableMetadata metadata) =>
        receipt.RequestId == command.RequestId &&
        receipt.AssetId == command.AssetId &&
        receipt.UserAccountId == command.UserAccountId &&
        receipt.DraftRevision == command.ExpectedDraftRevision &&
        receipt.RequestedAt == command.RequestedAt &&
        ReceiptMatchesState(receipt, draft, metadata);

    internal static bool ReceiptsEqual(
        PrivateProcessedMediaModerationIntakeReceipt left,
        PrivateProcessedMediaModerationIntakeReceipt right) =>
        left.Version == right.Version &&
        left.IntakeId == right.IntakeId &&
        left.RequestId == right.RequestId &&
        left.AssetId == right.AssetId &&
        left.UserAccountId == right.UserAccountId &&
        left.AssetType == right.AssetType &&
        left.DraftRevision == right.DraftRevision &&
        left.DraftUpdatedAt == right.DraftUpdatedAt &&
        left.ManifestId == right.ManifestId &&
        left.JobRevision == right.JobRevision &&
        left.OutputReferences.SequenceEqual(right.OutputReferences) &&
        MetadataEqual(left.Metadata, right.Metadata) &&
        left.RequestedAt == right.RequestedAt &&
        left.ReceivedAt == right.ReceivedAt;

    private static bool ReceiptMatchesState(
        PrivateProcessedMediaModerationIntakeReceipt receipt,
        PrivateProcessedMediaAssetDraft draft,
        PrivateProcessedMediaEditableMetadata metadata) =>
        receipt.AssetId == draft.AssetId &&
        receipt.UserAccountId == draft.UserAccountId &&
        receipt.AssetType == draft.AssetType &&
        receipt.DraftRevision == draft.Revision &&
        receipt.DraftUpdatedAt == draft.UpdatedAt &&
        receipt.ManifestId == draft.ExpectedManifestId &&
        receipt.JobRevision == draft.ExpectedJobRevision &&
        receipt.OutputReferences.SequenceEqual(draft.OutputReferences) &&
        MetadataEqual(receipt.Metadata, metadata);

    private static bool MetadataEqual(
        PrivateProcessedMediaEditableMetadata left,
        PrivateProcessedMediaEditableMetadata right) =>
        left.Version == right.Version &&
        left.Title == right.Title &&
        left.Description == right.Description &&
        left.Category == right.Category &&
        left.SourceDeclaration == right.SourceDeclaration &&
        left.LicenseType == right.LicenseType &&
        left.Tags.SequenceEqual(right.Tags, StringComparer.Ordinal);

    private static void ValidateVersion(int version)
    {
        if (version != IdentityContractValidator.CurrentVersion)
        {
            throw new ArgumentOutOfRangeException(nameof(version), version, "Unsupported moderation-intake version.");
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
