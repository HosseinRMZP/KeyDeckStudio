using KeyDeckStudio.App.ViewModels;
using KeyDeckStudio.Application.Media;
using KeyDeckStudio.Core.Media;

namespace KeyDeckStudio.IntegrationTests;

public sealed class MediaLibraryViewModelTests
{
    [Fact]
    public async Task SuccessfulImportsAppearNewestFirstWithoutSourcePath()
    {
        var audio = Asset("aud_11111111111111111111111111111111", LocalMediaKind.Audio, "Voice one", ".mp3");
        var video = Asset("vid_22222222222222222222222222222222", LocalMediaKind.Video, "Meme two", ".mp4");
        var viewModel = new MediaLibraryViewModel(
            new AudioCatalog(new LocalMediaImportResult(LocalMediaImportStatus.Imported, audio)),
            new VideoCatalog(new LocalMediaImportResult(LocalMediaImportStatus.Imported, video)),
            new PlaylistRepository());

        Assert.True(await viewModel.ImportAudioPathAsync(
            @"C:\private\voice.mp3",
            TestContext.Current.CancellationToken));
        Assert.True(await viewModel.ImportVideoPathAsync(
            @"C:\private\meme.mp4",
            TestContext.Current.CancellationToken));

        Assert.Collection(
            viewModel.Items,
            item =>
            {
                Assert.Equal("Meme two", item.DisplayName);
                Assert.Equal("VIDEO MEME", item.KindText);
                Assert.DoesNotContain(@"C:\", item.Detail, StringComparison.Ordinal);
            },
            item =>
            {
                Assert.Equal("Voice one", item.DisplayName);
                Assert.Equal("VOICE / SOUND", item.KindText);
                Assert.DoesNotContain(@"C:\", item.Detail, StringComparison.Ordinal);
            });
    }

    [Fact]
    public async Task RejectedImportDoesNotCreateLibraryItem()
    {
        var viewModel = new MediaLibraryViewModel(
            new AudioCatalog(new LocalMediaImportResult(LocalMediaImportStatus.SignatureMismatch)),
            new VideoCatalog(new LocalMediaImportResult(LocalMediaImportStatus.TooLarge)),
            new PlaylistRepository());

        Assert.False(await viewModel.ImportAudioPathAsync(
            @"C:\fake.mp3",
            TestContext.Current.CancellationToken));
        Assert.False(await viewModel.ImportVideoPathAsync(
            @"C:\fake.mp4",
            TestContext.Current.CancellationToken));
        Assert.Empty(viewModel.Items);
    }

    [Fact]
    public async Task InitializationMergesPersistedCatalogsNewestFirst()
    {
        var older = Asset(
            "aud_11111111111111111111111111111111",
            LocalMediaKind.Audio,
            "Older",
            ".wav");
        var newer = Asset(
            "vid_22222222222222222222222222222222",
            LocalMediaKind.Video,
            "Newer",
            ".mp4") with
        {
            ImportedAtUtc = older.ImportedAtUtc.AddMinutes(1),
        };
        var viewModel = new MediaLibraryViewModel(
            new AudioCatalog(
                new LocalMediaImportResult(LocalMediaImportStatus.InvalidPath),
                [older]),
            new VideoCatalog(
                new LocalMediaImportResult(LocalMediaImportStatus.InvalidPath),
                [newer]),
            new PlaylistRepository());

        await viewModel.InitializeAsync(TestContext.Current.CancellationToken);

        Assert.Equal(["Newer", "Older"], viewModel.Items.Select(item => item.DisplayName));
    }

    [Fact]
    public async Task CreatesPlaylistAndAddsSelectedCommittedMedia()
    {
        var audio = Asset(
            "aud_11111111111111111111111111111111",
            LocalMediaKind.Audio,
            "Voice",
            ".wav");
        var repository = new PlaylistRepository();
        var viewModel = new MediaLibraryViewModel(
            new AudioCatalog(
                new LocalMediaImportResult(LocalMediaImportStatus.InvalidPath),
                [audio]),
            new VideoCatalog(
                new LocalMediaImportResult(LocalMediaImportStatus.InvalidPath)),
            repository);
        await viewModel.InitializeAsync(TestContext.Current.CancellationToken);
        viewModel.SelectedItem = Assert.Single(viewModel.Items);
        viewModel.PlaylistName = "Stream mix";

        Assert.True(await viewModel.CreatePlaylistAsync());
        Assert.True(await viewModel.AddToPlaylistAsync());

        var playlist = Assert.Single(viewModel.Playlists);
        Assert.Equal("Stream mix", playlist.Name);
        Assert.Equal(1, playlist.ItemCount);
        Assert.Equal(audio.ReferenceId, Assert.Single(repository.Current!.Items).MediaReferenceId);
    }

    [Fact]
    public async Task RenamesReordersRemovesAndDeletesPlaylist()
    {
        var first = Asset(
            "aud_11111111111111111111111111111111",
            LocalMediaKind.Audio,
            "First",
            ".wav");
        var second = Asset(
            "vid_22222222222222222222222222222222",
            LocalMediaKind.Video,
            "Second",
            ".mp4");
        var repository = new PlaylistRepository();
        var viewModel = new MediaLibraryViewModel(
            new AudioCatalog(
                new LocalMediaImportResult(LocalMediaImportStatus.InvalidPath),
                [first]),
            new VideoCatalog(
                new LocalMediaImportResult(LocalMediaImportStatus.InvalidPath),
                [second]),
            repository);
        await viewModel.InitializeAsync(TestContext.Current.CancellationToken);
        viewModel.PlaylistName = "Original";
        Assert.True(await viewModel.CreatePlaylistAsync());
        viewModel.SelectedItem = viewModel.Items.Single(item => item.DisplayName == "First");
        Assert.True(await viewModel.AddToPlaylistAsync());
        viewModel.SelectedItem = viewModel.Items.Single(item => item.DisplayName == "Second");
        Assert.True(await viewModel.AddToPlaylistAsync());

        viewModel.EditedPlaylistName = "Renamed";
        Assert.True(await viewModel.RenamePlaylistAsync());
        var playlist = Assert.Single(viewModel.Playlists);
        Assert.Equal("Renamed", playlist.Name);
        Assert.Equal(["First", "Second"], playlist.Items.Select(item => item.DisplayName));

        viewModel.SelectedPlaylistItem = playlist.Items[1];
        Assert.True(await viewModel.MovePlaylistItemAsync(-1));
        Assert.Equal(["Second", "First"], playlist.Items.Select(item => item.DisplayName));

        viewModel.SelectedPlaylistItem = playlist.Items[0];
        Assert.True(await viewModel.RemovePlaylistItemAsync());
        Assert.Equal("First", Assert.Single(playlist.Items).DisplayName);

        Assert.True(await viewModel.DeletePlaylistAsync());
        Assert.Empty(viewModel.Playlists);
        Assert.Null(repository.Current);
    }

    [Fact]
    public async Task AssignsSelectedLibraryAndPlaylistItemsByOpaqueReference()
    {
        var audio = Asset(
            "aud_11111111111111111111111111111111",
            LocalMediaKind.Audio,
            "Voice",
            ".wav");
        var repository = new PlaylistRepository();
        var viewModel = new MediaLibraryViewModel(
            new AudioCatalog(
                new LocalMediaImportResult(LocalMediaImportStatus.InvalidPath),
                [audio]),
            new VideoCatalog(
                new LocalMediaImportResult(LocalMediaImportStatus.InvalidPath)),
            repository);
        var assigned = new List<(string ReferenceId, LocalMediaKind Kind)>();
        viewModel.ConfigureControlledMediaAssignment((referenceId, kind) =>
        {
            assigned.Add((referenceId, kind));
            return Task.FromResult(true);
        });
        await viewModel.InitializeAsync(TestContext.Current.CancellationToken);
        viewModel.SelectedItem = Assert.Single(viewModel.Items);

        Assert.True(await viewModel.AssignLibraryItemAsync());
        viewModel.PlaylistName = "Keys";
        Assert.True(await viewModel.CreatePlaylistAsync());
        Assert.True(await viewModel.AddToPlaylistAsync());
        viewModel.SelectedPlaylistItem = Assert.Single(
            viewModel.SelectedPlaylist!.Items);
        Assert.True(await viewModel.AssignPlaylistItemAsync());

        Assert.Equal(
            [
                (audio.ReferenceId, LocalMediaKind.Audio),
                (audio.ReferenceId, LocalMediaKind.Audio),
            ],
            assigned);
        Assert.Equal("✓ Voice", viewModel.AssignmentStatus);
    }

    private static LocalMediaAsset Asset(
        string id,
        LocalMediaKind kind,
        string name,
        string extension) =>
        new(
            id,
            kind,
            name,
            extension,
            4096,
            new string('a', 64),
            new DateTimeOffset(2026, 7, 30, 0, 0, 0, TimeSpan.Zero));

    private sealed class AudioCatalog(
        LocalMediaImportResult result,
        IReadOnlyList<LocalMediaAsset>? listed = null)
        : ILocalMediaCatalog
    {
        public Task<LocalMediaImportResult> ImportAudioAsync(
            string selectedFilePath,
            CancellationToken cancellationToken) =>
            Task.FromResult(result);

        public Task<LocalMediaAsset?> GetAsync(
            string referenceId,
            CancellationToken cancellationToken) =>
            Task.FromResult<LocalMediaAsset?>(null);

        public Task<IReadOnlyList<LocalMediaAsset>> ListAsync(
            CancellationToken cancellationToken) =>
            Task.FromResult(listed ?? (IReadOnlyList<LocalMediaAsset>)[]);
    }

    private sealed class VideoCatalog(
        LocalMediaImportResult result,
        IReadOnlyList<LocalMediaAsset>? listed = null)
        : ILocalVideoCatalog
    {
        public Task<LocalMediaImportResult> ImportVideoAsync(
            string selectedFilePath,
            CancellationToken cancellationToken) =>
            Task.FromResult(result);

        public Task<LocalMediaAsset?> GetAsync(
            string referenceId,
            CancellationToken cancellationToken) =>
            Task.FromResult<LocalMediaAsset?>(null);

        public Task<IReadOnlyList<LocalMediaAsset>> ListAsync(
            CancellationToken cancellationToken) =>
            Task.FromResult(listed ?? (IReadOnlyList<LocalMediaAsset>)[]);
    }

    private sealed class PlaylistRepository : ILocalMediaPlaylistRepository
    {
        internal LocalMediaPlaylist? Current { get; private set; }

        public Task<IReadOnlyList<LocalMediaPlaylist>> ListAsync(
            CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<LocalMediaPlaylist>>(
                Current is null ? [] : [Current]);

        public Task<LocalMediaPlaylist?> GetAsync(
            Guid playlistId,
            CancellationToken cancellationToken) =>
            Task.FromResult(
                Current?.PlaylistId == playlistId ? Current : null);

        public Task<LocalMediaPlaylistTransitionResult> CreateAsync(
            LocalMediaPlaylistCreateRequest request,
            CancellationToken cancellationToken)
        {
            var result = LocalMediaPlaylistTransitions.Create(request);
            Current = result.Playlist;
            return Task.FromResult(result);
        }

        public Task<LocalMediaPlaylistTransitionResult> ApplyAsync(
            Guid playlistId,
            LocalMediaPlaylistMutation mutation,
            CancellationToken cancellationToken)
        {
            if (Current?.PlaylistId != playlistId)
            {
                return Task.FromResult(
                    new LocalMediaPlaylistTransitionResult(
                        LocalMediaPlaylistTransitionStatus.PlaylistNotFound));
            }

            var result = LocalMediaPlaylistTransitions.Apply(
                Current,
                mutation,
                DateTimeOffset.UtcNow);
            Current = result.Playlist ?? Current;
            return Task.FromResult(result);
        }

        public Task<LocalMediaPlaylistDeleteStatus> DeleteAsync(
            Guid playlistId,
            long expectedRevision,
            CancellationToken cancellationToken)
        {
            if (Current?.PlaylistId != playlistId)
            {
                return Task.FromResult(LocalMediaPlaylistDeleteStatus.PlaylistNotFound);
            }

            if (Current.Revision != expectedRevision)
            {
                return Task.FromResult(LocalMediaPlaylistDeleteStatus.RevisionConflict);
            }

            Current = null;
            return Task.FromResult(LocalMediaPlaylistDeleteStatus.Deleted);
        }
    }
}
