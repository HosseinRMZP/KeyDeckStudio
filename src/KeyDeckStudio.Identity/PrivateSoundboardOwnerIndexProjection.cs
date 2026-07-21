using System.Collections.ObjectModel;

namespace KeyDeckStudio.Identity;

/// <summary>One bounded owner-facing Soundboard index entry.</summary>
/// <param name="Version">The projection version.</param>
/// <param name="CollectionId">The opaque private collection ID.</param>
/// <param name="Name">The normalized private Soundboard name.</param>
/// <param name="LifecycleStatus">The Active or Archived lifecycle status.</param>
/// <param name="UpdatedAt">The UTC last-update time.</param>
public sealed record PrivateSoundboardOwnerIndexItem(
    int Version,
    Guid CollectionId,
    string Name,
    PrivateSoundboardLifecycleStatus LifecycleStatus,
    DateTimeOffset UpdatedAt)
{
    /// <inheritdoc />
    public override string ToString() =>
        $"{nameof(PrivateSoundboardOwnerIndexItem)} {{ Collection = [REDACTED], Name = [REDACTED], Lifecycle = {LifecycleStatus}, UpdatedAt = {UpdatedAt:O} }}";
}

/// <summary>A bounded snapshotted exact-owner Soundboard index.</summary>
/// <param name="Version">The projection version.</param>
/// <param name="Soundboards">One to 100 newest-first private Soundboard entries.</param>
public sealed record PrivateSoundboardOwnerIndexProjection(
    int Version,
    IReadOnlyList<PrivateSoundboardOwnerIndexItem> Soundboards)
{
    /// <inheritdoc />
    public override string ToString() =>
        $"{nameof(PrivateSoundboardOwnerIndexProjection)} {{ Soundboards = [REDACTED] }}";
}

internal static class PrivateSoundboardOwnerIndexProjectionPolicy
{
    private const int MaximumSoundboardCount = 100;

    public static PrivateSoundboardOwnerIndexProjection CreateProjection(
        PrivateSoundboardOwnerContext context,
        IReadOnlyList<PrivateSoundboardCollectionDraft> drafts)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(drafts);
        PrivateSoundboardCollectionDraftContractValidator.Validate(context);
        var snapshot = drafts.ToArray();
        if (snapshot.Length is < 1 or > MaximumSoundboardCount)
        {
            throw new ArgumentException("A private Soundboard index requires one to 100 drafts.", nameof(drafts));
        }

        foreach (var draft in snapshot)
        {
            PrivateSoundboardCollectionDraftContractValidator.Validate(draft);
        }

        if (snapshot.Select(draft => draft.CollectionId).Distinct().Count() != snapshot.Length)
        {
            throw new ArgumentException("Private Soundboard index IDs must be unique.", nameof(drafts));
        }

        if (context.CallerKind != CreatorProfileViewerKind.Authenticated ||
            !context.AuthenticatedAccountId.HasValue ||
            snapshot.Any(draft => draft.UserAccountId != context.AuthenticatedAccountId.Value))
        {
            throw new InvalidOperationException("Only the exact owner can project this Soundboard index.");
        }

        var projected = snapshot
            .OrderByDescending(draft => draft.UpdatedAt)
            .ThenBy(draft => draft.CollectionId)
            .Select(draft => new PrivateSoundboardOwnerIndexItem(
                IdentityContractValidator.CurrentVersion,
                draft.CollectionId,
                draft.Name,
                draft.LifecycleStatus,
                draft.UpdatedAt))
            .ToArray();
        return new(
            IdentityContractValidator.CurrentVersion,
            new ReadOnlyCollection<PrivateSoundboardOwnerIndexItem>(projected));
    }
}
