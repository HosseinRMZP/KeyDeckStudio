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
            new VideoCatalog(new LocalMediaImportResult(LocalMediaImportStatus.Imported, video)));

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
            new VideoCatalog(new LocalMediaImportResult(LocalMediaImportStatus.TooLarge)));

        Assert.False(await viewModel.ImportAudioPathAsync(
            @"C:\fake.mp3",
            TestContext.Current.CancellationToken));
        Assert.False(await viewModel.ImportVideoPathAsync(
            @"C:\fake.mp4",
            TestContext.Current.CancellationToken));
        Assert.Empty(viewModel.Items);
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

    private sealed class AudioCatalog(LocalMediaImportResult result)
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
    }

    private sealed class VideoCatalog(LocalMediaImportResult result)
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
    }
}
