using System.Security.Cryptography;
using KeyDeckStudio.Application.AutomationPlans;
using KeyDeckStudio.Application.Media;
using KeyDeckStudio.Core.Media;
using KeyDeckStudio.Infrastructure.Media;
using KeyDeckStudio.Infrastructure.Persistence;

namespace KeyDeckStudio.IntegrationTests;

public sealed class LocalVideoCatalogTests
{
    [Fact]
    public async Task ListingRestoresValidatedImportsAndSkipsTamperedEntry()
    {
        await WithCatalogAsync(async (catalog, dataRoot) =>
        {
            var firstPath = Path.Combine(dataRoot, "first.mp4");
            var secondPath = Path.Combine(dataRoot, "second.mp4");
            await File.WriteAllBytesAsync(firstPath, ValidMp4Bytes(), TestContext.Current.CancellationToken);
            await File.WriteAllBytesAsync(secondPath, ValidMp4Bytes(), TestContext.Current.CancellationToken);
            var first = await catalog.ImportVideoAsync(firstPath, TestContext.Current.CancellationToken);
            var second = await catalog.ImportVideoAsync(secondPath, TestContext.Current.CancellationToken);
            var tampered = Path.Combine(
                dataRoot,
                "media",
                "video",
                first.Asset!.ReferenceId,
                "video.mp4");
            await File.WriteAllBytesAsync(tampered, [0x00], TestContext.Current.CancellationToken);

            var listed = await new FileSystemLocalVideoCatalog(
                    new DataPathResolver())
                .ListAsync(TestContext.Current.CancellationToken);

            var asset = Assert.Single(listed);
            Assert.Equal(second.Asset!.ReferenceId, asset.ReferenceId);
        });
    }

    [Fact]
    public async Task ValidMp4ImportsToOpaqueControlledStorage()
    {
        await WithCatalogAsync(async (catalog, dataRoot) =>
        {
            var sourcePath = Path.Combine(dataRoot, "selected.mp4");
            var bytes = ValidMp4Bytes();
            await File.WriteAllBytesAsync(sourcePath, bytes, TestContext.Current.CancellationToken);

            var imported = await catalog.ImportVideoAsync(sourcePath, TestContext.Current.CancellationToken);
            Assert.True(imported.IsImported, $"Import failed with status {imported.Status}.");
            Assert.NotNull(imported.Asset);
            await File.WriteAllBytesAsync(sourcePath, [0x00], TestContext.Current.CancellationToken);
            var restored = await catalog.GetAsync(
                imported.Asset.ReferenceId,
                TestContext.Current.CancellationToken);
            var resolved = await catalog.ResolveAsync(
                imported.Asset.ReferenceId,
                AutomationResourceKind.Video,
                TestContext.Current.CancellationToken);

            Assert.StartsWith("vid_", imported.Asset.ReferenceId, StringComparison.Ordinal);
            Assert.Equal(LocalMediaKind.Video, restored!.Kind);
            Assert.Equal(bytes.Length, restored.SizeBytes);
            Assert.Equal(
                Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant(),
                restored.Sha256);
            Assert.Equal(AutomationResourceResolutionStatus.Resolved, resolved.Status);
            Assert.EndsWith("video.mp4", resolved.LocalPath, StringComparison.OrdinalIgnoreCase);
            Assert.True(Directory.Exists(Path.Combine(
                dataRoot,
                "media",
                "video",
                imported.Asset.ReferenceId)));
        });
    }

    [Fact]
    public async Task ValidWebMIsAcceptedAndWrongSignatureIsRejected()
    {
        await WithCatalogAsync(async (catalog, dataRoot) =>
        {
            var webmPath = Path.Combine(dataRoot, "selected.webm");
            var falseMp4Path = Path.Combine(dataRoot, "false.mp4");
            await File.WriteAllBytesAsync(webmPath, ValidWebMBytes(), TestContext.Current.CancellationToken);
            await File.WriteAllBytesAsync(falseMp4Path, [1, 2, 3, 4], TestContext.Current.CancellationToken);

            var webm = await catalog.ImportVideoAsync(webmPath, TestContext.Current.CancellationToken);
            var mismatch = await catalog.ImportVideoAsync(falseMp4Path, TestContext.Current.CancellationToken);

            Assert.True(webm.IsImported);
            Assert.Equal(".webm", webm.Asset!.FileExtension);
            Assert.Equal(LocalMediaImportStatus.SignatureMismatch, mismatch.Status);
            Assert.Single(CommittedAssetDirectories(dataRoot));
        });
    }

    [Fact]
    public async Task UnsupportedAndOversizedVideoAreRejectedWithoutCommit()
    {
        await WithCatalogAsync(async (catalog, dataRoot) =>
        {
            var unsupportedPath = Path.Combine(dataRoot, "selected.mkv");
            var largePath = Path.Combine(dataRoot, "large.mp4");
            await File.WriteAllBytesAsync(unsupportedPath, ValidWebMBytes(), TestContext.Current.CancellationToken);
            await using (var source = new FileStream(largePath, FileMode.CreateNew, FileAccess.Write))
            {
                source.SetLength(FileSystemLocalVideoCatalog.MaximumVideoBytes + 1);
            }

            var unsupported = await catalog.ImportVideoAsync(
                unsupportedPath,
                TestContext.Current.CancellationToken);
            var oversized = await catalog.ImportVideoAsync(largePath, TestContext.Current.CancellationToken);

            Assert.Equal(LocalMediaImportStatus.UnsupportedFormat, unsupported.Status);
            Assert.Equal(LocalMediaImportStatus.TooLarge, oversized.Status);
            Assert.Empty(CommittedAssetDirectories(dataRoot));
        });
    }

    [Fact]
    public async Task CancellationLeavesNoPartialVideoDirectory()
    {
        await WithCatalogAsync(async (catalog, dataRoot) =>
        {
            var sourcePath = Path.Combine(dataRoot, "cancel.mp4");
            await File.WriteAllBytesAsync(sourcePath, ValidMp4Bytes(), TestContext.Current.CancellationToken);
            using var cancellation = new CancellationTokenSource();
            cancellation.Cancel();

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                catalog.ImportVideoAsync(sourcePath, cancellation.Token));

            var videoRoot = Path.Combine(dataRoot, "media", "video");
            Assert.False(Directory.Exists(videoRoot) && Directory.EnumerateFileSystemEntries(videoRoot).Any());
        });
    }

    [Fact]
    public async Task TamperedVideoFailsClosedOnReload()
    {
        await WithCatalogAsync(async (catalog, dataRoot) =>
        {
            var sourcePath = Path.Combine(dataRoot, "selected.mp4");
            await File.WriteAllBytesAsync(sourcePath, ValidMp4Bytes(), TestContext.Current.CancellationToken);
            var imported = await catalog.ImportVideoAsync(sourcePath, TestContext.Current.CancellationToken);
            var mediaPath = Path.Combine(
                dataRoot,
                "media",
                "video",
                imported.Asset!.ReferenceId,
                "video.mp4");
            await File.WriteAllBytesAsync(
                mediaPath,
                [.. ValidMp4Bytes(), 0x01],
                TestContext.Current.CancellationToken);

            await Assert.ThrowsAsync<InvalidDataException>(() =>
                catalog.GetAsync(imported.Asset.ReferenceId, TestContext.Current.CancellationToken));
            var resolution = await catalog.ResolveAsync(
                imported.Asset.ReferenceId,
                AutomationResourceKind.Video,
                TestContext.Current.CancellationToken);
            Assert.Equal(AutomationResourceResolutionStatus.Stale, resolution.Status);
        });
    }

    private static byte[] ValidMp4Bytes() =>
        [0, 0, 0, 16, (byte)'f', (byte)'t', (byte)'y', (byte)'p', (byte)'i', (byte)'s', (byte)'o', (byte)'m', 0, 0, 0, 0];

    private static byte[] ValidWebMBytes() =>
        [0x1A, 0x45, 0xDF, 0xA3, 0x87, 0x42, 0x82, 0x84, (byte)'w', (byte)'e', (byte)'b', (byte)'m'];

    private static IEnumerable<string> CommittedAssetDirectories(string dataRoot)
    {
        var videoRoot = Path.Combine(dataRoot, "media", "video");
        return Directory.Exists(videoRoot)
            ? Directory.EnumerateDirectories(videoRoot).Where(path => !Path.GetFileName(path).StartsWith('.'))
            : [];
    }

    private static async Task WithCatalogAsync(
        Func<FileSystemLocalVideoCatalog, string, Task> test)
    {
        var dataRoot = Path.Combine(AppContext.BaseDirectory, "test-data", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dataRoot);
        var original = Environment.GetEnvironmentVariable(DataPathResolver.DataRootEnvironmentVariable);
        Environment.SetEnvironmentVariable(DataPathResolver.DataRootEnvironmentVariable, dataRoot);
        try
        {
            await test(new FileSystemLocalVideoCatalog(new DataPathResolver()), dataRoot);
        }
        finally
        {
            Environment.SetEnvironmentVariable(DataPathResolver.DataRootEnvironmentVariable, original);
            Directory.Delete(dataRoot, recursive: true);
        }
    }
}
