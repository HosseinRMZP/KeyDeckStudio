using KeyDeckStudio.Application.Media;
using KeyDeckStudio.Core.Media;

namespace KeyDeckStudio.Application.Tests;

public sealed class LocalMediaPreviewCoordinatorTests
{
    [Fact]
    public async Task ReadyResolutionBecomesAuthoritativeWithoutStartingPlayback()
    {
        var asset = Asset("aud_11111111111111111111111111111111", LocalMediaKind.Audio, ".wav");
        using var coordinator = new LocalMediaPreviewCoordinator(new StubSource((_, _, _) =>
            Task.FromResult(new LocalMediaPreviewResolution(
                LocalMediaPreviewResolutionStatus.Ready,
                LocalMediaKind.Audio,
                asset,
                @"C:\controlled\audio.wav"))));

        var result = await coordinator.PrepareAsync(
            asset.ReferenceId,
            LocalMediaKind.Audio,
            TestContext.Current.CancellationToken);

        Assert.Equal(LocalMediaPreviewPreparationStatus.Ready, result.Status);
        Assert.Equal(LocalMediaPreviewState.Ready, coordinator.Current.State);
        Assert.Equal(result.SessionId, coordinator.Current.SessionId);
        Assert.Equal(asset, coordinator.Current.Asset);
    }

    [Fact]
    public async Task NewPreparationCancelsAndSupersedesOlderRequest()
    {
        var firstStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var firstCanceled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var secondAsset = Asset("vid_22222222222222222222222222222222", LocalMediaKind.Video, ".mp4");
        var source = new StubSource(async (referenceId, kind, token) =>
        {
            if (referenceId.StartsWith("aud_", StringComparison.Ordinal))
            {
                firstStarted.SetResult();
                try
                {
                    await Task.Delay(Timeout.InfiniteTimeSpan, token);
                }
                catch (OperationCanceledException)
                {
                    firstCanceled.SetResult();
                    throw;
                }
            }

            return new LocalMediaPreviewResolution(
                LocalMediaPreviewResolutionStatus.Ready,
                kind,
                secondAsset,
                @"C:\controlled\video.mp4");
        });
        using var coordinator = new LocalMediaPreviewCoordinator(source);

        var first = coordinator.PrepareAsync(
            "aud_11111111111111111111111111111111",
            LocalMediaKind.Audio,
            TestContext.Current.CancellationToken);
        await firstStarted.Task.WaitAsync(TestContext.Current.CancellationToken);
        var second = await coordinator.PrepareAsync(
            secondAsset.ReferenceId,
            LocalMediaKind.Video,
            TestContext.Current.CancellationToken);
        var firstResult = await first;
        await firstCanceled.Task.WaitAsync(TestContext.Current.CancellationToken);

        Assert.Equal(LocalMediaPreviewPreparationStatus.Superseded, firstResult.Status);
        Assert.Equal(LocalMediaPreviewPreparationStatus.Ready, second.Status);
        Assert.Equal(second.SessionId, coordinator.Current.SessionId);
        Assert.Equal(LocalMediaKind.Video, coordinator.Current.Kind);
    }

    [Fact]
    public async Task StopCancelsPreparationAndClearsCurrentState()
    {
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var coordinator = new LocalMediaPreviewCoordinator(new StubSource(async (_, kind, token) =>
        {
            started.SetResult();
            await Task.Delay(Timeout.InfiniteTimeSpan, token);
            return new LocalMediaPreviewResolution(LocalMediaPreviewResolutionStatus.NotFound, kind);
        }));
        var pending = coordinator.PrepareAsync(
            "aud_11111111111111111111111111111111",
            LocalMediaKind.Audio,
            TestContext.Current.CancellationToken);
        await started.Task.WaitAsync(TestContext.Current.CancellationToken);

        coordinator.Stop();
        var result = await pending;

        Assert.Equal(LocalMediaPreviewPreparationStatus.Superseded, result.Status);
        Assert.Equal(LocalMediaPreviewState.None, coordinator.Current.State);
    }

    [Fact]
    public async Task MalformedReadyResolutionFailsClosedAsStale()
    {
        using var coordinator = new LocalMediaPreviewCoordinator(new StubSource((_, _, _) =>
            Task.FromResult(new LocalMediaPreviewResolution(
                LocalMediaPreviewResolutionStatus.Ready,
                LocalMediaKind.Video))));

        var result = await coordinator.PrepareAsync(
            "aud_11111111111111111111111111111111",
            LocalMediaKind.Audio,
            TestContext.Current.CancellationToken);

        Assert.Equal(LocalMediaPreviewPreparationStatus.Stale, result.Status);
        Assert.Equal(LocalMediaPreviewState.Unavailable, coordinator.Current.State);
        Assert.Null(coordinator.Current.ControlledLocalPath);
    }

    [Fact]
    public async Task CallerCancellationClearsCurrentStateAndPropagates()
    {
        using var caller = new CancellationTokenSource();
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var coordinator = new LocalMediaPreviewCoordinator(new StubSource(async (_, kind, token) =>
        {
            started.SetResult();
            await Task.Delay(Timeout.InfiniteTimeSpan, token);
            return new LocalMediaPreviewResolution(LocalMediaPreviewResolutionStatus.NotFound, kind);
        }));
        var pending = coordinator.PrepareAsync(
            "aud_11111111111111111111111111111111",
            LocalMediaKind.Audio,
            caller.Token);
        await started.Task.WaitAsync(TestContext.Current.CancellationToken);

        caller.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending);
        Assert.Equal(LocalMediaPreviewState.None, coordinator.Current.State);
    }

    private static LocalMediaAsset Asset(string id, LocalMediaKind kind, string extension) =>
        new(id, kind, "test", extension, 16, new string('a', 64), DateTimeOffset.UtcNow);

    private sealed class StubSource(
        Func<string, LocalMediaKind, CancellationToken, Task<LocalMediaPreviewResolution>> resolve)
        : ILocalMediaPreviewSource
    {
        public Task<LocalMediaPreviewResolution> ResolveAsync(
            string referenceId,
            LocalMediaKind expectedKind,
            CancellationToken cancellationToken) => resolve(referenceId, expectedKind, cancellationToken);
    }
}
