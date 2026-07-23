using System.Collections.ObjectModel;

namespace KeyDeckStudio.Core.Windowing;

/// <summary>One safe user-facing row from an exact reviewed browser plan.</summary>
public sealed record MultiMonitorBrowserPlanPreviewRow(
    int Order,
    string MonitorDisplayName,
    string Destination);

/// <summary>Safe immutable projection with no platform or execution metadata.</summary>
public sealed class MultiMonitorBrowserPlanPreview
{
    /// <summary>Initializes an already validated safe projection.</summary>
    internal MultiMonitorBrowserPlanPreview(
        MultiMonitorBrowserExecutionPolicy executionPolicy,
        IEnumerable<MultiMonitorBrowserPlanPreviewRow> rows)
    {
        ExecutionPolicy = executionPolicy;
        Rows = new ReadOnlyCollection<MultiMonitorBrowserPlanPreviewRow>(rows.ToArray());
    }

    /// <summary>Gets the reviewed closed ordering policy.</summary>
    public MultiMonitorBrowserExecutionPolicy ExecutionPolicy { get; }

    /// <summary>Gets the ordered safe preview rows.</summary>
    public IReadOnlyList<MultiMonitorBrowserPlanPreviewRow> Rows { get; }
}

/// <summary>Closed safe-preview outcomes.</summary>
public enum MultiMonitorBrowserPlanPreviewStatus
{
    /// <summary>A complete safe preview was produced.</summary>
    Ready = 0,

    /// <summary>The current topology is not the reviewed snapshot.</summary>
    MonitorSnapshotChanged = 1,

    /// <summary>An exact reviewed monitor is unavailable.</summary>
    MonitorMissing = 2,
}

/// <summary>Safe preview result with no partial projection on failure.</summary>
public sealed record MultiMonitorBrowserPlanPreviewResult(
    MultiMonitorBrowserPlanPreviewStatus Status,
    MultiMonitorBrowserPlanPreview? Preview);

/// <summary>Builds a bounded title/path-free preview from an exact current topology.</summary>
public static class MultiMonitorBrowserPlanPreviewBuilder
{
    /// <summary>Creates a complete projection or fails closed without partial rows.</summary>
    public static MultiMonitorBrowserPlanPreviewResult Build(
        MultiMonitorBrowserPlan plan,
        Displays.DisplayMonitorSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(snapshot);
        var validation = MultiMonitorBrowserPlanValidator.Validate(plan, snapshot);
        if (validation != MultiMonitorBrowserPlanValidationStatus.Ready)
        {
            return new MultiMonitorBrowserPlanPreviewResult(
                validation == MultiMonitorBrowserPlanValidationStatus.MonitorSnapshotChanged
                    ? MultiMonitorBrowserPlanPreviewStatus.MonitorSnapshotChanged
                    : MultiMonitorBrowserPlanPreviewStatus.MonitorMissing,
                null);
        }

        var monitors = snapshot.Monitors.ToDictionary(
            monitor => monitor.MonitorId,
            StringComparer.Ordinal);
        var rows = plan.Steps.Select((step, index) =>
        {
            var monitor = monitors[step.MonitorTarget.MonitorId];
            return new MultiMonitorBrowserPlanPreviewRow(
                index + 1,
                monitor.Alias ?? monitor.FriendlyName,
                step.Url);
        });

        return new MultiMonitorBrowserPlanPreviewResult(
            MultiMonitorBrowserPlanPreviewStatus.Ready,
            new MultiMonitorBrowserPlanPreview(plan.ExecutionPolicy, rows));
    }
}
