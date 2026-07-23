using KeyDeckStudio.Application.Media;
using KeyDeckStudio.Core.Media;
using KeyDeckStudio.Infrastructure.Media;
using KeyDeckStudio.Infrastructure.Persistence;

namespace KeyDeckStudio.IntegrationTests;

public sealed class LocalMediaPreviewSourceTests
{
    [Fact]
    public async Task ImportedAudioAndVideoResolveOnlyFromControlledStorage()
    {
        await WithSourceAsync(async (audio, video, source, dataRoot) =>
        {
            var audioPath = Path.Combine(dataRoot, "selected.wav");
            var videoPath = Path.Combine(dataRoot, "selected.mp4");
            await File.WriteAllBytesAsync(audioPath, ValidWavBytes(), TestContext.Current.CancellationToken);
            await File.WriteAllBytesAsync(videoPath, ValidMp4Bytes(), TestContext.Current.CancellationToken);
            var importedAudio = await audio.ImportAudioAsync(audioPath, TestContext.Current.CancellationToken);
            var importedVideo = await video.ImportVideoAsync(videoPath, TestContext.Current.CancellationToken);

            var audioPreview = await source.ResolveAsync(
                importedAudio.Asset!.ReferenceId,
                LocalMediaKind.Audio,
                TestContext.Current.CancellationToken);
            var videoPreview = await source.ResolveAsync(
                importedVideo.Asset!.ReferenceId,
                LocalMediaKind.Video,
                TestContext.Current.CancellationToken);

            Assert.Equal(LocalMediaPreviewResolutionStatus.Ready, audioPreview.Status);
            Assert.Equal(LocalMediaPreviewResolutionStatus.Ready, videoPreview.Status);
            Assert.StartsWith(
                Path.Combine(dataRoot, "media", "audio"),
                audioPreview.ControlledLocalPath,
                StringComparison.OrdinalIgnoreCase);
            Assert.StartsWith(
                Path.Combine(dataRoot, "media", "video"),
                videoPreview.ControlledLocalPath,
                StringComparison.OrdinalIgnoreCase);
            Assert.NotEqual(audioPath, audioPreview.ControlledLocalPath);
            Assert.NotEqual(videoPath, videoPreview.ControlledLocalPath);
        });
    }

    [Fact]
    public async Task WrongKindAndMalformedReferenceFailClosed()
    {
        await WithSourceAsync(async (audio, _, source, dataRoot) =>
        {
            var audioPath = Path.Combine(dataRoot, "selected.wav");
            await File.WriteAllBytesAsync(audioPath, ValidWavBytes(), TestContext.Current.CancellationToken);
            var imported = await audio.ImportAudioAsync(audioPath, TestContext.Current.CancellationToken);

            var mismatch = await source.ResolveAsync(
                imported.Asset!.ReferenceId,
                LocalMediaKind.Video,
                TestContext.Current.CancellationToken);
            var missing = await source.ResolveAsync(
                "aud_not-an-opaque-reference",
                LocalMediaKind.Audio,
                TestContext.Current.CancellationToken);

            Assert.Equal(LocalMediaPreviewResolutionStatus.TypeMismatch, mismatch.Status);
            Assert.Equal(LocalMediaKind.Audio, mismatch.Kind);
            Assert.Equal(LocalMediaPreviewResolutionStatus.NotFound, missing.Status);
            Assert.Null(missing.ControlledLocalPath);
        });
    }

    [Fact]
    public async Task TamperedImportedMediaResolvesAsStale()
    {
        await WithSourceAsync(async (audio, _, source, dataRoot) =>
        {
            var audioPath = Path.Combine(dataRoot, "selected.wav");
            await File.WriteAllBytesAsync(audioPath, ValidWavBytes(), TestContext.Current.CancellationToken);
            var imported = await audio.ImportAudioAsync(audioPath, TestContext.Current.CancellationToken);
            var controlledPath = Path.Combine(
                dataRoot,
                "media",
                "audio",
                imported.Asset!.ReferenceId,
                "audio.wav");
            await File.WriteAllBytesAsync(
                controlledPath,
                [.. ValidWavBytes(), 0x01],
                TestContext.Current.CancellationToken);

            var result = await source.ResolveAsync(
                imported.Asset.ReferenceId,
                LocalMediaKind.Audio,
                TestContext.Current.CancellationToken);

            Assert.Equal(LocalMediaPreviewResolutionStatus.Stale, result.Status);
            Assert.Null(result.ControlledLocalPath);
        });
    }

    private static byte[] ValidWavBytes() =>
        [(byte)'R', (byte)'I', (byte)'F', (byte)'F', 4, 0, 0, 0, (byte)'W', (byte)'A', (byte)'V', (byte)'E', 0, 0, 0, 0];

    private static byte[] ValidMp4Bytes() =>
        [0, 0, 0, 16, (byte)'f', (byte)'t', (byte)'y', (byte)'p', (byte)'i', (byte)'s', (byte)'o', (byte)'m', 0, 0, 0, 0];

    private static async Task WithSourceAsync(
        Func<FileSystemLocalMediaCatalog, FileSystemLocalVideoCatalog, FileSystemLocalMediaPreviewSource, string, Task> test)
    {
        var dataRoot = Path.Combine(AppContext.BaseDirectory, "test-data", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dataRoot);
        var original = Environment.GetEnvironmentVariable(DataPathResolver.DataRootEnvironmentVariable);
        Environment.SetEnvironmentVariable(DataPathResolver.DataRootEnvironmentVariable, dataRoot);
        try
        {
            var resolver = new DataPathResolver();
            var audio = new FileSystemLocalMediaCatalog(resolver);
            var video = new FileSystemLocalVideoCatalog(resolver);
            await test(audio, video, new FileSystemLocalMediaPreviewSource(audio, video, resolver), dataRoot);
        }
        finally
        {
            Environment.SetEnvironmentVariable(DataPathResolver.DataRootEnvironmentVariable, original);
            Directory.Delete(dataRoot, recursive: true);
        }
    }
}
