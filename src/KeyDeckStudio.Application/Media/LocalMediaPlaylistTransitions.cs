using KeyDeckStudio.Core.Media;

namespace KeyDeckStudio.Application.Media;

/// <summary>Pure fail-closed local playlist creation and mutation transitions.</summary>
public static class LocalMediaPlaylistTransitions
{
    /// <summary>Creates one empty revision-one playlist.</summary>
    public static LocalMediaPlaylistTransitionResult Create(LocalMediaPlaylistCreateRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        try
        {
            if (request.OperationId == Guid.Empty ||
                request.CreatedAtUtc == default ||
                request.CreatedAtUtc.Offset != TimeSpan.Zero)
            {
                return Invalid();
            }

            var playlist = new LocalMediaPlaylist(
                request.PlaylistId,
                request.Name,
                request.Kind,
                [],
                1,
                [request.OperationId],
                request.CreatedAtUtc,
                request.CreatedAtUtc);
            return new LocalMediaPlaylistTransitionResult(
                LocalMediaPlaylistTransitionStatus.Applied,
                playlist);
        }
        catch (ArgumentException)
        {
            return Invalid();
        }
    }

    /// <summary>Applies one mutation to an immutable snapshot.</summary>
    public static LocalMediaPlaylistTransitionResult Apply(
        LocalMediaPlaylist current,
        LocalMediaPlaylistMutation mutation,
        DateTimeOffset nowUtc)
    {
        ArgumentNullException.ThrowIfNull(current);
        ArgumentNullException.ThrowIfNull(mutation);
        if (mutation.OperationId == Guid.Empty ||
            mutation.ExpectedRevision < 1 ||
            !Enum.IsDefined(mutation.Kind) ||
            nowUtc == default ||
            nowUtc.Offset != TimeSpan.Zero ||
            nowUtc < current.UpdatedAtUtc)
        {
            return Invalid();
        }

        if (current.RecentOperationIds.Contains(mutation.OperationId))
        {
            return new LocalMediaPlaylistTransitionResult(
                LocalMediaPlaylistTransitionStatus.IdempotentReplay,
                current);
        }

        if (mutation.ExpectedRevision != current.Revision)
        {
            return new LocalMediaPlaylistTransitionResult(
                LocalMediaPlaylistTransitionStatus.RevisionConflict,
                current);
        }

        try
        {
            return mutation.Kind switch
            {
                LocalMediaPlaylistMutationKind.Rename => Rename(current, mutation, nowUtc),
                LocalMediaPlaylistMutationKind.AddItem => Add(current, mutation, nowUtc),
                LocalMediaPlaylistMutationKind.RemoveItem => Remove(current, mutation, nowUtc),
                LocalMediaPlaylistMutationKind.ReorderItem => Reorder(current, mutation, nowUtc),
                _ => Invalid(),
            };
        }
        catch (ArgumentException)
        {
            return Invalid();
        }
    }

    private static LocalMediaPlaylistTransitionResult Rename(
        LocalMediaPlaylist current,
        LocalMediaPlaylistMutation mutation,
        DateTimeOffset nowUtc)
    {
        if (mutation.ItemId is not null || mutation.MediaReferenceId is not null ||
            mutation.MediaKind is not null || mutation.DestinationIndex is not null)
        {
            return Invalid();
        }

        LocalMediaPlaylist.ValidateName(mutation.Name);
        return Applied(current, mutation, current.Items, mutation.Name!.Trim(), nowUtc);
    }

    private static LocalMediaPlaylistTransitionResult Add(
        LocalMediaPlaylist current,
        LocalMediaPlaylistMutation mutation,
        DateTimeOffset nowUtc)
    {
        if (mutation.Name is not null || mutation.DestinationIndex is not null ||
            mutation.ItemId is not { } itemId || itemId == Guid.Empty ||
            mutation.MediaKind is not { } mediaKind ||
            !LocalMediaReferencePolicy.Matches(mutation.MediaReferenceId, mediaKind) ||
            !LocalMediaPlaylist.Accepts(current.Kind, mediaKind) ||
            current.Items.Any(item => item.ItemId == itemId))
        {
            return Invalid();
        }

        if (current.Items.Count >= LocalMediaPlaylist.MaximumItemCount)
        {
            return new LocalMediaPlaylistTransitionResult(
                LocalMediaPlaylistTransitionStatus.CapacityExceeded,
                current);
        }

        var items = current.Items
            .Append(new LocalMediaPlaylistItem(itemId, mutation.MediaReferenceId!, mediaKind))
            .ToArray();
        return Applied(current, mutation, items, current.Name, nowUtc);
    }

    private static LocalMediaPlaylistTransitionResult Remove(
        LocalMediaPlaylist current,
        LocalMediaPlaylistMutation mutation,
        DateTimeOffset nowUtc)
    {
        if (mutation.Name is not null || mutation.MediaReferenceId is not null ||
            mutation.MediaKind is not null || mutation.DestinationIndex is not null ||
            mutation.ItemId is not { } itemId)
        {
            return Invalid();
        }

        var index = FindItemIndex(current, itemId);
        if (index < 0)
        {
            return new LocalMediaPlaylistTransitionResult(
                LocalMediaPlaylistTransitionStatus.ItemNotFound,
                current);
        }

        var items = current.Items.Where((_, itemIndex) => itemIndex != index).ToArray();
        return Applied(current, mutation, items, current.Name, nowUtc);
    }

    private static LocalMediaPlaylistTransitionResult Reorder(
        LocalMediaPlaylist current,
        LocalMediaPlaylistMutation mutation,
        DateTimeOffset nowUtc)
    {
        if (mutation.Name is not null || mutation.MediaReferenceId is not null ||
            mutation.MediaKind is not null || mutation.ItemId is not { } itemId ||
            mutation.DestinationIndex is not { } destination ||
            destination < 0 || destination >= current.Items.Count)
        {
            return Invalid();
        }

        var source = FindItemIndex(current, itemId);
        if (source < 0)
        {
            return new LocalMediaPlaylistTransitionResult(
                LocalMediaPlaylistTransitionStatus.ItemNotFound,
                current);
        }

        var items = current.Items.ToList();
        var item = items[source];
        items.RemoveAt(source);
        items.Insert(destination, item);
        return Applied(current, mutation, items, current.Name, nowUtc);
    }

    private static int FindItemIndex(LocalMediaPlaylist playlist, Guid itemId)
    {
        for (var index = 0; index < playlist.Items.Count; index++)
        {
            if (playlist.Items[index].ItemId == itemId)
            {
                return index;
            }
        }

        return -1;
    }

    private static LocalMediaPlaylistTransitionResult Applied(
        LocalMediaPlaylist current,
        LocalMediaPlaylistMutation mutation,
        IEnumerable<LocalMediaPlaylistItem> items,
        string name,
        DateTimeOffset nowUtc)
    {
        var operations = current.RecentOperationIds
            .Append(mutation.OperationId)
            .TakeLast(LocalMediaPlaylist.MaximumRecentOperationCount)
            .ToArray();
        var playlist = new LocalMediaPlaylist(
            current.PlaylistId,
            name,
            current.Kind,
            items,
            checked(current.Revision + 1),
            operations,
            current.CreatedAtUtc,
            nowUtc);
        return new LocalMediaPlaylistTransitionResult(
            LocalMediaPlaylistTransitionStatus.Applied,
            playlist);
    }

    private static LocalMediaPlaylistTransitionResult Invalid() =>
        new(LocalMediaPlaylistTransitionStatus.InvalidRequest);
}
