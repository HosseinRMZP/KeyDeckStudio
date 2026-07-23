using KeyDeckStudio.Application.Displays;
using KeyDeckStudio.Core.Displays;
using KeyDeckStudio.Core.Future;
using KeyDeckStudio.Core.Windowing;

namespace KeyDeckStudio.Application.Windowing;

/// <summary>
/// Production-disabled single-step launch/discovery/placement coordinator.
/// </summary>
public sealed class MultiMonitorBrowserStepCoordinator : IMultiMonitorBrowserStepExecutor
{
    private readonly IDisplayMonitorDiscovery monitorDiscovery;
    private readonly IBrowserWindowLauncher browserLauncher;
    private readonly ITopLevelWindowDiscovery windowDiscovery;
    private readonly IWindowPlacementExecutor placementExecutor;
    private readonly bool isEnabled;

    /// <summary>Initializes the unregistered coordinator with the production-disabled gate.</summary>
    public MultiMonitorBrowserStepCoordinator(
        IDisplayMonitorDiscovery monitorDiscovery,
        IBrowserWindowLauncher browserLauncher,
        ITopLevelWindowDiscovery windowDiscovery,
        IWindowPlacementExecutor placementExecutor)
        : this(
            monitorDiscovery,
            browserLauncher,
            windowDiscovery,
            placementExecutor,
            FutureFeatureDefaults.Values[FutureProductFeature.MultiMonitorAutomation])
    {
    }

    internal MultiMonitorBrowserStepCoordinator(
        IDisplayMonitorDiscovery monitorDiscovery,
        IBrowserWindowLauncher browserLauncher,
        ITopLevelWindowDiscovery windowDiscovery,
        IWindowPlacementExecutor placementExecutor,
        bool isEnabled)
    {
        this.monitorDiscovery = monitorDiscovery ??
            throw new ArgumentNullException(nameof(monitorDiscovery));
        this.browserLauncher = browserLauncher ??
            throw new ArgumentNullException(nameof(browserLauncher));
        this.windowDiscovery = windowDiscovery ??
            throw new ArgumentNullException(nameof(windowDiscovery));
        this.placementExecutor = placementExecutor ??
            throw new ArgumentNullException(nameof(placementExecutor));
        this.isEnabled = isEnabled;
    }

    /// <summary>Executes at most one exact reviewed step and stops on every closed failure.</summary>
    public async Task<MultiMonitorBrowserStepExecutionResult> ExecuteAsync(
        MultiMonitorBrowserStepExecutionRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!isEnabled)
        {
            return new MultiMonitorBrowserStepExecutionResult(
                MultiMonitorBrowserStepExecutionStatus.Disabled);
        }

        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (MultiMonitorBrowserPlanValidator.Validate(
                    request.Plan,
                    request.ReviewedSnapshot) != MultiMonitorBrowserPlanValidationStatus.Ready)
            {
                return Result(MultiMonitorBrowserStepExecutionStatus.ReviewedSnapshotInvalid);
            }

            var step = request.Plan.Steps.SingleOrDefault(candidate =>
                candidate.StepId == request.StepId);
            if (step is null)
            {
                return Result(MultiMonitorBrowserStepExecutionStatus.StepNotFound);
            }

            var current = await monitorDiscovery.CaptureAsync(cancellationToken)
                .ConfigureAwait(false);
            if (!DisplayMonitorTopologyComparer.IsEquivalent(request.ReviewedSnapshot, current))
            {
                return Result(MultiMonitorBrowserStepExecutionStatus.TopologyChanged);
            }

            var launched = await browserLauncher.LaunchAsync(
                new BrowserWindowLaunchRequest(
                    request.LaunchOperationId,
                    request.Plan.PlanId,
                    request.StepId,
                    request.ApplicationReferenceId,
                    step.Url,
                    BrowserWindowLaunchMode.NewWindow,
                    request.LaunchTimeoutMilliseconds),
                cancellationToken).ConfigureAwait(false);
            if (launched.Status != BrowserWindowLaunchStatus.Launched ||
                launched.Process is null)
            {
                return new MultiMonitorBrowserStepExecutionResult(
                    MultiMonitorBrowserStepExecutionStatus.BrowserLaunchFailed,
                    launched.Status);
            }

            var selected = await windowDiscovery.FindSingleAsync(
                new TopLevelWindowDiscoveryRequest(
                    launched.Process,
                    TimeSpan.FromMilliseconds(request.WindowDiscoveryTimeoutMilliseconds)),
                cancellationToken).ConfigureAwait(false);
            if (selected.Status != TopLevelWindowSelectionStatus.Found ||
                selected.Window is null)
            {
                return new MultiMonitorBrowserStepExecutionResult(
                    selected.Status == TopLevelWindowSelectionStatus.Ambiguous
                        ? MultiMonitorBrowserStepExecutionStatus.WindowAmbiguous
                        : MultiMonitorBrowserStepExecutionStatus.WindowNotFound,
                    WindowSelectionStatus: selected.Status);
            }

            current = await monitorDiscovery.CaptureAsync(cancellationToken)
                .ConfigureAwait(false);
            if (!DisplayMonitorTopologyComparer.IsEquivalent(request.ReviewedSnapshot, current))
            {
                return Result(MultiMonitorBrowserStepExecutionStatus.TopologyChanged);
            }

            var placement = await placementExecutor.PlaceAsync(
                new WindowPlacementRequest(
                    request.PlacementOperationId,
                    selected.Window.WindowToken,
                    step.MonitorTarget,
                    current.CapturedAtUtc,
                    request.PlacementMode),
                current,
                cancellationToken).ConfigureAwait(false);
            return placement.Status == WindowPlacementExecutionStatus.Placed
                ? Result(MultiMonitorBrowserStepExecutionStatus.Completed)
                : new MultiMonitorBrowserStepExecutionResult(
                    MultiMonitorBrowserStepExecutionStatus.PlacementFailed,
                    PlacementStatus: placement.Status);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return Result(MultiMonitorBrowserStepExecutionStatus.Cancelled);
        }
    }

    private static MultiMonitorBrowserStepExecutionResult Result(
        MultiMonitorBrowserStepExecutionStatus status) => new(status);
}

/// <summary>Executes one exact reviewed browser-plan step.</summary>
public interface IMultiMonitorBrowserStepExecutor
{
    /// <summary>Executes one step and returns a closed result.</summary>
    Task<MultiMonitorBrowserStepExecutionResult> ExecuteAsync(
        MultiMonitorBrowserStepExecutionRequest request,
        CancellationToken cancellationToken);
}

/// <summary>Exact reviewed inputs for one browser-plan step.</summary>
public sealed class MultiMonitorBrowserStepExecutionRequest
{
    /// <summary>Initializes one strictly validated single-step request.</summary>
    public MultiMonitorBrowserStepExecutionRequest(
        MultiMonitorBrowserPlan plan,
        DisplayMonitorSnapshot reviewedSnapshot,
        Guid stepId,
        string applicationReferenceId,
        Guid launchOperationId,
        Guid placementOperationId,
        int launchTimeoutMilliseconds,
        int windowDiscoveryTimeoutMilliseconds,
        WindowPlacementMode placementMode)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(reviewedSnapshot);
        if (stepId == Guid.Empty || launchOperationId == Guid.Empty ||
            placementOperationId == Guid.Empty)
        {
            throw new ArgumentException("Non-empty operation and step IDs are required.");
        }

        if (string.IsNullOrWhiteSpace(applicationReferenceId) ||
            applicationReferenceId != applicationReferenceId.Trim() ||
            applicationReferenceId.Length > 128 ||
            applicationReferenceId.Any(char.IsControl))
        {
            throw new ArgumentException(
                "A bounded opaque application reference is required.",
                nameof(applicationReferenceId));
        }

        if (launchTimeoutMilliseconds is
                < BrowserWindowLaunchRequest.MinimumTimeoutMilliseconds or
                > BrowserWindowLaunchRequest.MaximumTimeoutMilliseconds ||
            windowDiscoveryTimeoutMilliseconds is
                < BrowserWindowLaunchRequest.MinimumTimeoutMilliseconds or
                > BrowserWindowLaunchRequest.MaximumTimeoutMilliseconds)
        {
            throw new ArgumentOutOfRangeException(nameof(launchTimeoutMilliseconds));
        }

        if (placementMode is not (
            WindowPlacementMode.Maximized or WindowPlacementMode.WorkingArea))
        {
            throw new ArgumentOutOfRangeException(nameof(placementMode));
        }

        Plan = plan;
        ReviewedSnapshot = reviewedSnapshot;
        StepId = stepId;
        ApplicationReferenceId = applicationReferenceId;
        LaunchOperationId = launchOperationId;
        PlacementOperationId = placementOperationId;
        LaunchTimeoutMilliseconds = launchTimeoutMilliseconds;
        WindowDiscoveryTimeoutMilliseconds = windowDiscoveryTimeoutMilliseconds;
        PlacementMode = placementMode;
    }

    /// <summary>Gets the exact reviewed plan.</summary>
    public MultiMonitorBrowserPlan Plan { get; }

    /// <summary>Gets the exact snapshot used during review.</summary>
    public DisplayMonitorSnapshot ReviewedSnapshot { get; }

    /// <summary>Gets the exact step selected from the reviewed plan.</summary>
    public Guid StepId { get; }

    /// <summary>Gets the opaque reviewed browser application reference.</summary>
    public string ApplicationReferenceId { get; }

    /// <summary>Gets the caller-owned launch operation ID.</summary>
    public Guid LaunchOperationId { get; }

    /// <summary>Gets the caller-owned placement operation ID.</summary>
    public Guid PlacementOperationId { get; }

    /// <summary>Gets the bounded browser launch timeout.</summary>
    public int LaunchTimeoutMilliseconds { get; }

    /// <summary>Gets the bounded exact window-discovery timeout.</summary>
    public int WindowDiscoveryTimeoutMilliseconds { get; }

    /// <summary>Gets the closed working-area or maximized placement mode.</summary>
    public WindowPlacementMode PlacementMode { get; }
}

/// <summary>Closed single-step orchestration outcomes.</summary>
public enum MultiMonitorBrowserStepExecutionStatus
{
    /// <summary>The production feature gate rejected the request.</summary>
    Disabled = 0,

    /// <summary>The exact reviewed step was launched, discovered and placed.</summary>
    Completed = 1,

    /// <summary>The operation was cancelled.</summary>
    Cancelled = 2,

    /// <summary>The supplied reviewed plan/snapshot pair is invalid.</summary>
    ReviewedSnapshotInvalid = 3,

    /// <summary>The requested step does not belong to the reviewed plan.</summary>
    StepNotFound = 4,

    /// <summary>Security-relevant monitor topology changed.</summary>
    TopologyChanged = 5,

    /// <summary>The browser launch boundary failed closed.</summary>
    BrowserLaunchFailed = 6,

    /// <summary>No exact eligible launched-process window was found.</summary>
    WindowNotFound = 7,

    /// <summary>More than one exact eligible launched-process window was found.</summary>
    WindowAmbiguous = 8,

    /// <summary>The exact placement boundary failed closed.</summary>
    PlacementFailed = 9,
}

/// <summary>Safe orchestration result with optional closed stage details.</summary>
public sealed record MultiMonitorBrowserStepExecutionResult(
    MultiMonitorBrowserStepExecutionStatus Status,
    BrowserWindowLaunchStatus? BrowserLaunchStatus = null,
    TopLevelWindowSelectionStatus? WindowSelectionStatus = null,
    WindowPlacementExecutionStatus? PlacementStatus = null);
