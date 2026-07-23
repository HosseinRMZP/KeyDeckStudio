using KeyDeckStudio.Application.Media;
using KeyDeckStudio.Core.Media;

namespace KeyDeckStudio.Application.Tests;

public sealed class LocalMediaPlaylistTransitionsTests
{
    private static readonly DateTimeOffset CreatedAt =
        new(2026, 7, 23, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void ValidCreationProducesEmptyRevisionOneSnapshot()
    {
        var operationId = Guid.NewGuid();

        var result = LocalMediaPlaylistTransitions.Create(new LocalMediaPlaylistCreateRequest(
            Guid.NewGuid(),
            operationId,
            "Stream deck",
            LocalMediaPlaylistKind.Mixed,
            CreatedAt));

        Assert.Equal(LocalMediaPlaylistTransitionStatus.Applied, result.Status);
        Assert.Equal(1, result.Playlist!.Revision);
        Assert.Empty(result.Playlist.Items);
        Assert.Equal([operationId], result.Playlist.RecentOperationIds);
    }

    [Theory]
    [InlineData("")]
    [InlineData("bad\nname")]
    public void InvalidCreationFailsWithoutSnapshot(string name)
    {
        var result = LocalMediaPlaylistTransitions.Create(new LocalMediaPlaylistCreateRequest(
            Guid.NewGuid(),
            Guid.NewGuid(),
            name,
            LocalMediaPlaylistKind.Audio,
            CreatedAt));

        Assert.Equal(LocalMediaPlaylistTransitionStatus.InvalidRequest, result.Status);
        Assert.Null(result.Playlist);
    }

    [Fact]
    public void MixedPlaylistAddsAudioAndVideoInReviewedOrder()
    {
        var playlist = CreatePlaylist(LocalMediaPlaylistKind.Mixed);
        var audioItemId = Guid.NewGuid();
        var videoItemId = Guid.NewGuid();
        var audio = Add(playlist, audioItemId, AudioReference('a'), LocalMediaKind.Audio, 1);
        var video = Add(audio.Playlist!, videoItemId, VideoReference('b'), LocalMediaKind.Video, 2);

        Assert.Equal(LocalMediaPlaylistTransitionStatus.Applied, video.Status);
        Assert.Equal(3, video.Playlist!.Revision);
        Assert.Equal([audioItemId, videoItemId], video.Playlist.Items.Select(item => item.ItemId));
    }

    [Fact]
    public void TypedPlaylistRejectsMismatchedMediaWithoutMutation()
    {
        var playlist = CreatePlaylist(LocalMediaPlaylistKind.Audio);

        var result = Add(
            playlist,
            Guid.NewGuid(),
            VideoReference('c'),
            LocalMediaKind.Video,
            1);

        Assert.Equal(LocalMediaPlaylistTransitionStatus.InvalidRequest, result.Status);
        Assert.Null(result.Playlist);
        Assert.Empty(playlist.Items);
        Assert.Equal(1, playlist.Revision);
    }

    [Fact]
    public void RenameReorderAndRemovePreserveImmutablePriorSnapshots()
    {
        var original = CreatePlaylist(LocalMediaPlaylistKind.Audio);
        var firstId = Guid.NewGuid();
        var secondId = Guid.NewGuid();
        var first = Add(original, firstId, AudioReference('1'), LocalMediaKind.Audio, 1).Playlist!;
        var second = Add(first, secondId, AudioReference('2'), LocalMediaKind.Audio, 2).Playlist!;
        var reordered = Apply(second, new LocalMediaPlaylistMutation(
            Guid.NewGuid(), 3, LocalMediaPlaylistMutationKind.ReorderItem,
            ItemId: secondId, DestinationIndex: 0), 3).Playlist!;
        var renamed = Apply(reordered, new LocalMediaPlaylistMutation(
            Guid.NewGuid(), 4, LocalMediaPlaylistMutationKind.Rename,
            Name: "Reactions"), 4).Playlist!;
        var removed = Apply(renamed, new LocalMediaPlaylistMutation(
            Guid.NewGuid(), 5, LocalMediaPlaylistMutationKind.RemoveItem,
            ItemId: firstId), 5).Playlist!;

        Assert.Equal([firstId, secondId], second.Items.Select(item => item.ItemId));
        Assert.Equal([secondId, firstId], reordered.Items.Select(item => item.ItemId));
        Assert.Equal("Reactions", renamed.Name);
        Assert.Equal([secondId], removed.Items.Select(item => item.ItemId));
        Assert.Equal(6, removed.Revision);
    }

    [Fact]
    public void RecentDuplicateOperationIsIdempotentEvenAfterLaterMutation()
    {
        var playlist = CreatePlaylist(LocalMediaPlaylistKind.Audio);
        var operationId = Guid.NewGuid();
        var itemId = Guid.NewGuid();
        var addMutation = new LocalMediaPlaylistMutation(
            operationId,
            1,
            LocalMediaPlaylistMutationKind.AddItem,
            ItemId: itemId,
            MediaReferenceId: AudioReference('d'),
            MediaKind: LocalMediaKind.Audio);
        var added = Apply(playlist, addMutation, 1).Playlist!;
        var renamed = Apply(added, new LocalMediaPlaylistMutation(
            Guid.NewGuid(), 2, LocalMediaPlaylistMutationKind.Rename, Name: "Later"), 2).Playlist!;

        var replay = Apply(renamed, addMutation, 3);

        Assert.Equal(LocalMediaPlaylistTransitionStatus.IdempotentReplay, replay.Status);
        Assert.Same(renamed, replay.Playlist);
        Assert.Single(replay.Playlist!.Items);
        Assert.Equal(3, replay.Playlist.Revision);
    }

    [Fact]
    public void StaleRevisionConflictsBeforeMutation()
    {
        var playlist = CreatePlaylist(LocalMediaPlaylistKind.Mixed);

        var result = Apply(playlist, new LocalMediaPlaylistMutation(
            Guid.NewGuid(), 99, LocalMediaPlaylistMutationKind.Rename, Name: "Stale"), 1);

        Assert.Equal(LocalMediaPlaylistTransitionStatus.RevisionConflict, result.Status);
        Assert.Same(playlist, result.Playlist);
    }

    [Fact]
    public void CapacityBoundaryRejectsAnotherItem()
    {
        var items = Enumerable.Range(0, LocalMediaPlaylist.MaximumItemCount)
            .Select(index => new LocalMediaPlaylistItem(
                Guid.NewGuid(),
                $"aud_{index:x32}",
                LocalMediaKind.Audio))
            .ToArray();
        var playlist = new LocalMediaPlaylist(
            Guid.NewGuid(),
            "Full",
            LocalMediaPlaylistKind.Audio,
            items,
            1,
            [Guid.NewGuid()],
            CreatedAt,
            CreatedAt);

        var result = Add(
            playlist,
            Guid.NewGuid(),
            AudioReference('f'),
            LocalMediaKind.Audio,
            1);

        Assert.Equal(LocalMediaPlaylistTransitionStatus.CapacityExceeded, result.Status);
        Assert.Same(playlist, result.Playlist);
    }

    private static LocalMediaPlaylist CreatePlaylist(LocalMediaPlaylistKind kind) =>
        LocalMediaPlaylistTransitions.Create(new LocalMediaPlaylistCreateRequest(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "Playlist",
            kind,
            CreatedAt)).Playlist!;

    private static LocalMediaPlaylistTransitionResult Add(
        LocalMediaPlaylist playlist,
        Guid itemId,
        string referenceId,
        LocalMediaKind kind,
        int minute) =>
        Apply(playlist, new LocalMediaPlaylistMutation(
            Guid.NewGuid(),
            playlist.Revision,
            LocalMediaPlaylistMutationKind.AddItem,
            ItemId: itemId,
            MediaReferenceId: referenceId,
            MediaKind: kind), minute);

    private static LocalMediaPlaylistTransitionResult Apply(
        LocalMediaPlaylist playlist,
        LocalMediaPlaylistMutation mutation,
        int minute) =>
        LocalMediaPlaylistTransitions.Apply(playlist, mutation, CreatedAt.AddMinutes(minute));

    private static string AudioReference(char character) => $"aud_{new string(character, 32)}";

    private static string VideoReference(char character) => $"vid_{new string(character, 32)}";
}
