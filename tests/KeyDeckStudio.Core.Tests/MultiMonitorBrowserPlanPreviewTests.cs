using KeyDeckStudio.Core.Displays;
using KeyDeckStudio.Core.Windowing;

namespace KeyDeckStudio.Core.Tests;

public sealed class MultiMonitorBrowserPlanPreviewTests
{
    private static readonly DateTimeOffset CapturedAt =
        new(2026, 7, 23, 23, 45, 0, TimeSpan.Zero);
    private const string MonitorOne =
        "mon_0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";
    private const string MonitorTwo =
        "mon_aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";

    [Fact]
    public void PreviewUsesAliasThenFriendlyNameAndPreservesOrder()
    {
        var result = MultiMonitorBrowserPlanPreviewBuilder.Build(Plan(), Snapshot());

        Assert.Equal(MultiMonitorBrowserPlanPreviewStatus.Ready, result.Status);
        var preview = Assert.IsType<MultiMonitorBrowserPlanPreview>(result.Preview);
        Assert.Equal(MultiMonitorBrowserExecutionPolicy.Parallel, preview.ExecutionPolicy);
        Assert.Collection(
            preview.Rows,
            row =>
            {
                Assert.Equal(1, row.Order);
                Assert.Equal("Streaming", row.MonitorDisplayName);
                Assert.Equal("https://example.com/", row.Destination);
            },
            row =>
            {
                Assert.Equal(2, row.Order);
                Assert.Equal("Second display", row.MonitorDisplayName);
                Assert.Equal("https://example.org/", row.Destination);
            });
    }

    [Fact]
    public void ChangedTopologyReturnsNoPartialPreview()
    {
        var snapshot = Snapshot();
        var changed = new DisplayMonitorSnapshot(
            1,
            snapshot.Monitors,
            CapturedAt.AddTicks(1));

        var result = MultiMonitorBrowserPlanPreviewBuilder.Build(Plan(), changed);

        Assert.Equal(
            MultiMonitorBrowserPlanPreviewStatus.MonitorSnapshotChanged,
            result.Status);
        Assert.Null(result.Preview);
    }

    [Fact]
    public void MissingTargetReturnsNoPartialPreview()
    {
        var snapshot = Snapshot();
        var primaryOnly = new DisplayMonitorSnapshot(
            1,
            [snapshot.Monitors[0]],
            CapturedAt);

        var result = MultiMonitorBrowserPlanPreviewBuilder.Build(Plan(), primaryOnly);

        Assert.Equal(MultiMonitorBrowserPlanPreviewStatus.MonitorMissing, result.Status);
        Assert.Null(result.Preview);
    }

    private static MultiMonitorBrowserPlan Plan() => new(
        Guid.NewGuid(),
        [
            Step(MonitorOne, "https://example.com"),
            Step(MonitorTwo, "https://example.org"),
        ],
        MultiMonitorBrowserExecutionPolicy.Parallel,
        CapturedAt);

    private static MultiMonitorBrowserStep Step(string monitorId, string url) => new(
        Guid.NewGuid(),
        new DisplayMonitorTarget(1, monitorId, MissingMonitorBehavior.StopPlan),
        url);

    private static DisplayMonitorSnapshot Snapshot() => new(
        1,
        [
            Monitor(MonitorOne, 0, true, "Streaming"),
            Monitor(MonitorTwo, 1920, false, null),
        ],
        CapturedAt);

    private static DisplayMonitorDescriptor Monitor(
        string id,
        int x,
        bool primary,
        string? alias) => new(
        1,
        id,
        primary ? @"\\.\DISPLAY1" : @"\\.\DISPLAY2",
        primary ? "Primary display" : "Second display",
        new DisplayRectangle(x, 0, 1920, 1080),
        new DisplayRectangle(x, 0, 1920, 1040),
        96,
        96,
        primary,
        alias);
}
