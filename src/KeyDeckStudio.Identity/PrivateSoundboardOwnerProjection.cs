using System.Collections.ObjectModel;
using KeyDeckStudio.Core.Future;

namespace KeyDeckStudio.Identity;

/// <summary>An allowlisted owner-facing Soundboard item availability.</summary>
public enum PrivateSoundboardItemAvailability
{
    /// <summary>No availability decision was made.</summary>
    None = 0,
    /// <summary>The exact current private SoundClip snapshot remains eligible.</summary>
    Available = 1,
    /// <summary>The item cannot currently be used.</summary>
    Unavailable = 2,
}

/// <summary>One owner-facing ordered Soundboard item.</summary>
/// <param name="Version">The projection version.</param>
/// <param name="AssetId">The opaque SoundClip asset ID.</param>
/// <param name="Position">The zero-based item position.</param>
/// <param name="Availability">The allowlisted current availability.</param>
public sealed record PrivateSoundboardOwnerItemProjection(
    int Version,
    Guid AssetId,
    int Position,
    PrivateSoundboardItemAvailability Availability)
{
    /// <inheritdoc />
    public override string ToString() =>
        $"{nameof(PrivateSoundboardOwnerItemProjection)} {{ Asset = [REDACTED], Position = {Position}, Availability = {Availability} }}";
}

/// <summary>An exact-owner private Soundboard detail projection.</summary>
/// <param name="Version">The projection version.</param>
/// <param name="CollectionId">The opaque Soundboard collection ID.</param>
/// <param name="Name">The normalized private Soundboard name.</param>
/// <param name="Description">The optional normalized private description.</param>
/// <param name="Items">The snapshotted ordered owner-facing items.</param>
/// <param name="UpdatedAt">The UTC collection update time.</param>
public sealed record PrivateSoundboardOwnerProjection(
    int Version,
    Guid CollectionId,
    string Name,
    string? Description,
    IReadOnlyList<PrivateSoundboardOwnerItemProjection> Items,
    DateTimeOffset UpdatedAt)
{
    /// <inheritdoc />
    public override string ToString() =>
        $"{nameof(PrivateSoundboardOwnerProjection)} {{ Collection = [REDACTED], Text = [REDACTED], Items = [REDACTED] }}";
}

internal sealed record PrivateSoundboardCurrentAssetSnapshot(
    int Version,
    Guid AssetId,
    Guid UserAccountId,
    MediaAssetType AssetType,
    long Revision,
    ContentVisibility Visibility,
    MediaModerationStatus ModerationStatus)
{
    public override string ToString() =>
        $"{nameof(PrivateSoundboardCurrentAssetSnapshot)} {{ Asset = [REDACTED], Owner = [REDACTED], Type = {AssetType}, Revision = {Revision}, Visibility = {Visibility}, Moderation = {ModerationStatus} }}";
}

internal enum PrivateSoundboardOwnerReadStopReason
{
    None = 0,
    DraftMissing = 1,
    NotOwner = 2,
    Archived = 3,
}

internal sealed record PrivateSoundboardOwnerReadDecision(
    bool Allowed,
    Guid CollectionId,
    Guid UserAccountId,
    long CollectionRevision,
    PrivateSoundboardOwnerReadStopReason StopReason)
{
    public override string ToString() =>
        $"{nameof(PrivateSoundboardOwnerReadDecision)} {{ Allowed = {Allowed}, Target = [REDACTED], Owner = [REDACTED], Revision = {CollectionRevision}, StopReason = {StopReason} }}";
}

internal static class PrivateSoundboardOwnerProjectionPolicy
{
    public static PrivateSoundboardOwnerReadDecision Authorize(
        PrivateSoundboardCollectionDraftState state,
        PrivateSoundboardOwnerContext context)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(context);
        PrivateSoundboardCollectionDraftContractValidator.Validate(state);
        PrivateSoundboardCollectionDraftContractValidator.Validate(context);
        var draft = state.Draft;
        if (draft is null)
        {
            return new(false, Guid.Empty, Guid.Empty, 0, PrivateSoundboardOwnerReadStopReason.DraftMissing);
        }

        var isOwner = context.CallerKind == CreatorProfileViewerKind.Authenticated &&
            context.AuthenticatedAccountId == draft.UserAccountId;
        if (!isOwner)
        {
            return new(
                false,
                draft.CollectionId,
                draft.UserAccountId,
                draft.Revision,
                PrivateSoundboardOwnerReadStopReason.NotOwner);
        }

        var allowed = draft.LifecycleStatus == PrivateSoundboardLifecycleStatus.Active;
        return new(
            allowed,
            draft.CollectionId,
            draft.UserAccountId,
            draft.Revision,
            allowed ? PrivateSoundboardOwnerReadStopReason.None : PrivateSoundboardOwnerReadStopReason.Archived);
    }

    public static PrivateSoundboardOwnerProjection CreateProjection(
        PrivateSoundboardOwnerReadDecision decision,
        PrivateSoundboardCollectionDraftState state,
        IReadOnlyList<PrivateSoundboardCurrentAssetSnapshot> currentAssets)
    {
        ArgumentNullException.ThrowIfNull(decision);
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(currentAssets);
        PrivateSoundboardCollectionDraftContractValidator.Validate(state);
        Validate(decision);
        var draft = state.Draft;
        if (draft is null || !decision.Allowed ||
            draft.LifecycleStatus != PrivateSoundboardLifecycleStatus.Active ||
            decision.CollectionId != draft.CollectionId ||
            decision.UserAccountId != draft.UserAccountId ||
            decision.CollectionRevision != draft.Revision)
        {
            throw new InvalidOperationException("The read decision cannot project this Soundboard.");
        }

        var assets = currentAssets.ToArray();
        foreach (var asset in assets)
        {
            Validate(asset);
        }

        var itemIds = draft.Items.Select(item => item.AssetId).ToHashSet();
        if (assets.Length > draft.Items.Count ||
            assets.Select(asset => asset.AssetId).Distinct().Count() != assets.Length ||
            assets.Any(asset => !itemIds.Contains(asset.AssetId)))
        {
            throw new InvalidOperationException("Current SoundClip evidence is ambiguous or out of scope.");
        }

        var byAssetId = assets.ToDictionary(asset => asset.AssetId);
        var items = draft.Items.Select(item =>
        {
            var available = byAssetId.TryGetValue(item.AssetId, out var asset) &&
                asset.UserAccountId == draft.UserAccountId &&
                asset.AssetType == MediaAssetType.SoundClip &&
                asset.Revision == item.ExpectedAssetRevision &&
                asset.Visibility == ContentVisibility.Private &&
                asset.ModerationStatus == MediaModerationStatus.Pending;
            return new PrivateSoundboardOwnerItemProjection(
                IdentityContractValidator.CurrentVersion,
                item.AssetId,
                item.Position,
                available
                    ? PrivateSoundboardItemAvailability.Available
                    : PrivateSoundboardItemAvailability.Unavailable);
        }).ToArray();

        return new(
            IdentityContractValidator.CurrentVersion,
            draft.CollectionId,
            draft.Name,
            draft.Description,
            new ReadOnlyCollection<PrivateSoundboardOwnerItemProjection>(items),
            draft.UpdatedAt);
    }

    private static void Validate(PrivateSoundboardOwnerReadDecision value)
    {
        var validAllowed = value.Allowed && value.StopReason == PrivateSoundboardOwnerReadStopReason.None &&
            value.CollectionId != Guid.Empty && value.UserAccountId != Guid.Empty && value.CollectionRevision > 0;
        var validDenied = !value.Allowed && value.StopReason != PrivateSoundboardOwnerReadStopReason.None;
        if (!validAllowed && !validDenied)
        {
            throw new ArgumentException("Soundboard owner read decision is inconsistent.", nameof(value));
        }
    }

    private static void Validate(PrivateSoundboardCurrentAssetSnapshot value)
    {
        ArgumentNullException.ThrowIfNull(value);
        if (value.Version != IdentityContractValidator.CurrentVersion ||
            value.AssetId == Guid.Empty || value.UserAccountId == Guid.Empty || value.Revision < 1 ||
            !Enum.IsDefined(value.AssetType) || !Enum.IsDefined(value.Visibility) ||
            !Enum.IsDefined(value.ModerationStatus))
        {
            throw new ArgumentException("Current SoundClip snapshot is invalid.", nameof(value));
        }
    }
}
