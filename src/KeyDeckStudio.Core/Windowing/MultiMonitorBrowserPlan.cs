using System.Collections.ObjectModel;
using KeyDeckStudio.Core.Actions;
using KeyDeckStudio.Core.Displays;

namespace KeyDeckStudio.Core.Windowing;

/// <summary>Closed ordering policy for a reviewed multi-monitor browser plan.</summary>
public enum MultiMonitorBrowserExecutionPolicy
{
    /// <summary>Complete each reviewed step before starting the next.</summary>
    Sequential = 0,

    /// <summary>Start reviewed steps independently while preserving their exact targets.</summary>
    Parallel = 1,
}

/// <summary>One reviewed HTTPS destination bound to one exact monitor.</summary>
public sealed class MultiMonitorBrowserStep
{
    /// <summary>Initializes one inert, strictly validated browser step.</summary>
    public MultiMonitorBrowserStep(
        Guid stepId,
        DisplayMonitorTarget monitorTarget,
        string url)
    {
        if (stepId == Guid.Empty)
        {
            throw new ArgumentException("A browser step ID is required.", nameof(stepId));
        }

        ArgumentNullException.ThrowIfNull(monitorTarget);
        if (!ApprovedWebsitePolicy.TryNormalize(url, out var normalizedUrl))
        {
            throw new ArgumentException(
                "A credential-free absolute HTTPS URL is required.",
                nameof(url));
        }

        StepId = stepId;
        MonitorTarget = monitorTarget;
        Url = normalizedUrl;
    }

    /// <summary>Gets the stable identifier within the reviewed plan.</summary>
    public Guid StepId { get; }

    /// <summary>Gets the exact no-fallback monitor target.</summary>
    public DisplayMonitorTarget MonitorTarget { get; }

    /// <summary>Gets the normalized credential-free HTTPS destination.</summary>
    public string Url { get; }
}

/// <summary>An immutable reviewed plan with no browser-launch behavior.</summary>
public sealed class MultiMonitorBrowserPlan
{
    /// <summary>Largest supported reviewed target set.</summary>
    public const int MaximumStepCount = 4;

    /// <summary>Initializes one strictly bounded inert plan.</summary>
    public MultiMonitorBrowserPlan(
        Guid planId,
        IEnumerable<MultiMonitorBrowserStep> steps,
        MultiMonitorBrowserExecutionPolicy executionPolicy,
        DateTimeOffset expectedSnapshotCapturedAtUtc)
    {
        if (planId == Guid.Empty)
        {
            throw new ArgumentException("A browser plan ID is required.", nameof(planId));
        }

        ArgumentNullException.ThrowIfNull(steps);
        if (!Enum.IsDefined(executionPolicy))
        {
            throw new ArgumentOutOfRangeException(nameof(executionPolicy));
        }

        if (expectedSnapshotCapturedAtUtc == default ||
            expectedSnapshotCapturedAtUtc.Offset != TimeSpan.Zero)
        {
            throw new ArgumentException(
                "An exact UTC monitor snapshot timestamp is required.",
                nameof(expectedSnapshotCapturedAtUtc));
        }

        var snapshot = steps.ToArray();
        if (snapshot.Length is < 1 or > MaximumStepCount ||
            snapshot.Any(step => step is null) ||
            snapshot.Select(step => step.StepId).Distinct().Count() != snapshot.Length ||
            snapshot.Select(step => step.MonitorTarget.MonitorId)
                .Distinct(StringComparer.Ordinal).Count() != snapshot.Length)
        {
            throw new ArgumentException(
                "The browser plan requires one through four distinct steps and monitor targets.",
                nameof(steps));
        }

        PlanId = planId;
        Steps = new ReadOnlyCollection<MultiMonitorBrowserStep>(snapshot);
        ExecutionPolicy = executionPolicy;
        ExpectedSnapshotCapturedAtUtc = expectedSnapshotCapturedAtUtc;
    }

    /// <summary>Gets the stable reviewed plan identifier.</summary>
    public Guid PlanId { get; }

    /// <summary>Gets the immutable reviewed destination/monitor steps.</summary>
    public IReadOnlyList<MultiMonitorBrowserStep> Steps { get; }

    /// <summary>Gets the closed reviewed ordering policy.</summary>
    public MultiMonitorBrowserExecutionPolicy ExecutionPolicy { get; }

    /// <summary>Gets the exact topology capture instant reviewed by the caller.</summary>
    public DateTimeOffset ExpectedSnapshotCapturedAtUtc { get; }
}

/// <summary>Closed outcomes from pure fresh-topology plan validation.</summary>
public enum MultiMonitorBrowserPlanValidationStatus
{
    /// <summary>Every reviewed exact monitor remains present.</summary>
    Ready = 0,

    /// <summary>The supplied topology is not the snapshot that was reviewed.</summary>
    MonitorSnapshotChanged = 1,

    /// <summary>At least one exact reviewed monitor is no longer attached.</summary>
    MonitorMissing = 2,
}

/// <summary>Pure validation for an inert reviewed browser plan.</summary>
public static class MultiMonitorBrowserPlanValidator
{
    /// <summary>Validates exact topology without launching a browser or choosing a fallback.</summary>
    public static MultiMonitorBrowserPlanValidationStatus Validate(
        MultiMonitorBrowserPlan plan,
        DisplayMonitorSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(snapshot);
        if (snapshot.CapturedAtUtc != plan.ExpectedSnapshotCapturedAtUtc)
        {
            return MultiMonitorBrowserPlanValidationStatus.MonitorSnapshotChanged;
        }

        return plan.Steps.All(step =>
                DisplayMonitorTargetResolver.Resolve(step.MonitorTarget, snapshot).Status ==
                DisplayMonitorTargetResolutionStatus.Resolved)
            ? MultiMonitorBrowserPlanValidationStatus.Ready
            : MultiMonitorBrowserPlanValidationStatus.MonitorMissing;
    }
}
