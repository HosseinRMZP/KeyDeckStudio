using KeyDeckStudio.Core.Displays;
using KeyDeckStudio.Core.Windowing;

namespace KeyDeckStudio.Core.Tests;

public sealed class MultiMonitorBrowserPlanTests
{
    private static readonly DateTimeOffset CapturedAt =
        new(2026, 7, 23, 23, 30, 0, TimeSpan.Zero);
    private const string MonitorOne =
        "mon_0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";
    private const string MonitorTwo =
        "mon_aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";

    [Theory]
    [InlineData(MultiMonitorBrowserExecutionPolicy.Sequential)]
    [InlineData(MultiMonitorBrowserExecutionPolicy.Parallel)]
    public void ReviewedDistinctTargetsAreReady(
        MultiMonitorBrowserExecutionPolicy policy)
    {
        var source = new List<MultiMonitorBrowserStep>
        {
            Step(MonitorOne, "https://example.com/path"),
            Step(MonitorTwo, " HTTPS://EXAMPLE.ORG "),
        };

        var plan = new MultiMonitorBrowserPlan(
            Guid.NewGuid(),
            source,
            policy,
            CapturedAt);
        source.Clear();

        Assert.Equal(2, plan.Steps.Count);
        Assert.Equal("https://example.org/", plan.Steps[1].Url);
        Assert.Equal(
            MultiMonitorBrowserPlanValidationStatus.Ready,
            MultiMonitorBrowserPlanValidator.Validate(plan, Snapshot()));
    }

    [Theory]
    [InlineData("http://example.com")]
    [InlineData("https://user:secret@example.com")]
    [InlineData("not a URL")]
    public void UnsafeUrlsAreRejected(string url)
    {
        Assert.Throws<ArgumentException>(() => Step(MonitorOne, url));
    }

    [Fact]
    public void DuplicateExactMonitorTargetsAreRejected()
    {
        Assert.Throws<ArgumentException>(() => new MultiMonitorBrowserPlan(
            Guid.NewGuid(),
            [Step(MonitorOne, "https://example.com"), Step(MonitorOne, "https://example.org")],
            MultiMonitorBrowserExecutionPolicy.Sequential,
            CapturedAt));
    }

    [Fact]
    public void DuplicateStepIdsAreRejected()
    {
        var id = Guid.NewGuid();

        Assert.Throws<ArgumentException>(() => new MultiMonitorBrowserPlan(
            Guid.NewGuid(),
            [
                Step(MonitorOne, "https://example.com", id),
                Step(MonitorTwo, "https://example.org", id),
            ],
            MultiMonitorBrowserExecutionPolicy.Sequential,
            CapturedAt));
    }

    [Fact]
    public void PlanIsBoundedToOneThroughFourSteps()
    {
        Assert.Throws<ArgumentException>(() => new MultiMonitorBrowserPlan(
            Guid.NewGuid(),
            [],
            MultiMonitorBrowserExecutionPolicy.Sequential,
            CapturedAt));

        var targets = Enumerable.Range(0, 5)
            .Select(index => Step(
                $"mon_{index:x64}",
                $"https://example.com/{index}"))
            .ToArray();
        Assert.Throws<ArgumentException>(() => new MultiMonitorBrowserPlan(
            Guid.NewGuid(),
            targets,
            MultiMonitorBrowserExecutionPolicy.Sequential,
            CapturedAt));
    }

    [Fact]
    public void ChangedSnapshotFailsBeforeTargetResolution()
    {
        var plan = Plan();
        var changed = new DisplayMonitorSnapshot(
            1,
            Snapshot().Monitors,
            CapturedAt.AddTicks(1));

        Assert.Equal(
            MultiMonitorBrowserPlanValidationStatus.MonitorSnapshotChanged,
            MultiMonitorBrowserPlanValidator.Validate(plan, changed));
    }

    [Fact]
    public void MissingMonitorDoesNotFallBackToPrimary()
    {
        var plan = Plan();
        var primaryOnly = new DisplayMonitorSnapshot(
            1,
            [Snapshot().Monitors[0]],
            CapturedAt);

        Assert.Equal(
            MultiMonitorBrowserPlanValidationStatus.MonitorMissing,
            MultiMonitorBrowserPlanValidator.Validate(plan, primaryOnly));
    }

    [Fact]
    public void InvalidPolicyAndNonUtcSnapshotAreRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new MultiMonitorBrowserPlan(
            Guid.NewGuid(),
            [Step(MonitorOne, "https://example.com")],
            (MultiMonitorBrowserExecutionPolicy)99,
            CapturedAt));
        Assert.Throws<ArgumentException>(() => new MultiMonitorBrowserPlan(
            Guid.NewGuid(),
            [Step(MonitorOne, "https://example.com")],
            MultiMonitorBrowserExecutionPolicy.Sequential,
            CapturedAt.ToOffset(TimeSpan.FromHours(3.5))));
    }

    private static MultiMonitorBrowserPlan Plan() => new(
        Guid.NewGuid(),
        [
            Step(MonitorOne, "https://example.com"),
            Step(MonitorTwo, "https://example.org"),
        ],
        MultiMonitorBrowserExecutionPolicy.Sequential,
        CapturedAt);

    private static MultiMonitorBrowserStep Step(
        string monitorId,
        string url,
        Guid? stepId = null) => new(
            stepId ?? Guid.NewGuid(),
            new DisplayMonitorTarget(1, monitorId, MissingMonitorBehavior.StopPlan),
            url);

    private static DisplayMonitorSnapshot Snapshot() => new(
        1,
        [
            Monitor(MonitorOne, 0, true),
            Monitor(MonitorTwo, 1920, false),
        ],
        CapturedAt);

    private static DisplayMonitorDescriptor Monitor(
        string id,
        int x,
        bool primary) => new(
        1,
        id,
        primary ? @"\\.\DISPLAY1" : @"\\.\DISPLAY2",
        primary ? "Primary display" : "Second display",
        new DisplayRectangle(x, 0, 1920, 1080),
        new DisplayRectangle(x, 0, 1920, 1040),
        96,
        96,
        primary);
}
