using KeyDeckStudio.Application.Displays;
using KeyDeckStudio.Application.Windowing;
using KeyDeckStudio.Core.Displays;
using KeyDeckStudio.Core.Windowing;

namespace KeyDeckStudio.Application.Tests;

public sealed class MultiMonitorBrowserStepCoordinatorTests
{
    private static readonly DateTimeOffset ReviewedAt =
        new(2026, 7, 24, 0, 0, 0, TimeSpan.Zero);
    private const string MonitorId =
        "mon_0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";
    private const string WindowToken = "wnd_0123456789abcdef0123456789abcdef";

    [Fact]
    public async Task ProductionConstructorStopsBeforeEveryPort()
    {
        var ports = new Ports(Snapshot(ReviewedAt), Snapshot(ReviewedAt.AddSeconds(1)));
        var coordinator = new MultiMonitorBrowserStepCoordinator(
            ports.Monitors,
            ports.Browser,
            ports.Windows,
            ports.Placement);

        var result = await coordinator.ExecuteAsync(Request(), CancellationToken.None);

        Assert.Equal(MultiMonitorBrowserStepExecutionStatus.Disabled, result.Status);
        Assert.Equal(0, ports.TotalCalls);
    }

    [Fact]
    public async Task ExactStepCompletesWithFreshCaptureTime()
    {
        var ports = new Ports(
            Snapshot(ReviewedAt.AddSeconds(1)),
            Snapshot(ReviewedAt.AddSeconds(2)));
        var coordinator = ports.EnabledCoordinator();

        var result = await coordinator.ExecuteAsync(Request(), CancellationToken.None);

        Assert.Equal(MultiMonitorBrowserStepExecutionStatus.Completed, result.Status);
        Assert.Equal(2, ports.Monitors.Calls);
        Assert.Equal("https://example.com/", ports.Browser.LastRequest!.Destination);
        Assert.Equal(WindowPlacementMode.Maximized, ports.Placement.LastRequest!.Mode);
        Assert.Equal(
            ReviewedAt.AddSeconds(2),
            ports.Placement.LastRequest.ExpectedSnapshotCapturedAtUtc);
    }

    [Fact]
    public async Task ChangedTopologyBeforeLaunchStopsEveryLaterPort()
    {
        var ports = new Ports(Snapshot(ReviewedAt.AddSeconds(1), width: 1600));

        var result = await ports.EnabledCoordinator()
            .ExecuteAsync(Request(), CancellationToken.None);

        Assert.Equal(MultiMonitorBrowserStepExecutionStatus.TopologyChanged, result.Status);
        Assert.Equal(0, ports.Browser.Calls);
        Assert.Equal(0, ports.Windows.Calls);
        Assert.Equal(0, ports.Placement.Calls);
    }

    [Fact]
    public async Task ChangedTopologyAfterDiscoveryStopsPlacement()
    {
        var ports = new Ports(
            Snapshot(ReviewedAt.AddSeconds(1)),
            Snapshot(ReviewedAt.AddSeconds(2), width: 1600));

        var result = await ports.EnabledCoordinator()
            .ExecuteAsync(Request(), CancellationToken.None);

        Assert.Equal(MultiMonitorBrowserStepExecutionStatus.TopologyChanged, result.Status);
        Assert.Equal(1, ports.Browser.Calls);
        Assert.Equal(1, ports.Windows.Calls);
        Assert.Equal(0, ports.Placement.Calls);
    }

    [Fact]
    public async Task BrowserFailureStopsDiscoveryAndPlacement()
    {
        var ports = new Ports(Snapshot(ReviewedAt.AddSeconds(1)))
        {
            BrowserStatus = BrowserWindowLaunchStatus.ApplicationNotFound,
        };

        var result = await ports.EnabledCoordinator()
            .ExecuteAsync(Request(), CancellationToken.None);

        Assert.Equal(MultiMonitorBrowserStepExecutionStatus.BrowserLaunchFailed, result.Status);
        Assert.Equal(BrowserWindowLaunchStatus.ApplicationNotFound, result.BrowserLaunchStatus);
        Assert.Equal(0, ports.Windows.Calls);
        Assert.Equal(0, ports.Placement.Calls);
    }

    [Theory]
    [InlineData(TopLevelWindowSelectionStatus.NotFound)]
    [InlineData(TopLevelWindowSelectionStatus.Ambiguous)]
    public async Task WindowSelectionFailureStopsPlacement(
        TopLevelWindowSelectionStatus status)
    {
        var ports = new Ports(Snapshot(ReviewedAt.AddSeconds(1)))
        {
            WindowStatus = status,
        };

        var result = await ports.EnabledCoordinator()
            .ExecuteAsync(Request(), CancellationToken.None);

        Assert.Equal(
            status == TopLevelWindowSelectionStatus.Ambiguous
                ? MultiMonitorBrowserStepExecutionStatus.WindowAmbiguous
                : MultiMonitorBrowserStepExecutionStatus.WindowNotFound,
            result.Status);
        Assert.Equal(0, ports.Placement.Calls);
    }

    [Fact]
    public async Task PlacementFailureIsClosed()
    {
        var ports = new Ports(
            Snapshot(ReviewedAt.AddSeconds(1)),
            Snapshot(ReviewedAt.AddSeconds(2)))
        {
            PlacementStatus = WindowPlacementExecutionStatus.WindowUnavailable,
        };

        var result = await ports.EnabledCoordinator()
            .ExecuteAsync(Request(), CancellationToken.None);

        Assert.Equal(MultiMonitorBrowserStepExecutionStatus.PlacementFailed, result.Status);
        Assert.Equal(WindowPlacementExecutionStatus.WindowUnavailable, result.PlacementStatus);
    }

    [Fact]
    public void RequestRejectsUnboundedTimeoutAndCustomPlacement()
    {
        var valid = Request();
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new MultiMonitorBrowserStepExecutionRequest(
                valid.Plan,
                valid.ReviewedSnapshot,
                valid.StepId,
                valid.ApplicationReferenceId,
                valid.LaunchOperationId,
                valid.PlacementOperationId,
                30_001,
                valid.WindowDiscoveryTimeoutMilliseconds,
                valid.PlacementMode));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new MultiMonitorBrowserStepExecutionRequest(
                valid.Plan,
                valid.ReviewedSnapshot,
                valid.StepId,
                valid.ApplicationReferenceId,
                valid.LaunchOperationId,
                valid.PlacementOperationId,
                valid.LaunchTimeoutMilliseconds,
                valid.WindowDiscoveryTimeoutMilliseconds,
                WindowPlacementMode.CustomBounds));
    }

    private static MultiMonitorBrowserStepExecutionRequest Request()
    {
        var stepId = Guid.Parse("c03f8f50-8d14-4e75-bc99-f98e72522a8c");
        var plan = new MultiMonitorBrowserPlan(
            Guid.Parse("0df6b01a-f430-48c0-a4cc-4ac983303d9f"),
            [
                new MultiMonitorBrowserStep(
                    stepId,
                    new DisplayMonitorTarget(1, MonitorId, MissingMonitorBehavior.StopPlan),
                    "https://example.com"),
            ],
            MultiMonitorBrowserExecutionPolicy.Sequential,
            ReviewedAt);
        return new MultiMonitorBrowserStepExecutionRequest(
            plan,
            Snapshot(ReviewedAt),
            stepId,
            "browser-resource-1",
            Guid.NewGuid(),
            Guid.NewGuid(),
            5_000,
            5_000,
            WindowPlacementMode.Maximized);
    }

    private static DisplayMonitorSnapshot Snapshot(
        DateTimeOffset capturedAt,
        int width = 1920) => new(
        1,
        [
            new DisplayMonitorDescriptor(
                1,
                MonitorId,
                @"\\.\DISPLAY1",
                "Primary display",
                new DisplayRectangle(0, 0, width, 1080),
                new DisplayRectangle(0, 0, width, 1040),
                96,
                96,
                true),
        ],
        capturedAt);

    private sealed class Ports
    {
        internal Ports(params DisplayMonitorSnapshot[] snapshots)
        {
            Monitors = new FakeMonitorDiscovery(snapshots);
            Browser = new FakeBrowserLauncher(this);
            Windows = new FakeWindowDiscovery(this);
            Placement = new FakePlacement(this);
        }

        internal FakeMonitorDiscovery Monitors { get; }
        internal FakeBrowserLauncher Browser { get; }
        internal FakeWindowDiscovery Windows { get; }
        internal FakePlacement Placement { get; }
        internal BrowserWindowLaunchStatus BrowserStatus { get; set; } =
            BrowserWindowLaunchStatus.Launched;
        internal TopLevelWindowSelectionStatus WindowStatus { get; set; } =
            TopLevelWindowSelectionStatus.Found;
        internal WindowPlacementExecutionStatus PlacementStatus { get; set; } =
            WindowPlacementExecutionStatus.Placed;
        internal int TotalCalls => Monitors.Calls + Browser.Calls + Windows.Calls + Placement.Calls;

        internal MultiMonitorBrowserStepCoordinator EnabledCoordinator() => new(
            Monitors,
            Browser,
            Windows,
            Placement,
            true);
    }

    private sealed class FakeMonitorDiscovery(IEnumerable<DisplayMonitorSnapshot> snapshots)
        : IDisplayMonitorDiscovery
    {
        private readonly Queue<DisplayMonitorSnapshot> snapshots = new(snapshots);
        internal int Calls { get; private set; }

        public Task<DisplayMonitorSnapshot> CaptureAsync(CancellationToken cancellationToken)
        {
            Calls++;
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(snapshots.Count > 1 ? snapshots.Dequeue() : snapshots.Peek());
        }
    }

    private sealed class FakeBrowserLauncher(Ports owner) : IBrowserWindowLauncher
    {
        internal int Calls { get; private set; }
        internal BrowserWindowLaunchRequest? LastRequest { get; private set; }

        public Task<BrowserWindowLaunchResult> LaunchAsync(
            BrowserWindowLaunchRequest request,
            CancellationToken cancellationToken)
        {
            Calls++;
            LastRequest = request;
            if (owner.BrowserStatus != BrowserWindowLaunchStatus.Launched)
            {
                return Task.FromResult(BrowserWindowLaunchResult.Failed(owner.BrowserStatus));
            }

            return Task.FromResult(BrowserWindowLaunchResult.Launched(
                new LaunchedProcessIdentity(
                    request.LaunchOperationId,
                    1234,
                    new DateTimeOffset(2026, 7, 24, 0, 0, 1, TimeSpan.Zero))));
        }
    }

    private sealed class FakeWindowDiscovery(Ports owner) : ITopLevelWindowDiscovery
    {
        internal int Calls { get; private set; }

        public Task<TopLevelWindowSelectionResult> FindSingleAsync(
            TopLevelWindowDiscoveryRequest request,
            CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromResult(new TopLevelWindowSelectionResult(
                owner.WindowStatus,
                owner.WindowStatus == TopLevelWindowSelectionStatus.Found
                    ? new TopLevelWindowCandidate(
                        WindowToken,
                        request.Process.ProcessId,
                        request.Process.ProcessStartedAtUtc,
                        true,
                        false,
                        false,
                        false)
                    : null));
        }
    }

    private sealed class FakePlacement(Ports owner) : IWindowPlacementExecutor
    {
        internal int Calls { get; private set; }
        internal WindowPlacementRequest? LastRequest { get; private set; }

        public Task<WindowPlacementExecutionResult> PlaceAsync(
            WindowPlacementRequest request,
            DisplayMonitorSnapshot currentSnapshot,
            CancellationToken cancellationToken)
        {
            Calls++;
            LastRequest = request;
            return Task.FromResult(new WindowPlacementExecutionResult(owner.PlacementStatus));
        }
    }
}
