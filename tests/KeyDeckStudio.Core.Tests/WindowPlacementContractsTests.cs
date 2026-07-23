using KeyDeckStudio.Core.Displays;
using KeyDeckStudio.Core.Windowing;

namespace KeyDeckStudio.Core.Tests;

public sealed class WindowPlacementContractsTests
{
    private static readonly DateTimeOffset CapturedAt =
        new(2026, 7, 23, 23, 0, 0, TimeSpan.Zero);
    private const string MonitorId =
        "mon_0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";
    private const string WindowToken = "wnd_0123456789abcdef0123456789abcdef";

    [Theory]
    [InlineData(WindowPlacementMode.Maximized, true)]
    [InlineData(WindowPlacementMode.WorkingArea, false)]
    public void StandardModesUseExactWorkingArea(
        WindowPlacementMode mode,
        bool shouldMaximize)
    {
        var snapshot = Snapshot();
        var request = Request(mode);

        var result = WindowPlacementValidator.Validate(request, snapshot);

        Assert.Equal(WindowPlacementValidationStatus.Ready, result.Status);
        Assert.Equal(snapshot.Monitors[0].WorkingArea, result.EffectiveBounds);
        Assert.Equal(shouldMaximize, result.ShouldMaximize);
        Assert.Same(snapshot.Monitors[0], result.Monitor);
    }

    [Fact]
    public void ContainedCustomBoundsAreAccepted()
    {
        var bounds = new DisplayRectangle(100, 100, 800, 600);
        var request = Request(WindowPlacementMode.CustomBounds, bounds);

        var result = WindowPlacementValidator.Validate(request, Snapshot());

        Assert.Equal(WindowPlacementValidationStatus.Ready, result.Status);
        Assert.Equal(bounds, result.EffectiveBounds);
        Assert.False(result.ShouldMaximize);
    }

    [Fact]
    public void OutsideCustomBoundsFailClosed()
    {
        var request = Request(
            WindowPlacementMode.CustomBounds,
            new DisplayRectangle(1800, 100, 400, 600));

        var result = WindowPlacementValidator.Validate(request, Snapshot());

        Assert.Equal(WindowPlacementValidationStatus.BoundsOutsideWorkingArea, result.Status);
        Assert.Null(result.Monitor);
        Assert.Null(result.EffectiveBounds);
    }

    [Fact]
    public void ChangedSnapshotFailsBeforeMonitorResolution()
    {
        var request = Request(WindowPlacementMode.Maximized);
        var changed = new DisplayMonitorSnapshot(
            1,
            Snapshot().Monitors,
            CapturedAt.AddMilliseconds(1));

        var result = WindowPlacementValidator.Validate(request, changed);

        Assert.Equal(WindowPlacementValidationStatus.MonitorSnapshotChanged, result.Status);
    }

    [Fact]
    public void MissingExactMonitorNeverFallsBackToPrimary()
    {
        var request = new WindowPlacementRequest(
            Guid.NewGuid(),
            WindowToken,
            new DisplayMonitorTarget(
                1,
                "mon_aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa",
                MissingMonitorBehavior.StopPlan),
            CapturedAt,
            WindowPlacementMode.Maximized);

        var result = WindowPlacementValidator.Validate(request, Snapshot());

        Assert.Equal(WindowPlacementValidationStatus.MonitorMissing, result.Status);
        Assert.Null(result.Monitor);
    }

    [Fact]
    public void CustomBoundsShapeMustMatchMode()
    {
        Assert.Throws<ArgumentException>(() => new WindowPlacementRequest(
            Guid.NewGuid(),
            WindowToken,
            Target(),
            CapturedAt,
            WindowPlacementMode.CustomBounds));
        Assert.Throws<ArgumentException>(() => new WindowPlacementRequest(
            Guid.NewGuid(),
            WindowToken,
            Target(),
            CapturedAt,
            WindowPlacementMode.Maximized,
            new DisplayRectangle(0, 0, 100, 100)));
    }

    private static WindowPlacementRequest Request(
        WindowPlacementMode mode,
        DisplayRectangle? bounds = null) => new(
            Guid.Parse("112802f7-a312-40f0-9d02-5cf604b6a57f"),
            WindowToken,
            Target(),
            CapturedAt,
            mode,
            bounds);

    private static DisplayMonitorTarget Target() =>
        new(1, MonitorId, MissingMonitorBehavior.StopPlan);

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
}
