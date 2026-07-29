using System.Security.Cryptography;
using KeyDeckStudio.Application.AutomationPlans;
using KeyDeckStudio.Application.Media;
using KeyDeckStudio.Core.Actions;
using KeyDeckStudio.Core.AutomationPlans;
using KeyDeckStudio.Infrastructure.Media;
using KeyDeckStudio.Infrastructure.Persistence;

namespace KeyDeckStudio.IntegrationTests;

public sealed class LocalAudioCatalogTests
{
    [Fact]
    public async Task ListingRestoresValidatedImportsAndSkipsTamperedEntry()
    {
        await WithCatalogAsync(async (catalog, dataRoot) =>
        {
            var firstPath = Path.Combine(dataRoot, "first.wav");
            var secondPath = Path.Combine(dataRoot, "second.wav");
            await File.WriteAllBytesAsync(firstPath, ValidWavBytes(), TestContext.Current.CancellationToken);
            await File.WriteAllBytesAsync(secondPath, ValidWavBytes(), TestContext.Current.CancellationToken);
            var first = await catalog.ImportAudioAsync(firstPath, TestContext.Current.CancellationToken);
            var second = await catalog.ImportAudioAsync(secondPath, TestContext.Current.CancellationToken);
            var tampered = Path.Combine(
                dataRoot,
                "media",
                "audio",
                first.Asset!.ReferenceId,
                "audio.wav");
            await File.WriteAllBytesAsync(tampered, [0x00], TestContext.Current.CancellationToken);

            var listed = await new FileSystemLocalMediaCatalog(
                    new DataPathResolver())
                .ListAsync(TestContext.Current.CancellationToken);

            var asset = Assert.Single(listed);
            Assert.Equal(second.Asset!.ReferenceId, asset.ReferenceId);
        });
    }

    [Fact]
    public async Task ValidWavImportsToOpaqueControlledStorageAndResolves()
    {
        await WithCatalogAsync(async (catalog, dataRoot) =>
        {
            var sourcePath = Path.Combine(dataRoot, "selected.wav");
            var bytes = ValidWavBytes();
            await File.WriteAllBytesAsync(sourcePath, bytes, TestContext.Current.CancellationToken);

            var imported = await catalog.ImportAudioAsync(sourcePath, TestContext.Current.CancellationToken);
            await File.WriteAllBytesAsync(sourcePath, [0x00], TestContext.Current.CancellationToken);
            var restored = await catalog.GetAsync(
                imported.Asset!.ReferenceId,
                TestContext.Current.CancellationToken);
            var resolved = await catalog.ResolveAsync(
                imported.Asset.ReferenceId,
                AutomationResourceKind.Audio,
                TestContext.Current.CancellationToken);

            Assert.True(imported.IsImported);
            Assert.StartsWith("aud_", imported.Asset.ReferenceId, StringComparison.Ordinal);
            Assert.Equal(36, imported.Asset.ReferenceId.Length);
            Assert.Equal(bytes.Length, restored!.SizeBytes);
            Assert.Equal(
                Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant(),
                restored.Sha256);
            Assert.Equal(AutomationResourceResolutionStatus.Resolved, resolved.Status);
            Assert.StartsWith(
                Path.Combine(dataRoot, "media", "audio"),
                resolved.LocalPath,
                StringComparison.OrdinalIgnoreCase);
            Assert.NotEqual(sourcePath, resolved.LocalPath);
        });
    }

    [Fact]
    public async Task SignatureMismatchAndUnsupportedExtensionAreRejectedWithoutCommittedAsset()
    {
        await WithCatalogAsync(async (catalog, dataRoot) =>
        {
            var falseWav = Path.Combine(dataRoot, "false.wav");
            var unsupported = Path.Combine(dataRoot, "audio.ogg");
            await File.WriteAllBytesAsync(falseWav, [1, 2, 3, 4], TestContext.Current.CancellationToken);
            await File.WriteAllBytesAsync(unsupported, ValidWavBytes(), TestContext.Current.CancellationToken);

            var mismatch = await catalog.ImportAudioAsync(falseWav, TestContext.Current.CancellationToken);
            var unsupportedResult = await catalog.ImportAudioAsync(
                unsupported,
                TestContext.Current.CancellationToken);

            Assert.Equal(LocalMediaImportStatus.SignatureMismatch, mismatch.Status);
            Assert.Equal(LocalMediaImportStatus.UnsupportedFormat, unsupportedResult.Status);
            Assert.Empty(CommittedAssetDirectories(dataRoot));
        });
    }

    [Fact]
    public async Task OversizedAudioIsRejectedBeforeCopy()
    {
        await WithCatalogAsync(async (catalog, dataRoot) =>
        {
            var sourcePath = Path.Combine(dataRoot, "large.wav");
            await using (var source = new FileStream(sourcePath, FileMode.CreateNew, FileAccess.Write))
            {
                source.SetLength(FileSystemLocalMediaCatalog.MaximumAudioBytes + 1);
            }

            var result = await catalog.ImportAudioAsync(sourcePath, TestContext.Current.CancellationToken);

            Assert.Equal(LocalMediaImportStatus.TooLarge, result.Status);
            Assert.Empty(CommittedAssetDirectories(dataRoot));
        });
    }

    [Fact]
    public async Task CancellationDoesNotLeavePartialDirectory()
    {
        await WithCatalogAsync(async (catalog, dataRoot) =>
        {
            var sourcePath = Path.Combine(dataRoot, "cancel.wav");
            await File.WriteAllBytesAsync(sourcePath, ValidWavBytes(), TestContext.Current.CancellationToken);
            using var cancellation = new CancellationTokenSource();
            cancellation.Cancel();

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                catalog.ImportAudioAsync(sourcePath, cancellation.Token));

            var audioRoot = Path.Combine(dataRoot, "media", "audio");
            Assert.False(Directory.Exists(audioRoot) && Directory.EnumerateFileSystemEntries(audioRoot).Any());
        });
    }

    [Fact]
    public async Task TamperedImportedBytesResolveAsStaleAndWrongKindAsMismatch()
    {
        await WithCatalogAsync(async (catalog, dataRoot) =>
        {
            var sourcePath = Path.Combine(dataRoot, "selected.wav");
            await File.WriteAllBytesAsync(sourcePath, ValidWavBytes(), TestContext.Current.CancellationToken);
            var imported = await catalog.ImportAudioAsync(sourcePath, TestContext.Current.CancellationToken);
            var firstResolution = await catalog.ResolveAsync(
                imported.Asset!.ReferenceId,
                AutomationResourceKind.Audio,
                TestContext.Current.CancellationToken);
            await File.WriteAllBytesAsync(
                firstResolution.LocalPath!,
                [.. ValidWavBytes(), 0x01],
                TestContext.Current.CancellationToken);

            var stale = await catalog.ResolveAsync(
                imported.Asset.ReferenceId,
                AutomationResourceKind.Audio,
                TestContext.Current.CancellationToken);
            var mismatch = await catalog.ResolveAsync(
                imported.Asset.ReferenceId,
                AutomationResourceKind.Application,
                TestContext.Current.CancellationToken);

            Assert.Equal(AutomationResourceResolutionStatus.Stale, stale.Status);
            Assert.Equal(AutomationResourceResolutionStatus.TypeMismatch, mismatch.Status);
        });
    }

    [Fact]
    public async Task ImportedAudioCompilesThroughOpaqueReferenceWithoutExecution()
    {
        await WithCatalogAsync(async (catalog, dataRoot) =>
        {
            var sourcePath = Path.Combine(dataRoot, "selected.wav");
            await File.WriteAllBytesAsync(sourcePath, ValidWavBytes(), TestContext.Current.CancellationToken);
            var imported = await catalog.ImportAudioAsync(sourcePath, TestContext.Current.CancellationToken);
            var plan = AudioPlan(imported.Asset!.ReferenceId);

            var compiled = await ApprovedAutomationPlanCompiler.CompileAsync(
                plan,
                Guid.NewGuid(),
                catalog,
                TestContext.Current.CancellationToken);

            Assert.True(compiled.IsCompiled);
            var action = Assert.IsType<PlayAudioAction>(compiled.Binding!.Action);
            Assert.StartsWith(
                Path.Combine(dataRoot, "media", "audio"),
                action.FilePath,
                StringComparison.OrdinalIgnoreCase);
        });
    }

    private static ApprovedAutomationPlan AudioPlan(string referenceId) => new(
        Guid.NewGuid(),
        Guid.NewGuid(),
        new ApprovedAutomationPlanTrigger(
            AutomationPlanTriggerKind.Press,
            "kbd_test",
            0x4F,
            0x61,
            false),
        [
            new ApprovedAutomationPlanStep(
                Guid.NewGuid(),
                AutomationPlanActionType.PlayAudio,
                AutomationPlanRunMode.Sequential,
                10_000,
                [],
                null,
                null,
                referenceId),
        ],
        AutomationExecutionPolicy.IgnoreWhileRunningAndStopOnFailure,
        [AutomationPermissionRequirement.ReadLocalAudio],
        [AutomationPlanWarning.ForegroundKeyNotSuppressed],
        new DateTimeOffset(2026, 7, 23, 15, 0, 0, TimeSpan.Zero));

    private static byte[] ValidWavBytes() =>
        [
            (byte)'R', (byte)'I', (byte)'F', (byte)'F',
            4, 0, 0, 0,
            (byte)'W', (byte)'A', (byte)'V', (byte)'E',
            0, 0, 0, 0,
        ];

    private static IEnumerable<string> CommittedAssetDirectories(string dataRoot)
    {
        var audioRoot = Path.Combine(dataRoot, "media", "audio");
        return Directory.Exists(audioRoot)
            ? Directory.EnumerateDirectories(audioRoot).Where(path => !Path.GetFileName(path).StartsWith('.'))
            : [];
    }

    private static async Task WithCatalogAsync(
        Func<FileSystemLocalMediaCatalog, string, Task> test)
    {
        var dataRoot = Path.Combine(AppContext.BaseDirectory, "test-data", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dataRoot);
        var original = Environment.GetEnvironmentVariable(DataPathResolver.DataRootEnvironmentVariable);
        Environment.SetEnvironmentVariable(DataPathResolver.DataRootEnvironmentVariable, dataRoot);
        try
        {
            await test(
                new FileSystemLocalMediaCatalog(new DataPathResolver()),
                dataRoot);
        }
        finally
        {
            Environment.SetEnvironmentVariable(DataPathResolver.DataRootEnvironmentVariable, original);
            Directory.Delete(dataRoot, recursive: true);
        }
    }
}
