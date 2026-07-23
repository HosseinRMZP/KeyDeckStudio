using KeyDeckStudio.Application.Windowing;
using KeyDeckStudio.Core.Displays;
using KeyDeckStudio.Core.Windowing;

namespace KeyDeckStudio.Application.Tests;

public sealed class MultiMonitorBrowserPlanCoordinatorTests
{
    private static readonly DateTimeOffset ReviewedAt =
        new(2026, 7, 24, 2, 0, 0, TimeSpan.Zero);
    private const string MonitorOne =
        "mon_0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";
    private const string MonitorTwo =
        "mon_aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";

    [Fact]
    public async Task ProductionConstructorStopsBeforeStepExecutor()
    {
        var executor = new RecordingExecutor();
        var coordinator = new MultiMonitorBrowserPlanCoordinator(executor);

        var result = await coordinator.ExecuteAsync(
            Request(MultiMonitorBrowserExecutionPolicy.Sequential),
            CancellationToken.None);

        Assert.Equal(MultiMonitorBrowserPlanExecutionStatus.Disabled, result.Status);
        Assert.Empty(result.StepResults);
        Assert.Empty(executor.Calls);
    }

    [Fact]
    public async Task SequentialPolicyPreservesReviewedOrder()
    {
        var executor = new RecordingExecutor();

        var result = await Enabled(executor).ExecuteAsync(
            Request(MultiMonitorBrowserExecutionPolicy.Sequential),
            CancellationToken.None);

        Assert.Equal(MultiMonitorBrowserPlanExecutionStatus.Completed, result.Status);
        Assert.Equal(result.StepResults.Select(item => item.StepId), executor.Calls);
        Assert.Equal(2, result.StepResults.Count);
    }

    [Fact]
    public async Task SequentialFailureDoesNotStartLaterStep()
    {
        var request = Request(MultiMonitorBrowserExecutionPolicy.Sequential);
        var executor = new RecordingExecutor
        {
            FailureStepId = request.Plan.Steps[0].StepId,
        };

        var result = await Enabled(executor).ExecuteAsync(
            request,
            CancellationToken.None);

        Assert.Equal(MultiMonitorBrowserPlanExecutionStatus.StepFailed, result.Status);
        Assert.Single(executor.Calls);
        Assert.Single(result.StepResults);
    }

    [Fact]
    public async Task ParallelPolicyStartsAllReviewedSteps()
    {
        var executor = new RecordingExecutor { DelayMilliseconds = 30 };

        var result = await Enabled(executor).ExecuteAsync(
            Request(MultiMonitorBrowserExecutionPolicy.Parallel),
            CancellationToken.None);

        Assert.Equal(MultiMonitorBrowserPlanExecutionStatus.Completed, result.Status);
        Assert.Equal(2, executor.MaximumConcurrency);
        Assert.Equal(2, result.StepResults.Count);
    }

    [Fact]
    public async Task ParallelFailureCancelsRemainingWork()
    {
        var request = Request(MultiMonitorBrowserExecutionPolicy.Parallel);
        var executor = new CoordinatedFailureExecutor(request.Plan.Steps[0].StepId);

        var result = await Enabled(executor).ExecuteAsync(
            request,
            CancellationToken.None);

        Assert.Equal(MultiMonitorBrowserPlanExecutionStatus.StepFailed, result.Status);
        Assert.Contains(
            result.StepResults,
            item => item.Result.Status == MultiMonitorBrowserStepExecutionStatus.Cancelled);
        Assert.Equal(2, executor.Started);
    }

    [Fact]
    public void RequestRejectsMissingOrDuplicateOperationMappings()
    {
        var valid = Request(MultiMonitorBrowserExecutionPolicy.Sequential);
        Assert.Throws<ArgumentException>(() => new MultiMonitorBrowserPlanExecutionRequest(
            valid.Plan,
            valid.ReviewedSnapshot,
            valid.ApplicationReferenceId,
            valid.Operations.Take(1),
            valid.LaunchTimeoutMilliseconds,
            valid.WindowDiscoveryTimeoutMilliseconds,
            valid.PlacementMode));

        var duplicate = new MultiMonitorBrowserStepOperation(
            valid.Operations[1].StepId,
            valid.Operations[0].LaunchOperationId,
            Guid.NewGuid());
        Assert.Throws<ArgumentException>(() => new MultiMonitorBrowserPlanExecutionRequest(
            valid.Plan,
            valid.ReviewedSnapshot,
            valid.ApplicationReferenceId,
            [valid.Operations[0], duplicate],
            valid.LaunchTimeoutMilliseconds,
            valid.WindowDiscoveryTimeoutMilliseconds,
            valid.PlacementMode));
    }

    private static MultiMonitorBrowserPlanCoordinator Enabled(
        IMultiMonitorBrowserStepExecutor executor) => new(executor, true);

    private static MultiMonitorBrowserPlanExecutionRequest Request(
        MultiMonitorBrowserExecutionPolicy policy)
    {
        var steps = new[]
        {
            Step(MonitorOne, "https://example.com"),
            Step(MonitorTwo, "https://example.org"),
        };
        var plan = new MultiMonitorBrowserPlan(
            Guid.NewGuid(),
            steps,
            policy,
            ReviewedAt);
        return new MultiMonitorBrowserPlanExecutionRequest(
            plan,
            Snapshot(),
            "browser-resource-1",
            steps.Select(step => new MultiMonitorBrowserStepOperation(
                step.StepId,
                Guid.NewGuid(),
                Guid.NewGuid())),
            5_000,
            5_000,
            WindowPlacementMode.Maximized);
    }

    private static MultiMonitorBrowserStep Step(string monitorId, string url) => new(
        Guid.NewGuid(),
        new DisplayMonitorTarget(1, monitorId, MissingMonitorBehavior.StopPlan),
        url);

    private static DisplayMonitorSnapshot Snapshot() => new(
        1,
        [
            Monitor(MonitorOne, 0, true),
            Monitor(MonitorTwo, 1920, false),
        ],
        ReviewedAt);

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

    private sealed class RecordingExecutor : IMultiMonitorBrowserStepExecutor
    {
        private int concurrency;
        internal List<Guid> Calls { get; } = [];
        internal Guid? FailureStepId { get; set; }
        internal int DelayMilliseconds { get; set; }
        internal int MaximumConcurrency { get; private set; }

        public async Task<MultiMonitorBrowserStepExecutionResult> ExecuteAsync(
            MultiMonitorBrowserStepExecutionRequest request,
            CancellationToken cancellationToken)
        {
            lock (Calls)
            {
                Calls.Add(request.StepId);
            }

            var current = Interlocked.Increment(ref concurrency);
            MaximumConcurrency = Math.Max(MaximumConcurrency, current);
            try
            {
                if (DelayMilliseconds > 0)
                {
                    await Task.Delay(DelayMilliseconds, cancellationToken);
                }

                return new MultiMonitorBrowserStepExecutionResult(
                    request.StepId == FailureStepId
                        ? MultiMonitorBrowserStepExecutionStatus.BrowserLaunchFailed
                        : MultiMonitorBrowserStepExecutionStatus.Completed);
            }
            finally
            {
                Interlocked.Decrement(ref concurrency);
            }
        }
    }

    private sealed class CoordinatedFailureExecutor(Guid failureStepId)
        : IMultiMonitorBrowserStepExecutor
    {
        private readonly TaskCompletionSource ready =
            new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int started;

        internal int Started => Volatile.Read(ref started);

        public async Task<MultiMonitorBrowserStepExecutionResult> ExecuteAsync(
            MultiMonitorBrowserStepExecutionRequest request,
            CancellationToken cancellationToken)
        {
            if (Interlocked.Increment(ref started) == 2)
            {
                ready.TrySetResult();
            }

            await ready.Task.WaitAsync(cancellationToken);
            if (request.StepId == failureStepId)
            {
                return new MultiMonitorBrowserStepExecutionResult(
                    MultiMonitorBrowserStepExecutionStatus.BrowserLaunchFailed);
            }

            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            throw new InvalidOperationException("The cancellation wait unexpectedly completed.");
        }
    }
}
