using KeyDeckStudio.Core.Displays;
using KeyDeckStudio.Core.Windowing;
using KeyDeckStudio.Windows.Windowing;

namespace KeyDeckStudio.Windows.Tests.Windowing;

public sealed class WindowsWindowPlacementExecutorTests
{
    private static readonly DateTimeOffset CapturedAt =
        new(2026, 7, 23, 23, 30, 0, TimeSpan.Zero);
    private const string MonitorId =
        "mon_0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";
    private const string WindowToken = "wnd_0123456789abcdef0123456789abcdef";

    [Fact]
    public async Task ProductionDefaultsRejectBeforeTokenOrNativeAccess()
    {
        var registry = Registry();
        var native = new RecordingNative();
        var executor = new WindowsWindowPlacementExecutor(registry, native, isEnabled: false);

        var result = await executor.PlaceAsync(
            Request(WindowPlacementMode.WorkingArea),
            Snapshot(),
            TestContext.Current.CancellationToken);

        Assert.Equal(WindowPlacementExecutionStatus.Disabled, result.Status);
        Assert.Equal(0, native.CallCount);
        Assert.True(registry.TryResolve(WindowToken, out _));
    }

    [Fact]
    public async Task WorkingAreaMovesOnceAndConsumesToken()
    {
        var registry = Registry();
        var native = new RecordingNative();
        var executor = Enabled(registry, native);

        var first = await executor.PlaceAsync(
            Request(WindowPlacementMode.WorkingArea),
            Snapshot(),
            TestContext.Current.CancellationToken);
        var retry = await executor.PlaceAsync(
            Request(WindowPlacementMode.WorkingArea),
            Snapshot(),
            TestContext.Current.CancellationToken);

        Assert.Equal(WindowPlacementExecutionStatus.Placed, first.Status);
        Assert.Equal(WindowPlacementExecutionStatus.WindowTokenExpired, retry.Status);
        Assert.Equal(["IsWindow", "SetBounds"], native.Calls);
        Assert.Equal(new DisplayRectangle(0, 0, 1920, 1040), native.LastBounds);
    }

    [Fact]
    public async Task MaximizationRunsOnlyAfterSuccessfulMovement()
    {
        var native = new RecordingNative();
        var executor = Enabled(Registry(), native);

        var result = await executor.PlaceAsync(
            Request(WindowPlacementMode.Maximized),
            Snapshot(),
            TestContext.Current.CancellationToken);

        Assert.Equal(WindowPlacementExecutionStatus.Placed, result.Status);
        Assert.Equal(["IsWindow", "SetBounds", "Maximize"], native.Calls);
    }

    [Theory]
    [InlineData(false, true, true, WindowPlacementExecutionStatus.WindowUnavailable)]
    [InlineData(true, false, true, WindowPlacementExecutionStatus.NativeMoveFailed)]
    [InlineData(true, true, false, WindowPlacementExecutionStatus.NativeMaximizeFailed)]
    public async Task NativeFailuresMapToClosedResults(
        bool windowExists,
        bool moveSucceeds,
        bool maximizeSucceeds,
        WindowPlacementExecutionStatus expected)
    {
        var native = new RecordingNative(windowExists, moveSucceeds, maximizeSucceeds);
        var executor = Enabled(Registry(), native);

        var result = await executor.PlaceAsync(
            Request(WindowPlacementMode.Maximized),
            Snapshot(),
            TestContext.Current.CancellationToken);

        Assert.Equal(expected, result.Status);
    }

    [Fact]
    public async Task StaleTopologyFailsBeforeConsumingToken()
    {
        var registry = Registry();
        var native = new RecordingNative();
        var executor = Enabled(registry, native);
        var changed = new DisplayMonitorSnapshot(
            1,
            Snapshot().Monitors,
            CapturedAt.AddMilliseconds(1));

        var result = await executor.PlaceAsync(
            Request(WindowPlacementMode.WorkingArea),
            changed,
            TestContext.Current.CancellationToken);

        Assert.Equal(WindowPlacementExecutionStatus.MonitorSnapshotChanged, result.Status);
        Assert.Equal(0, native.CallCount);
        Assert.True(registry.TryResolve(WindowToken, out _));
    }

    [Fact]
    public async Task CancellationBeforeNativeAttemptPreservesToken()
    {
        var registry = Registry();
        var native = new RecordingNative();
        var executor = Enabled(registry, native);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAsync<OperationCanceledException>(() =>
            executor.PlaceAsync(
                Request(WindowPlacementMode.WorkingArea),
                Snapshot(),
                cancellation.Token));

        Assert.Equal(0, native.CallCount);
        Assert.True(registry.TryResolve(WindowToken, out _));
    }

    private static WindowsWindowPlacementExecutor Enabled(
        EphemeralWindowHandleRegistry registry,
        IWindowsWindowPlacementNative native) =>
        new(registry, native, isEnabled: true);

    private static EphemeralWindowHandleRegistry Registry()
    {
        var registry = new EphemeralWindowHandleRegistry();
        registry.Replace(WindowToken, new nint(123));
        return registry;
    }

    private static WindowPlacementRequest Request(WindowPlacementMode mode) => new(
        Guid.Parse("9ce70ee6-41b7-4b40-93d5-b8271d823787"),
        WindowToken,
        new DisplayMonitorTarget(1, MonitorId, MissingMonitorBehavior.StopPlan),
        CapturedAt,
        mode);

    private static DisplayMonitorSnapshot Snapshot() => new(
        1,
        [
            new DisplayMonitorDescriptor(
                1,
                MonitorId,
                @"\\.\DISPLAY1",
                "Primary display",
                new DisplayRectangle(0, 0, 1920, 1080),
                new DisplayRectangle(0, 0, 1920, 1040),
                96,
                96,
                true),
        ],
        CapturedAt);

    private sealed class RecordingNative(
        bool windowExists = true,
        bool moveSucceeds = true,
        bool maximizeSucceeds = true) : IWindowsWindowPlacementNative
    {
        internal List<string> Calls { get; } = [];

        internal int CallCount => Calls.Count;

        internal DisplayRectangle? LastBounds { get; private set; }

        public bool IsWindow(nint window)
        {
            Calls.Add("IsWindow");
            return windowExists;
        }

        public bool SetBounds(nint window, DisplayRectangle bounds)
        {
            Calls.Add("SetBounds");
            LastBounds = bounds;
            return moveSucceeds;
        }

        public bool Maximize(nint window)
        {
            Calls.Add("Maximize");
            return maximizeSucceeds;
        }
    }
}
