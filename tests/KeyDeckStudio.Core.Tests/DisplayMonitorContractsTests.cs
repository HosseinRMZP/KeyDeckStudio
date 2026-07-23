using KeyDeckStudio.Core.Displays;
using KeyDeckStudio.Core.Future;

namespace KeyDeckStudio.Core.Tests;

public sealed class DisplayMonitorContractsTests
{
    private static readonly DateTimeOffset CapturedAt =
        new(2026, 7, 23, 18, 0, 0, TimeSpan.Zero);
    private const string FirstId =
        "mon_0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";
    private const string SecondId =
        "mon_fedcba9876543210fedcba9876543210fedcba9876543210fedcba9876543210";

    [Fact]
    public void ValidVirtualDesktopSnapshotIsImmutableAndRetainsNegativeCoordinates()
    {
        var monitors = new[]
        {
            Monitor(FirstId, primary: true, x: 0),
            Monitor(SecondId, primary: false, x: -1920),
        };

        var snapshot = new DisplayMonitorSnapshot(1, monitors, CapturedAt);
        monitors[0] = Monitor(SecondId, primary: true, x: 0);

        Assert.Equal(2, snapshot.Monitors.Count);
        Assert.Equal(FirstId, snapshot.Monitors[0].MonitorId);
        Assert.Equal(-1920, snapshot.Monitors[1].Bounds.X);
        Assert.Single(snapshot.Monitors, monitor => monitor.IsPrimary);
    }

    [Theory]
    [InlineData("")]
    [InlineData("mon_ABCDEF0123456789abcdef0123456789abcdef0123456789abcdef0123456789")]
    [InlineData("display1")]
    public void MonitorIdMustBeOpaqueLowercaseSha256(string value)
    {
        Assert.False(DisplayMonitorIdPolicy.Matches(value));
        Assert.Throws<ArgumentException>(() => new DisplayMonitorTarget(
            1,
            value,
            MissingMonitorBehavior.StopPlan));
    }

    [Fact]
    public void WorkingAreaOutsideBoundsIsRejected()
    {
        Assert.Throws<ArgumentException>(() => new DisplayMonitorDescriptor(
            1,
            FirstId,
            @"\\.\DISPLAY1",
            "Primary display",
            new DisplayRectangle(0, 0, 1920, 1080),
            new DisplayRectangle(0, 0, 1920, 1200),
            96,
            96,
            true));
    }

    [Fact]
    public void SnapshotRejectsDuplicateIdentityAndMissingPrimary()
    {
        Assert.Throws<ArgumentException>(() => new DisplayMonitorSnapshot(
            1,
            [Monitor(FirstId, primary: true), Monitor(FirstId, primary: false)],
            CapturedAt));
        Assert.Throws<ArgumentException>(() => new DisplayMonitorSnapshot(
            1,
            [Monitor(FirstId, primary: false)],
            CapturedAt));
    }

    [Fact]
    public void ExactTargetResolvesWithoutPrimaryFallback()
    {
        var primary = Monitor(FirstId, primary: true);
        var secondary = Monitor(SecondId, primary: false, x: 1920);
        var snapshot = new DisplayMonitorSnapshot(1, [primary, secondary], CapturedAt);

        var resolved = DisplayMonitorTargetResolver.Resolve(
            new DisplayMonitorTarget(1, SecondId, MissingMonitorBehavior.StopPlan),
            snapshot);
        var missing = DisplayMonitorTargetResolver.Resolve(
            new DisplayMonitorTarget(
                1,
                "mon_aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa",
                MissingMonitorBehavior.StopPlan),
            snapshot);

        Assert.Equal(DisplayMonitorTargetResolutionStatus.Resolved, resolved.Status);
        Assert.Same(secondary, resolved.Monitor);
        Assert.Equal(DisplayMonitorTargetResolutionStatus.Missing, missing.Status);
        Assert.Null(missing.Monitor);
    }

    [Fact]
    public void MultiMonitorProductionFeatureDefaultsToDisabled()
    {
        Assert.False(FutureFeatureDefaults.Values[FutureProductFeature.MultiMonitorAutomation]);
        Assert.Equal(
            "MultiMonitorAutomationEnabled",
            FutureFeatureDefaults.GetConfigurationName(
                FutureProductFeature.MultiMonitorAutomation));
    }

    private static DisplayMonitorDescriptor Monitor(
        string id,
        bool primary,
        int x = 0) => new(
            1,
            id,
            primary ? @"\\.\DISPLAY1" : @"\\.\DISPLAY2",
            primary ? "Primary display" : "Secondary display",
            new DisplayRectangle(x, 0, 1920, 1080),
            new DisplayRectangle(x, 0, 1920, 1040),
            96,
            96,
            primary);
}
