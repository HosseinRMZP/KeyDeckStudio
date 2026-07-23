namespace KeyDeckStudio.Core.Media;

/// <summary>Immutable ordered machine-local playlist over opaque media references.</summary>
public sealed class LocalMediaPlaylist
{
    /// <summary>Largest accepted playlist name.</summary>
    public const int MaximumNameLength = 64;

    /// <summary>Largest bounded local playlist.</summary>
    public const int MaximumItemCount = 100;

    /// <summary>Bounded recent operation window used for idempotent replay.</summary>
    public const int MaximumRecentOperationCount = 32;

    /// <summary>Initializes and validates one immutable playlist snapshot.</summary>
    public LocalMediaPlaylist(
        Guid playlistId,
        string name,
        LocalMediaPlaylistKind kind,
        IEnumerable<LocalMediaPlaylistItem> items,
        long revision,
        IEnumerable<Guid> recentOperationIds,
        DateTimeOffset createdAtUtc,
        DateTimeOffset updatedAtUtc)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(recentOperationIds);
        if (playlistId == Guid.Empty)
        {
            throw new ArgumentException("A playlist ID is required.", nameof(playlistId));
        }

        ValidateName(name);
        if (!Enum.IsDefined(kind))
        {
            throw new ArgumentOutOfRangeException(nameof(kind), kind, null);
        }

        ArgumentOutOfRangeException.ThrowIfLessThan(revision, 1);
        var itemSnapshot = items.ToArray();
        if (itemSnapshot.Length > MaximumItemCount ||
            itemSnapshot.Any(item => item is null) ||
            itemSnapshot.Select(item => item.ItemId).Distinct().Count() != itemSnapshot.Length ||
            itemSnapshot.Any(item => !Accepts(kind, item.Kind)))
        {
            throw new ArgumentException("Playlist items failed validation.", nameof(items));
        }

        var operationSnapshot = recentOperationIds.ToArray();
        if (operationSnapshot.Length is < 1 or > MaximumRecentOperationCount ||
            operationSnapshot.Any(operationId => operationId == Guid.Empty) ||
            operationSnapshot.Distinct().Count() != operationSnapshot.Length)
        {
            throw new ArgumentException("Recent playlist operations failed validation.", nameof(recentOperationIds));
        }

        if (createdAtUtc == default || updatedAtUtc == default ||
            createdAtUtc.Offset != TimeSpan.Zero || updatedAtUtc.Offset != TimeSpan.Zero ||
            updatedAtUtc < createdAtUtc)
        {
            throw new ArgumentException("Playlist timestamps failed validation.", nameof(updatedAtUtc));
        }

        PlaylistId = playlistId;
        Name = name.Trim();
        Kind = kind;
        Items = Array.AsReadOnly(itemSnapshot);
        Revision = revision;
        RecentOperationIds = Array.AsReadOnly(operationSnapshot);
        CreatedAtUtc = createdAtUtc;
        UpdatedAtUtc = updatedAtUtc;
    }

    /// <summary>Gets the stable playlist ID.</summary>
    public Guid PlaylistId { get; }

    /// <summary>Gets the bounded display name.</summary>
    public string Name { get; }

    /// <summary>Gets the accepted media kind.</summary>
    public LocalMediaPlaylistKind Kind { get; }

    /// <summary>Gets the ordered immutable item snapshot.</summary>
    public IReadOnlyList<LocalMediaPlaylistItem> Items { get; }

    /// <summary>Gets the positive optimistic revision.</summary>
    public long Revision { get; }

    /// <summary>Gets the bounded recent operation IDs.</summary>
    public IReadOnlyList<Guid> RecentOperationIds { get; }

    /// <summary>Gets the UTC creation time.</summary>
    public DateTimeOffset CreatedAtUtc { get; }

    /// <summary>Gets the latest UTC mutation time.</summary>
    public DateTimeOffset UpdatedAtUtc { get; }

    /// <summary>Validates a playlist name.</summary>
    public static void ValidateName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name) ||
            name.Trim().Length > MaximumNameLength ||
            name.Any(char.IsControl))
        {
            throw new ArgumentException("Playlist name failed validation.", nameof(name));
        }
    }

    /// <summary>Gets whether a playlist kind accepts one media kind.</summary>
    public static bool Accepts(LocalMediaPlaylistKind playlistKind, LocalMediaKind mediaKind) =>
        playlistKind switch
        {
            LocalMediaPlaylistKind.Audio => mediaKind == LocalMediaKind.Audio,
            LocalMediaPlaylistKind.Video => mediaKind == LocalMediaKind.Video,
            LocalMediaPlaylistKind.Mixed => Enum.IsDefined(mediaKind),
            _ => false,
        };
}

/// <summary>One immutable ordered local playlist item.</summary>
public sealed class LocalMediaPlaylistItem
{
    /// <summary>Initializes a playlist item over one opaque catalog reference.</summary>
    public LocalMediaPlaylistItem(Guid itemId, string mediaReferenceId, LocalMediaKind kind)
    {
        if (itemId == Guid.Empty)
        {
            throw new ArgumentException("A playlist item ID is required.", nameof(itemId));
        }

        if (!LocalMediaReferencePolicy.Matches(mediaReferenceId, kind))
        {
            throw new ArgumentException("The media reference does not match its kind.", nameof(mediaReferenceId));
        }

        ItemId = itemId;
        MediaReferenceId = mediaReferenceId;
        Kind = kind;
    }

    /// <summary>Gets the item identity, distinct from its reusable media reference.</summary>
    public Guid ItemId { get; }

    /// <summary>Gets the opaque local media reference.</summary>
    public string MediaReferenceId { get; }

    /// <summary>Gets the exact local media kind.</summary>
    public LocalMediaKind Kind { get; }
}

/// <summary>Closed local playlist kinds.</summary>
public enum LocalMediaPlaylistKind
{
    /// <summary>Accepts audio items only.</summary>
    Audio = 0,

    /// <summary>Accepts video items only.</summary>
    Video = 1,

    /// <summary>Accepts both local audio and video items.</summary>
    Mixed = 2,
}

/// <summary>Validates opaque local-media reference shapes without resolving bytes.</summary>
public static class LocalMediaReferencePolicy
{
    /// <summary>Gets whether a reference has the exact prefix and lowercase hex payload for its kind.</summary>
    public static bool Matches(string? referenceId, LocalMediaKind kind)
    {
        if (!Enum.IsDefined(kind) || referenceId is not { Length: 36 })
        {
            return false;
        }

        var prefix = kind == LocalMediaKind.Audio ? "aud_" : "vid_";
        if (!referenceId.StartsWith(prefix, StringComparison.Ordinal))
        {
            return false;
        }

        foreach (var character in referenceId.AsSpan(4))
        {
            if (character is not (>= '0' and <= '9') and not (>= 'a' and <= 'f'))
            {
                return false;
            }
        }

        return true;
    }
}
