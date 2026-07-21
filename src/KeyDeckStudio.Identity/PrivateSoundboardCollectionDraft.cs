using System.Collections.ObjectModel;
using System.Text;
using KeyDeckStudio.Core.Future;

namespace KeyDeckStudio.Identity;

/// <summary>One ordered opaque SoundClip reference in a private Soundboard draft.</summary>
/// <param name="Version">The contract version.</param>
/// <param name="AssetId">The opaque media asset ID.</param>
/// <param name="AssetType">The media type, which must be SoundClip.</param>
/// <param name="Position">The zero-based contiguous position.</param>
public sealed record PrivateSoundboardItemReference(
    int Version,
    Guid AssetId,
    MediaAssetType AssetType,
    int Position)
{
    /// <summary>Gets the exact processed-asset revision required by this reference.</summary>
    public long ExpectedAssetRevision { get; init; }
}

/// <summary>An authentication context for private Soundboard ownership.</summary>
/// <param name="Version">The contract version.</param>
/// <param name="CallerKind">Whether the caller is authenticated.</param>
/// <param name="AuthenticatedAccountId">The authenticated account ID, or null.</param>
public sealed record PrivateSoundboardOwnerContext(
    int Version,
    CreatorProfileViewerKind CallerKind,
    Guid? AuthenticatedAccountId)
{
    /// <inheritdoc />
    public override string ToString() =>
        $"{nameof(PrivateSoundboardOwnerContext)} {{ CallerKind = {CallerKind}, Owner = [REDACTED] }}";
}

/// <summary>An exact-owner optimistic save request for a private Soundboard draft.</summary>
/// <param name="Version">The contract version.</param>
/// <param name="RequestId">The opaque idempotency request ID.</param>
/// <param name="CollectionId">The opaque Soundboard collection ID.</param>
/// <param name="UserAccountId">The claimed exact owner account ID.</param>
/// <param name="ExpectedRevision">Zero for create, otherwise the exact current revision.</param>
/// <param name="Name">The bounded normalized Soundboard name.</param>
/// <param name="Description">The optional bounded normalized description.</param>
/// <param name="Items">One to 64 ordered opaque SoundClip references.</param>
/// <param name="RequestedAt">The UTC requested save time.</param>
public sealed record SavePrivateSoundboardCollectionDraftCommand(
    int Version,
    Guid RequestId,
    Guid CollectionId,
    Guid UserAccountId,
    long ExpectedRevision,
    string Name,
    string? Description,
    IReadOnlyList<PrivateSoundboardItemReference> Items,
    DateTimeOffset RequestedAt)
{
    /// <inheritdoc />
    public override string ToString() =>
        $"{nameof(SavePrivateSoundboardCollectionDraftCommand)} {{ Request = [REDACTED], Collection = [REDACTED], Owner = [REDACTED], ExpectedRevision = {ExpectedRevision}, Text = [REDACTED], Items = [REDACTED] }}";
}

/// <summary>A private owner-only Soundboard collection draft.</summary>
/// <param name="Version">The contract version.</param>
/// <param name="CollectionId">The opaque collection ID.</param>
/// <param name="UserAccountId">The exact owner account ID.</param>
/// <param name="CollectionType">The collection type, which must be Soundboard.</param>
/// <param name="Name">The bounded normalized name.</param>
/// <param name="Description">The optional bounded normalized description.</param>
/// <param name="Visibility">The visibility, which must remain Private.</param>
/// <param name="Items">The snapshotted ordered SoundClip references.</param>
/// <param name="Revision">The positive optimistic collection revision.</param>
/// <param name="LastMutationRequestId">The exact last successful request ID.</param>
/// <param name="CreatedAt">The UTC creation time.</param>
/// <param name="UpdatedAt">The UTC last-update time.</param>
public sealed record PrivateSoundboardCollectionDraft(
    int Version,
    Guid CollectionId,
    Guid UserAccountId,
    CollectionType CollectionType,
    string Name,
    string? Description,
    ContentVisibility Visibility,
    IReadOnlyList<PrivateSoundboardItemReference> Items,
    long Revision,
    Guid LastMutationRequestId,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt)
{
    /// <summary>Gets the active or archived owner lifecycle state.</summary>
    public PrivateSoundboardLifecycleStatus LifecycleStatus { get; init; } =
        PrivateSoundboardLifecycleStatus.Active;

    /// <summary>Gets the last successful archive/restore request ID, if any.</summary>
    public Guid? LastLifecycleRequestId { get; init; }

    /// <summary>Gets the current archive time, or null while active.</summary>
    public DateTimeOffset? ArchivedAt { get; init; }

    /// <inheritdoc />
    public override string ToString() =>
        $"{nameof(PrivateSoundboardCollectionDraft)} {{ Collection = [REDACTED], Owner = [REDACTED], Type = {CollectionType}, Text = [REDACTED], Items = [REDACTED], Visibility = {Visibility}, Lifecycle = {LifecycleStatus}, Revision = {Revision}, Requests = [REDACTED] }}";
}

/// <summary>Optional private Soundboard draft state.</summary>
/// <param name="Version">The contract version.</param>
/// <param name="Draft">The current private Soundboard draft, or null.</param>
public sealed record PrivateSoundboardCollectionDraftState(
    int Version,
    PrivateSoundboardCollectionDraft? Draft)
{
    /// <inheritdoc />
    public override string ToString() =>
        $"{nameof(PrivateSoundboardCollectionDraftState)} {{ Draft = [REDACTED] }}";
}

internal enum PrivateSoundboardCollectionDraftTransitionStatus
{
    Applied = 0,
    Replayed = 1,
    ReplayConflict = 2,
    NotOwner = 3,
    TargetMismatch = 4,
    RevisionConflict = 5,
    InvalidState = 6,
    AssetEvidenceMissing = 7,
    AssetEvidenceMismatch = 8,
    AssetRevisionConflict = 9,
    AssetIneligible = 10,
}

internal sealed record PrivateSoundboardCollectionDraftTransitionResult(
    PrivateSoundboardCollectionDraftTransitionStatus Status,
    PrivateSoundboardCollectionDraftState? State);

internal static class PrivateSoundboardCollectionDraftTransition
{
    public static PrivateSoundboardCollectionDraftTransitionResult Save(
        PrivateSoundboardCollectionDraftState state,
        PrivateSoundboardOwnerContext context,
        SavePrivateSoundboardCollectionDraftCommand command,
        IReadOnlyList<PrivateProcessedMediaAssetDraft> serverAssetSnapshots)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(serverAssetSnapshots);
        PrivateSoundboardCollectionDraftContractValidator.Validate(state);
        PrivateSoundboardCollectionDraftContractValidator.Validate(context);
        PrivateSoundboardCollectionDraftContractValidator.Validate(command);

        if (context.CallerKind != CreatorProfileViewerKind.Authenticated ||
            context.AuthenticatedAccountId != command.UserAccountId)
        {
            return Result(PrivateSoundboardCollectionDraftTransitionStatus.NotOwner);
        }

        var items = PrivateSoundboardCollectionDraftContractValidator.Snapshot(command.Items);
        var existing = state.Draft;
        if (existing is null)
        {
            if (command.ExpectedRevision != 0)
            {
                return Result(PrivateSoundboardCollectionDraftTransitionStatus.RevisionConflict);
            }

            var eligibility = ValidateEligibility(command, serverAssetSnapshots);
            if (eligibility is not null)
            {
                return eligibility;
            }

            var created = new PrivateSoundboardCollectionDraft(
                IdentityContractValidator.CurrentVersion,
                command.CollectionId,
                command.UserAccountId,
                CollectionType.Soundboard,
                command.Name,
                command.Description,
                ContentVisibility.Private,
                items,
                Revision: 1,
                command.RequestId,
                command.RequestedAt,
                command.RequestedAt);
            var createdState = state with { Draft = created };
            PrivateSoundboardCollectionDraftContractValidator.Validate(createdState);
            return Result(PrivateSoundboardCollectionDraftTransitionStatus.Applied, createdState);
        }

        if (command.UserAccountId != existing.UserAccountId)
        {
            return Result(PrivateSoundboardCollectionDraftTransitionStatus.NotOwner);
        }

        if (command.CollectionId != existing.CollectionId)
        {
            return Result(PrivateSoundboardCollectionDraftTransitionStatus.TargetMismatch);
        }

        if (command.RequestId == existing.LastMutationRequestId)
        {
            return command.ExpectedRevision == existing.Revision - 1 &&
                command.Name == existing.Name &&
                command.Description == existing.Description &&
                command.RequestedAt == existing.UpdatedAt &&
                items.SequenceEqual(existing.Items)
                ? Result(PrivateSoundboardCollectionDraftTransitionStatus.Replayed, state)
                : Result(PrivateSoundboardCollectionDraftTransitionStatus.ReplayConflict);
        }

        if (existing.LifecycleStatus != PrivateSoundboardLifecycleStatus.Active)
        {
            return Result(PrivateSoundboardCollectionDraftTransitionStatus.InvalidState);
        }

        if (command.ExpectedRevision != existing.Revision)
        {
            return Result(PrivateSoundboardCollectionDraftTransitionStatus.RevisionConflict);
        }

        var updateEligibility = ValidateEligibility(command, serverAssetSnapshots);
        if (updateEligibility is not null)
        {
            return updateEligibility;
        }

        if (command.RequestedAt <= existing.UpdatedAt)
        {
            return Result(PrivateSoundboardCollectionDraftTransitionStatus.InvalidState);
        }

        var updated = existing with
        {
            Name = command.Name,
            Description = command.Description,
            Items = items,
            Revision = existing.Revision + 1,
            LastMutationRequestId = command.RequestId,
            UpdatedAt = command.RequestedAt,
        };
        var updatedState = state with { Draft = updated };
        PrivateSoundboardCollectionDraftContractValidator.Validate(updatedState);
        return Result(PrivateSoundboardCollectionDraftTransitionStatus.Applied, updatedState);
    }

    private static PrivateSoundboardCollectionDraftTransitionResult? ValidateEligibility(
        SavePrivateSoundboardCollectionDraftCommand command,
        IReadOnlyList<PrivateProcessedMediaAssetDraft> serverAssetSnapshots)
    {
        if (serverAssetSnapshots.Count == 0)
        {
            return Result(PrivateSoundboardCollectionDraftTransitionStatus.AssetEvidenceMissing);
        }

        var snapshots = serverAssetSnapshots
            .Select(PrivateProcessedMediaAssetDraftContractValidator.Snapshot)
            .ToArray();
        if (snapshots.Length != command.Items.Count ||
            snapshots.Select(asset => asset.AssetId).Distinct().Count() != snapshots.Length)
        {
            return Result(PrivateSoundboardCollectionDraftTransitionStatus.AssetEvidenceMismatch);
        }

        var byAssetId = snapshots.ToDictionary(asset => asset.AssetId);
        foreach (var item in command.Items)
        {
            if (!byAssetId.TryGetValue(item.AssetId, out var asset))
            {
                return Result(PrivateSoundboardCollectionDraftTransitionStatus.AssetEvidenceMismatch);
            }

            if (asset.Revision != item.ExpectedAssetRevision)
            {
                return Result(PrivateSoundboardCollectionDraftTransitionStatus.AssetRevisionConflict);
            }

            if (asset.UserAccountId != command.UserAccountId ||
                asset.AssetType != MediaAssetType.SoundClip ||
                asset.AssetType != item.AssetType ||
                asset.Visibility != ContentVisibility.Private ||
                asset.ModerationStatus != MediaModerationStatus.Pending)
            {
                return Result(PrivateSoundboardCollectionDraftTransitionStatus.AssetIneligible);
            }
        }

        return null;
    }

    private static PrivateSoundboardCollectionDraftTransitionResult Result(
        PrivateSoundboardCollectionDraftTransitionStatus status,
        PrivateSoundboardCollectionDraftState? state = null) =>
        new(status, state);
}

/// <summary>Pure validation and snapshotting for private Soundboard drafts.</summary>
public static class PrivateSoundboardCollectionDraftContractValidator
{
    private const int MaximumNameLength = 100;
    private const int MaximumDescriptionLength = 500;
    private const int MaximumItemCount = 64;

    /// <summary>Validates one ordered SoundClip reference.</summary>
    /// <param name="value">The untrusted item reference.</param>
    public static void Validate(PrivateSoundboardItemReference value)
    {
        ArgumentNullException.ThrowIfNull(value);
        ValidateVersion(value.Version);
        if (value.AssetId == Guid.Empty || value.AssetType != MediaAssetType.SoundClip ||
            value.Position < 0 || value.ExpectedAssetRevision < 1)
        {
            throw new ArgumentException("Private Soundboard item reference is invalid.", nameof(value));
        }
    }

    /// <summary>Validates a private Soundboard owner context.</summary>
    /// <param name="value">The untrusted owner context.</param>
    public static void Validate(PrivateSoundboardOwnerContext value)
    {
        ArgumentNullException.ThrowIfNull(value);
        ValidateVersion(value.Version);
        var validAnonymous = value.CallerKind == CreatorProfileViewerKind.Anonymous &&
            value.AuthenticatedAccountId is null;
        var validAuthenticated = value.CallerKind == CreatorProfileViewerKind.Authenticated &&
            value.AuthenticatedAccountId.HasValue && value.AuthenticatedAccountId.Value != Guid.Empty;
        if (!validAnonymous && !validAuthenticated)
        {
            throw new ArgumentException("Private Soundboard owner context is inconsistent.", nameof(value));
        }
    }

    /// <summary>Validates an optimistic private Soundboard save request.</summary>
    /// <param name="value">The untrusted save request.</param>
    public static void Validate(SavePrivateSoundboardCollectionDraftCommand value)
    {
        ArgumentNullException.ThrowIfNull(value);
        ValidateVersion(value.Version);
        ValidateId(value.RequestId, nameof(value.RequestId));
        ValidateId(value.CollectionId, nameof(value.CollectionId));
        ValidateId(value.UserAccountId, nameof(value.UserAccountId));
        if (value.ExpectedRevision < 0)
        {
            throw new ArgumentException("Expected collection revision cannot be negative.", nameof(value));
        }

        ValidateText(value.Name, MaximumNameLength, allowLineFeed: false, nameof(value.Name));
        if (value.Description is not null)
        {
            ValidateText(
                value.Description,
                MaximumDescriptionLength,
                allowLineFeed: true,
                nameof(value.Description));
        }

        ValidateItems(value.Items);
        ValidateUtc(value.RequestedAt, nameof(value.RequestedAt));
    }

    /// <summary>Validates a persisted private Soundboard draft.</summary>
    /// <param name="value">The untrusted persisted draft.</param>
    public static void Validate(PrivateSoundboardCollectionDraft value)
    {
        ArgumentNullException.ThrowIfNull(value);
        ValidateVersion(value.Version);
        ValidateId(value.CollectionId, nameof(value.CollectionId));
        ValidateId(value.UserAccountId, nameof(value.UserAccountId));
        ValidateId(value.LastMutationRequestId, nameof(value.LastMutationRequestId));
        if (value.CollectionType != CollectionType.Soundboard ||
            value.Visibility != ContentVisibility.Private || value.Revision < 1)
        {
            throw new ArgumentException("Soundboard draft type, visibility or revision is invalid.", nameof(value));
        }

        if (!Enum.IsDefined(value.LifecycleStatus) ||
            value.LastLifecycleRequestId == Guid.Empty ||
            (value.LifecycleStatus == PrivateSoundboardLifecycleStatus.Active && value.ArchivedAt is not null) ||
            (value.LifecycleStatus == PrivateSoundboardLifecycleStatus.Archived &&
                (!value.LastLifecycleRequestId.HasValue || value.ArchivedAt != value.UpdatedAt ||
                    value.Revision < 2)))
        {
            throw new ArgumentException("Soundboard lifecycle state is invalid.", nameof(value));
        }

        ValidateText(value.Name, MaximumNameLength, allowLineFeed: false, nameof(value.Name));
        if (value.Description is not null)
        {
            ValidateText(
                value.Description,
                MaximumDescriptionLength,
                allowLineFeed: true,
                nameof(value.Description));
        }

        ValidateItems(value.Items);
        if (!value.Items.Select(item => item.Position).SequenceEqual(Enumerable.Range(0, value.Items.Count)))
        {
            throw new ArgumentException("Persisted Soundboard items must use canonical order.", nameof(value));
        }

        ValidateUtc(value.CreatedAt, nameof(value.CreatedAt));
        ValidateUtc(value.UpdatedAt, nameof(value.UpdatedAt));
        if (value.UpdatedAt < value.CreatedAt)
        {
            throw new ArgumentException("Private Soundboard timeline is invalid.", nameof(value));
        }
    }

    /// <summary>Validates optional persisted private Soundboard state.</summary>
    /// <param name="value">The untrusted state.</param>
    public static void Validate(PrivateSoundboardCollectionDraftState value)
    {
        ArgumentNullException.ThrowIfNull(value);
        ValidateVersion(value.Version);
        if (value.Draft is not null)
        {
            Validate(value.Draft);
        }
    }

    internal static IReadOnlyList<PrivateSoundboardItemReference> Snapshot(
        IReadOnlyList<PrivateSoundboardItemReference> items)
    {
        ValidateItems(items);
        return new ReadOnlyCollection<PrivateSoundboardItemReference>([.. items.OrderBy(item => item.Position)]);
    }

    private static void ValidateItems(IReadOnlyList<PrivateSoundboardItemReference> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        if (items.Count is < 1 or > MaximumItemCount)
        {
            throw new ArgumentException("A private Soundboard requires one to 64 items.", nameof(items));
        }

        foreach (var item in items)
        {
            Validate(item);
        }

        if (items.Select(item => item.AssetId).Distinct().Count() != items.Count ||
            !items.Select(item => item.Position).Order().SequenceEqual(Enumerable.Range(0, items.Count)))
        {
            throw new ArgumentException("Soundboard items must be unique and contiguously ordered.", nameof(items));
        }
    }

    private static void ValidateText(
        string value,
        int maximumLength,
        bool allowLineFeed,
        string parameterName)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > maximumLength ||
            value != value.Trim() || value != value.Normalize(NormalizationForm.FormC) ||
            value.Any(character => char.IsControl(character) && (!allowLineFeed || character != '\n')))
        {
            throw new ArgumentException("Soundboard text must be bounded normalized plain text.", parameterName);
        }
    }

    private static void ValidateVersion(int version)
    {
        if (version != IdentityContractValidator.CurrentVersion)
        {
            throw new ArgumentOutOfRangeException(nameof(version), version, "Unsupported Soundboard version.");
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
