using KeyDeckStudio.Core.Media;

namespace KeyDeckStudio.Application.Media;

/// <summary>Atomic persistence boundary for inert machine-local playlists.</summary>
public interface ILocalMediaPlaylistRepository
{
    /// <summary>Lists a bounded set of validated playlist snapshots.</summary>
    Task<IReadOnlyList<LocalMediaPlaylist>> ListAsync(CancellationToken cancellationToken);

    /// <summary>Gets one playlist snapshot.</summary>
    Task<LocalMediaPlaylist?> GetAsync(Guid playlistId, CancellationToken cancellationToken);

    /// <summary>Creates one validated playlist if its ID and operation are new.</summary>
    Task<LocalMediaPlaylistTransitionResult> CreateAsync(
        LocalMediaPlaylistCreateRequest request,
        CancellationToken cancellationToken);

    /// <summary>Applies one revision-checked mutation atomically.</summary>
    Task<LocalMediaPlaylistTransitionResult> ApplyAsync(
        Guid playlistId,
        LocalMediaPlaylistMutation mutation,
        CancellationToken cancellationToken);

    /// <summary>Deletes one playlist only at the exact expected revision.</summary>
    Task<LocalMediaPlaylistDeleteStatus> DeleteAsync(
        Guid playlistId,
        long expectedRevision,
        CancellationToken cancellationToken);
}

/// <summary>Closed exact-revision playlist deletion outcomes.</summary>
public enum LocalMediaPlaylistDeleteStatus
{
    /// <summary>The exact current playlist was deleted.</summary>
    Deleted = 0,

    /// <summary>The playlist exists at a different revision.</summary>
    RevisionConflict = 1,

    /// <summary>No playlist with the requested identity exists.</summary>
    PlaylistNotFound = 2,
}

/// <summary>Validated playlist creation input.</summary>
public sealed record LocalMediaPlaylistCreateRequest(
    Guid PlaylistId,
    Guid OperationId,
    string Name,
    LocalMediaPlaylistKind Kind,
    DateTimeOffset CreatedAtUtc);

/// <summary>One typed optimistic playlist mutation.</summary>
public sealed record LocalMediaPlaylistMutation(
    Guid OperationId,
    long ExpectedRevision,
    LocalMediaPlaylistMutationKind Kind,
    string? Name = null,
    Guid? ItemId = null,
    string? MediaReferenceId = null,
    LocalMediaKind? MediaKind = null,
    int? DestinationIndex = null);

/// <summary>Closed playlist mutation kinds.</summary>
public enum LocalMediaPlaylistMutationKind
{
    /// <summary>Changes the bounded display name.</summary>
    Rename = 0,

    /// <summary>Appends one opaque media reference.</summary>
    AddItem = 1,

    /// <summary>Removes one item identity.</summary>
    RemoveItem = 2,

    /// <summary>Moves one item identity to an exact zero-based position.</summary>
    ReorderItem = 3,
}

/// <summary>Closed atomic transition outcomes.</summary>
public enum LocalMediaPlaylistTransitionStatus
{
    /// <summary>The mutation produced the returned next revision.</summary>
    Applied = 0,

    /// <summary>The operation was already applied and produced no duplicate effect.</summary>
    IdempotentReplay = 1,

    /// <summary>The expected revision was stale.</summary>
    RevisionConflict = 2,

    /// <summary>The typed request failed validation.</summary>
    InvalidRequest = 3,

    /// <summary>The requested item identity was not present.</summary>
    ItemNotFound = 4,

    /// <summary>The bounded item capacity was reached.</summary>
    CapacityExceeded = 5,

    /// <summary>The requested playlist identity was not present.</summary>
    PlaylistNotFound = 6,
}

/// <summary>Playlist transition result containing a snapshot only when safe.</summary>
public sealed record LocalMediaPlaylistTransitionResult(
    LocalMediaPlaylistTransitionStatus Status,
    LocalMediaPlaylist? Playlist = null);
