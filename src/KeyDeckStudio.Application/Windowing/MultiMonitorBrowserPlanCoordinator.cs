using System.Collections.ObjectModel;
using KeyDeckStudio.Core.Displays;
using KeyDeckStudio.Core.Future;
using KeyDeckStudio.Core.Windowing;

namespace KeyDeckStudio.Application.Windowing;

/// <summary>Production-disabled sequential/parallel reviewed browser-plan coordinator.</summary>
public sealed class MultiMonitorBrowserPlanCoordinator
{
    private readonly IMultiMonitorBrowserStepExecutor stepExecutor;
    private readonly bool isEnabled;

    /// <summary>Initializes the unregistered coordinator with the production-disabled gate.</summary>
    public MultiMonitorBrowserPlanCoordinator(IMultiMonitorBrowserStepExecutor stepExecutor)
        : this(
            stepExecutor,
            FutureFeatureDefaults.Values[FutureProductFeature.MultiMonitorAutomation])
    {
    }

    internal MultiMonitorBrowserPlanCoordinator(
        IMultiMonitorBrowserStepExecutor stepExecutor,
        bool isEnabled)
    {
        this.stepExecutor = stepExecutor ??
            throw new ArgumentNullException(nameof(stepExecutor));
        this.isEnabled = isEnabled;
    }

    /// <summary>Executes a complete reviewed plan according to its closed ordering policy.</summary>
    public async Task<MultiMonitorBrowserPlanExecutionResult> ExecuteAsync(
        MultiMonitorBrowserPlanExecutionRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!isEnabled)
        {
            return Result(MultiMonitorBrowserPlanExecutionStatus.Disabled, []);
        }

        if (cancellationToken.IsCancellationRequested)
        {
            return Result(MultiMonitorBrowserPlanExecutionStatus.Cancelled, []);
        }

        return request.Plan.ExecutionPolicy == MultiMonitorBrowserExecutionPolicy.Sequential
            ? await ExecuteSequentialAsync(request, cancellationToken).ConfigureAwait(false)
            : await ExecuteParallelAsync(request, cancellationToken).ConfigureAwait(false);
    }

    private async Task<MultiMonitorBrowserPlanExecutionResult> ExecuteSequentialAsync(
        MultiMonitorBrowserPlanExecutionRequest request,
        CancellationToken cancellationToken)
    {
        var results = new List<MultiMonitorBrowserPlanStepResult>();
        foreach (var step in request.Plan.Steps)
        {
            var result = await ExecuteStepClosedAsync(
                request,
                step,
                cancellationToken).ConfigureAwait(false);
            results.Add(new MultiMonitorBrowserPlanStepResult(step.StepId, result));
            if (result.Status != MultiMonitorBrowserStepExecutionStatus.Completed)
            {
                return Result(
                    result.Status == MultiMonitorBrowserStepExecutionStatus.Cancelled
                        ? MultiMonitorBrowserPlanExecutionStatus.Cancelled
                        : MultiMonitorBrowserPlanExecutionStatus.StepFailed,
                    results);
            }
        }

        return Result(MultiMonitorBrowserPlanExecutionStatus.Completed, results);
    }

    private async Task<MultiMonitorBrowserPlanExecutionResult> ExecuteParallelAsync(
        MultiMonitorBrowserPlanExecutionRequest request,
        CancellationToken cancellationToken)
    {
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var pending = request.Plan.Steps
            .Select(step => ExecuteParallelStepAsync(request, step, stop.Token))
            .ToList();
        var completed = new Dictionary<Guid, MultiMonitorBrowserStepExecutionResult>();
        var failed = false;
        while (pending.Count > 0)
        {
            var task = await Task.WhenAny(pending).ConfigureAwait(false);
            pending.Remove(task);
            var item = await task.ConfigureAwait(false);
            completed[item.StepId] = item.Result;
            if (!failed &&
                item.Result.Status != MultiMonitorBrowserStepExecutionStatus.Completed)
            {
                failed = true;
                stop.Cancel();
            }
        }

        var ordered = request.Plan.Steps
            .Select(step => new MultiMonitorBrowserPlanStepResult(
                step.StepId,
                completed[step.StepId]))
            .ToArray();
        if (cancellationToken.IsCancellationRequested)
        {
            return Result(MultiMonitorBrowserPlanExecutionStatus.Cancelled, ordered);
        }

        return Result(
            failed
                ? MultiMonitorBrowserPlanExecutionStatus.StepFailed
                : MultiMonitorBrowserPlanExecutionStatus.Completed,
            ordered);
    }

    private async Task<(Guid StepId, MultiMonitorBrowserStepExecutionResult Result)>
        ExecuteParallelStepAsync(
            MultiMonitorBrowserPlanExecutionRequest request,
            MultiMonitorBrowserStep step,
            CancellationToken cancellationToken) =>
        (step.StepId, await ExecuteStepClosedAsync(request, step, cancellationToken)
            .ConfigureAwait(false));

    private async Task<MultiMonitorBrowserStepExecutionResult> ExecuteStepClosedAsync(
        MultiMonitorBrowserPlanExecutionRequest request,
        MultiMonitorBrowserStep step,
        CancellationToken cancellationToken)
    {
        var operation = request.Operations.Single(candidate =>
            candidate.StepId == step.StepId);
        try
        {
            return await stepExecutor.ExecuteAsync(
                new MultiMonitorBrowserStepExecutionRequest(
                    request.Plan,
                    request.ReviewedSnapshot,
                    step.StepId,
                    request.ApplicationReferenceId,
                    operation.LaunchOperationId,
                    operation.PlacementOperationId,
                    request.LaunchTimeoutMilliseconds,
                    request.WindowDiscoveryTimeoutMilliseconds,
                    request.PlacementMode),
                cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return new MultiMonitorBrowserStepExecutionResult(
                MultiMonitorBrowserStepExecutionStatus.Cancelled);
        }
    }

    private static MultiMonitorBrowserPlanExecutionResult Result(
        MultiMonitorBrowserPlanExecutionStatus status,
        IEnumerable<MultiMonitorBrowserPlanStepResult> results) =>
        new(status, results);
}

/// <summary>Caller-owned idempotency identities for one exact reviewed step.</summary>
public sealed class MultiMonitorBrowserStepOperation
{
    /// <summary>Initializes one strict operation mapping.</summary>
    public MultiMonitorBrowserStepOperation(
        Guid stepId,
        Guid launchOperationId,
        Guid placementOperationId)
    {
        if (stepId == Guid.Empty || launchOperationId == Guid.Empty ||
            placementOperationId == Guid.Empty)
        {
            throw new ArgumentException("Non-empty step and operation IDs are required.");
        }

        StepId = stepId;
        LaunchOperationId = launchOperationId;
        PlacementOperationId = placementOperationId;
    }

    /// <summary>Gets the exact reviewed step ID.</summary>
    public Guid StepId { get; }

    /// <summary>Gets the caller-owned launch operation ID.</summary>
    public Guid LaunchOperationId { get; }

    /// <summary>Gets the caller-owned placement operation ID.</summary>
    public Guid PlacementOperationId { get; }
}

/// <summary>Strict complete inputs for one reviewed multi-monitor browser plan.</summary>
public sealed class MultiMonitorBrowserPlanExecutionRequest
{
    /// <summary>Initializes a complete, immutable execution request.</summary>
    public MultiMonitorBrowserPlanExecutionRequest(
        MultiMonitorBrowserPlan plan,
        DisplayMonitorSnapshot reviewedSnapshot,
        string applicationReferenceId,
        IEnumerable<MultiMonitorBrowserStepOperation> operations,
        int launchTimeoutMilliseconds,
        int windowDiscoveryTimeoutMilliseconds,
        WindowPlacementMode placementMode)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(reviewedSnapshot);
        ArgumentNullException.ThrowIfNull(operations);
        var snapshot = operations.ToArray();
        if (snapshot.Any(operation => operation is null) ||
            snapshot.Length != plan.Steps.Count ||
            snapshot.Select(operation => operation.StepId).Distinct().Count() != snapshot.Length ||
            snapshot.Select(operation => operation.LaunchOperationId).Distinct().Count() !=
            snapshot.Length ||
            snapshot.Select(operation => operation.PlacementOperationId).Distinct().Count() !=
            snapshot.Length ||
            !snapshot.Select(operation => operation.StepId)
                .Order()
                .SequenceEqual(plan.Steps.Select(step => step.StepId).Order()))
        {
            throw new ArgumentException(
                "Every exact reviewed step requires unique launch and placement operations.",
                nameof(operations));
        }

        var first = snapshot[0];
        _ = new MultiMonitorBrowserStepExecutionRequest(
            plan,
            reviewedSnapshot,
            first.StepId,
            applicationReferenceId,
            first.LaunchOperationId,
            first.PlacementOperationId,
            launchTimeoutMilliseconds,
            windowDiscoveryTimeoutMilliseconds,
            placementMode);

        Plan = plan;
        ReviewedSnapshot = reviewedSnapshot;
        ApplicationReferenceId = applicationReferenceId;
        Operations = new ReadOnlyCollection<MultiMonitorBrowserStepOperation>(snapshot);
        LaunchTimeoutMilliseconds = launchTimeoutMilliseconds;
        WindowDiscoveryTimeoutMilliseconds = windowDiscoveryTimeoutMilliseconds;
        PlacementMode = placementMode;
    }

    /// <summary>Gets the exact reviewed plan.</summary>
    public MultiMonitorBrowserPlan Plan { get; }

    /// <summary>Gets the exact reviewed monitor snapshot.</summary>
    public DisplayMonitorSnapshot ReviewedSnapshot { get; }

    /// <summary>Gets the opaque reviewed browser resource reference.</summary>
    public string ApplicationReferenceId { get; }

    /// <summary>Gets one immutable operation mapping per exact reviewed step.</summary>
    public IReadOnlyList<MultiMonitorBrowserStepOperation> Operations { get; }

    /// <summary>Gets the bounded per-step launch timeout.</summary>
    public int LaunchTimeoutMilliseconds { get; }

    /// <summary>Gets the bounded per-step exact-window timeout.</summary>
    public int WindowDiscoveryTimeoutMilliseconds { get; }

    /// <summary>Gets the reviewed closed placement mode.</summary>
    public WindowPlacementMode PlacementMode { get; }
}

/// <summary>Closed complete-plan outcomes.</summary>
public enum MultiMonitorBrowserPlanExecutionStatus
{
    /// <summary>The production feature gate rejected the plan.</summary>
    Disabled = 0,

    /// <summary>Every reviewed step completed.</summary>
    Completed = 1,

    /// <summary>Execution was cancelled.</summary>
    Cancelled = 2,

    /// <summary>At least one exact reviewed step failed closed.</summary>
    StepFailed = 3,
}

/// <summary>One exact reviewed step result.</summary>
public sealed record MultiMonitorBrowserPlanStepResult(
    Guid StepId,
    MultiMonitorBrowserStepExecutionResult Result);

/// <summary>Immutable complete-plan result in reviewed step order.</summary>
public sealed class MultiMonitorBrowserPlanExecutionResult
{
    /// <summary>Initializes a safe immutable complete-plan result.</summary>
    internal MultiMonitorBrowserPlanExecutionResult(
        MultiMonitorBrowserPlanExecutionStatus status,
        IEnumerable<MultiMonitorBrowserPlanStepResult> stepResults)
    {
        Status = status;
        StepResults = new ReadOnlyCollection<MultiMonitorBrowserPlanStepResult>(
            stepResults.ToArray());
    }

    /// <summary>Gets the closed plan status.</summary>
    public MultiMonitorBrowserPlanExecutionStatus Status { get; }

    /// <summary>Gets completed/failed step results in reviewed order.</summary>
    public IReadOnlyList<MultiMonitorBrowserPlanStepResult> StepResults { get; }
}
