using KeyDeckStudio.Core.Displays;

namespace KeyDeckStudio.Core.Windowing;

/// <summary>Closed physical-pixel placement modes.</summary>
public enum WindowPlacementMode
{
    /// <summary>Move to the target working area and request maximization.</summary>
    Maximized = 0,

    /// <summary>Fill the target monitor working area without maximizing.</summary>
    WorkingArea = 1,

    /// <summary>Use one explicit rectangle contained by the working area.</summary>
    CustomBounds = 2,
}

/// <summary>Immutable exact placement intent before fresh topology validation.</summary>
public sealed class WindowPlacementRequest
{
    /// <summary>Initializes one strictly shaped placement intent.</summary>
    public WindowPlacementRequest(
        Guid operationId,
        string windowToken,
        DisplayMonitorTarget monitorTarget,
        DateTimeOffset expectedSnapshotCapturedAtUtc,
        WindowPlacementMode mode,
        DisplayRectangle? customBounds = null)
    {
        if (operationId == Guid.Empty)
        {
            throw new ArgumentException("A placement operation ID is required.", nameof(operationId));
        }

        if (!EphemeralWindowTokenPolicy.Matches(windowToken))
        {
            throw new ArgumentException("The ephemeral window token is invalid.", nameof(windowToken));
        }

        ArgumentNullException.ThrowIfNull(monitorTarget);
        if (expectedSnapshotCapturedAtUtc == default ||
            expectedSnapshotCapturedAtUtc.Offset != TimeSpan.Zero)
        {
            throw new ArgumentException(
                "An exact UTC monitor snapshot timestamp is required.",
                nameof(expectedSnapshotCapturedAtUtc));
        }

        if (!Enum.IsDefined(mode))
        {
            throw new ArgumentOutOfRangeException(nameof(mode));
        }

        if ((mode == WindowPlacementMode.CustomBounds) != customBounds.HasValue)
        {
            throw new ArgumentException(
                "Custom bounds must be present only for CustomBounds mode.",
                nameof(customBounds));
        }

        if (customBounds.HasValue)
        {
            DisplayRectanglePolicy.Validate(customBounds.Value, nameof(customBounds));
        }

        OperationId = operationId;
        WindowToken = windowToken;
        MonitorTarget = monitorTarget;
        ExpectedSnapshotCapturedAtUtc = expectedSnapshotCapturedAtUtc;
        Mode = mode;
        CustomBounds = customBounds;
    }

    /// <summary>Gets the caller-owned idempotency identity.</summary>
    public Guid OperationId { get; }

    /// <summary>Gets the ephemeral selected-window token.</summary>
    public string WindowToken { get; }

    /// <summary>Gets the exact no-fallback monitor target.</summary>
    public DisplayMonitorTarget MonitorTarget { get; }

    /// <summary>Gets the exact topology capture instant reviewed by the caller.</summary>
    public DateTimeOffset ExpectedSnapshotCapturedAtUtc { get; }

    /// <summary>Gets the closed placement mode.</summary>
    public WindowPlacementMode Mode { get; }

    /// <summary>Gets explicit physical-pixel bounds for CustomBounds mode.</summary>
    public DisplayRectangle? CustomBounds { get; }
}

/// <summary>Closed fresh-topology placement validation outcomes.</summary>
public enum WindowPlacementValidationStatus
{
    /// <summary>The exact window/monitor placement is ready for an adapter.</summary>
    Ready = 0,

    /// <summary>The supplied topology is not the snapshot the user reviewed.</summary>
    MonitorSnapshotChanged = 1,

    /// <summary>The exact target monitor is no longer attached.</summary>
    MonitorMissing = 2,

    /// <summary>The custom rectangle leaves the target working area.</summary>
    BoundsOutsideWorkingArea = 3,
}

/// <summary>Validated effective placement without any native side effect.</summary>
public sealed record WindowPlacementValidationResult(
    WindowPlacementValidationStatus Status,
    DisplayMonitorDescriptor? Monitor,
    DisplayRectangle? EffectiveBounds,
    bool ShouldMaximize);

/// <summary>Pure exact-topology placement validation.</summary>
public static class WindowPlacementValidator
{
    /// <summary>Validates a request against the exact freshly supplied snapshot.</summary>
    public static WindowPlacementValidationResult Validate(
        WindowPlacementRequest request,
        DisplayMonitorSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(snapshot);
        if (snapshot.CapturedAtUtc != request.ExpectedSnapshotCapturedAtUtc)
        {
            return Failure(WindowPlacementValidationStatus.MonitorSnapshotChanged);
        }

        var resolution = DisplayMonitorTargetResolver.Resolve(request.MonitorTarget, snapshot);
        if (resolution is not
            {
                Status: DisplayMonitorTargetResolutionStatus.Resolved,
                Monitor: not null,
            })
        {
            return Failure(WindowPlacementValidationStatus.MonitorMissing);
        }

        var effectiveBounds = request.Mode == WindowPlacementMode.CustomBounds
            ? request.CustomBounds!.Value
            : resolution.Monitor.WorkingArea;
        if (!DisplayRectanglePolicy.Contains(resolution.Monitor.WorkingArea, effectiveBounds))
        {
            return Failure(WindowPlacementValidationStatus.BoundsOutsideWorkingArea);
        }

        return new WindowPlacementValidationResult(
            WindowPlacementValidationStatus.Ready,
            resolution.Monitor,
            effectiveBounds,
            request.Mode == WindowPlacementMode.Maximized);
    }

    private static WindowPlacementValidationResult Failure(
        WindowPlacementValidationStatus status) => new(status, null, null, false);
}

/// <summary>Closed outcomes from the gated native placement boundary.</summary>
public enum WindowPlacementExecutionStatus
{
    /// <summary>The production feature gate rejected the request.</summary>
    Disabled = 0,

    /// <summary>The window was moved and the requested final state applied.</summary>
    Placed = 1,

    /// <summary>The reviewed topology timestamp is stale.</summary>
    MonitorSnapshotChanged = 2,

    /// <summary>The exact monitor is missing.</summary>
    MonitorMissing = 3,

    /// <summary>The requested bounds leave the monitor working area.</summary>
    BoundsOutsideWorkingArea = 4,

    /// <summary>The one-use ephemeral window token is absent or already consumed.</summary>
    WindowTokenExpired = 5,

    /// <summary>The selected native window no longer exists.</summary>
    WindowUnavailable = 6,

    /// <summary>Windows rejected the bounded physical-pixel movement.</summary>
    NativeMoveFailed = 7,

    /// <summary>Windows moved the window but rejected the maximize request.</summary>
    NativeMaximizeFailed = 8,
}

/// <summary>Safe native-placement result without platform error details.</summary>
public sealed record WindowPlacementExecutionResult(WindowPlacementExecutionStatus Status);
