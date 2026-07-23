using System.Collections.ObjectModel;
using System.Text.RegularExpressions;

namespace KeyDeckStudio.Core.Displays;

/// <summary>Immutable current-session metadata for one attached display monitor.</summary>
public sealed class DisplayMonitorDescriptor
{
    /// <summary>Current contract version.</summary>
    public const int CurrentVersion = 1;

    /// <summary>Initializes a strictly validated monitor descriptor.</summary>
    public DisplayMonitorDescriptor(
        int version,
        string monitorId,
        string deviceName,
        string friendlyName,
        DisplayRectangle bounds,
        DisplayRectangle workingArea,
        int dpiX,
        int dpiY,
        bool isPrimary,
        string? alias = null)
    {
        ArgumentOutOfRangeException.ThrowIfNotEqual(version, CurrentVersion);

        if (!DisplayMonitorIdPolicy.Matches(monitorId))
        {
            throw new ArgumentException("The monitor ID is invalid.", nameof(monitorId));
        }

        ValidateText(deviceName, 64, nameof(deviceName));
        ValidateText(friendlyName, 100, nameof(friendlyName));
        if (alias is not null)
        {
            ValidateText(alias, 64, nameof(alias));
        }

        DisplayRectanglePolicy.Validate(bounds, nameof(bounds));
        DisplayRectanglePolicy.Validate(workingArea, nameof(workingArea));
        if (!DisplayRectanglePolicy.Contains(bounds, workingArea))
        {
            throw new ArgumentException(
                "The monitor working area must remain inside its bounds.",
                nameof(workingArea));
        }

        if (dpiX is < 48 or > 960 || dpiY is < 48 or > 960)
        {
            throw new ArgumentOutOfRangeException(nameof(dpiX), "Monitor DPI is outside the supported range.");
        }

        Version = version;
        MonitorId = monitorId;
        DeviceName = deviceName.Trim();
        FriendlyName = friendlyName.Trim();
        Bounds = bounds;
        WorkingArea = workingArea;
        DpiX = dpiX;
        DpiY = dpiY;
        IsPrimary = isPrimary;
        Alias = alias?.Trim();
    }

    /// <summary>Gets the descriptor contract version.</summary>
    public int Version { get; }

    /// <summary>Gets the opaque hash-derived stable identity; never a raw device path.</summary>
    public string MonitorId { get; }

    /// <summary>Gets the current-session platform display name used only by the Windows adapter.</summary>
    public string DeviceName { get; }

    /// <summary>Gets a bounded user-facing platform name.</summary>
    public string FriendlyName { get; }

    /// <summary>Gets the full monitor bounds in virtual-desktop physical pixels.</summary>
    public DisplayRectangle Bounds { get; }

    /// <summary>Gets the taskbar-excluded working area.</summary>
    public DisplayRectangle WorkingArea { get; }

    /// <summary>Gets horizontal effective DPI.</summary>
    public int DpiX { get; }

    /// <summary>Gets vertical effective DPI.</summary>
    public int DpiY { get; }

    /// <summary>Gets whether this is the snapshot's sole primary display.</summary>
    public bool IsPrimary { get; }

    /// <summary>Gets an optional bounded user alias.</summary>
    public string? Alias { get; }

    private static void ValidateText(string? value, int maximumLength, string parameterName)
    {
        if (string.IsNullOrWhiteSpace(value) ||
            value != value.Trim() ||
            value.Length > maximumLength ||
            value.Any(char.IsControl) ||
            !value.IsNormalized())
        {
            throw new ArgumentException("Monitor text metadata is invalid.", parameterName);
        }
    }
}

/// <summary>A bounded virtual-desktop rectangle in physical pixels.</summary>
public readonly record struct DisplayRectangle(int X, int Y, int Width, int Height);

/// <summary>One atomic current-session monitor enumeration.</summary>
public sealed class DisplayMonitorSnapshot
{
    /// <summary>Current snapshot contract version.</summary>
    public const int CurrentVersion = 1;

    /// <summary>Largest accepted attached-monitor set.</summary>
    public const int MaximumMonitorCount = 16;

    /// <summary>Initializes one validated immutable enumeration snapshot.</summary>
    public DisplayMonitorSnapshot(
        int version,
        IEnumerable<DisplayMonitorDescriptor> monitors,
        DateTimeOffset capturedAtUtc)
    {
        ArgumentNullException.ThrowIfNull(monitors);
        ArgumentOutOfRangeException.ThrowIfNotEqual(version, CurrentVersion);

        if (capturedAtUtc == default || capturedAtUtc.Offset != TimeSpan.Zero)
        {
            throw new ArgumentException("A UTC capture timestamp is required.", nameof(capturedAtUtc));
        }

        var snapshot = monitors.ToArray();
        if (snapshot.Length > MaximumMonitorCount ||
            snapshot.Any(monitor => monitor is null) ||
            snapshot.Select(monitor => monitor.MonitorId).Distinct(StringComparer.Ordinal).Count() !=
            snapshot.Length ||
            snapshot.Count(monitor => monitor.IsPrimary) != (snapshot.Length == 0 ? 0 : 1))
        {
            throw new ArgumentException("The monitor snapshot is invalid.", nameof(monitors));
        }

        Version = version;
        Monitors = new ReadOnlyCollection<DisplayMonitorDescriptor>(snapshot);
        CapturedAtUtc = capturedAtUtc;
    }

    /// <summary>Gets the snapshot contract version.</summary>
    public int Version { get; }

    /// <summary>Gets the immutable monitor descriptors.</summary>
    public IReadOnlyList<DisplayMonitorDescriptor> Monitors { get; }

    /// <summary>Gets the UTC instant at which enumeration completed.</summary>
    public DateTimeOffset CapturedAtUtc { get; }
}

/// <summary>Exact monitor target with a fail-closed missing-monitor policy.</summary>
public sealed class DisplayMonitorTarget
{
    /// <summary>Current target contract version.</summary>
    public const int CurrentVersion = 1;

    /// <summary>Initializes an exact fail-closed monitor target.</summary>
    public DisplayMonitorTarget(
        int version,
        string monitorId,
        MissingMonitorBehavior missingBehavior)
    {
        ArgumentOutOfRangeException.ThrowIfNotEqual(version, CurrentVersion);

        if (!DisplayMonitorIdPolicy.Matches(monitorId))
        {
            throw new ArgumentException("The monitor ID is invalid.", nameof(monitorId));
        }

        if (missingBehavior != MissingMonitorBehavior.StopPlan)
        {
            throw new ArgumentOutOfRangeException(nameof(missingBehavior));
        }

        Version = version;
        MonitorId = monitorId;
        MissingBehavior = missingBehavior;
    }

    /// <summary>Gets the target contract version.</summary>
    public int Version { get; }

    /// <summary>Gets the exact opaque monitor identity.</summary>
    public string MonitorId { get; }

    /// <summary>Gets the required missing-monitor behavior.</summary>
    public MissingMonitorBehavior MissingBehavior { get; }
}

/// <summary>Closed behavior when an exact monitor is unavailable.</summary>
public enum MissingMonitorBehavior
{
    /// <summary>Stop without falling back to another display.</summary>
    StopPlan = 0,
}

/// <summary>Closed exact target-resolution outcomes.</summary>
public enum DisplayMonitorTargetResolutionStatus
{
    /// <summary>The exact monitor is present.</summary>
    Resolved = 0,

    /// <summary>The exact monitor is absent; no fallback was selected.</summary>
    Missing = 1,
}

/// <summary>Result of resolving an exact monitor target against one snapshot.</summary>
public sealed record DisplayMonitorTargetResolution(
    DisplayMonitorTargetResolutionStatus Status,
    DisplayMonitorDescriptor? Monitor);

/// <summary>Pure exact-ID resolution; never silently substitutes the primary display.</summary>
public static class DisplayMonitorTargetResolver
{
    /// <summary>Resolves an exact target without primary-monitor fallback.</summary>
    public static DisplayMonitorTargetResolution Resolve(
        DisplayMonitorTarget target,
        DisplayMonitorSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(snapshot);
        var monitor = snapshot.Monitors.SingleOrDefault(candidate =>
            string.Equals(candidate.MonitorId, target.MonitorId, StringComparison.Ordinal));
        return monitor is null
            ? new DisplayMonitorTargetResolution(DisplayMonitorTargetResolutionStatus.Missing, null)
            : new DisplayMonitorTargetResolution(DisplayMonitorTargetResolutionStatus.Resolved, monitor);
    }
}

/// <summary>Compares security-relevant topology while ignoring capture time and labels.</summary>
public static class DisplayMonitorTopologyComparer
{
    /// <summary>
    /// Gets whether both snapshots contain the same exact monitors and physical geometry.
    /// </summary>
    public static bool IsEquivalent(
        DisplayMonitorSnapshot reviewed,
        DisplayMonitorSnapshot current)
    {
        ArgumentNullException.ThrowIfNull(reviewed);
        ArgumentNullException.ThrowIfNull(current);
        if (reviewed.Monitors.Count != current.Monitors.Count)
        {
            return false;
        }

        var currentById = current.Monitors.ToDictionary(
            monitor => monitor.MonitorId,
            StringComparer.Ordinal);
        return reviewed.Monitors.All(monitor =>
            currentById.TryGetValue(monitor.MonitorId, out var candidate) &&
            candidate.Bounds == monitor.Bounds &&
            candidate.WorkingArea == monitor.WorkingArea &&
            candidate.DpiX == monitor.DpiX &&
            candidate.DpiY == monitor.DpiY &&
            candidate.IsPrimary == monitor.IsPrimary);
    }
}

/// <summary>Validates opaque monitor IDs derived from a SHA-256 hardware fingerprint.</summary>
public static partial class DisplayMonitorIdPolicy
{
    /// <summary>Gets whether a value is a canonical opaque monitor ID.</summary>
    public static bool Matches(string? monitorId) =>
        monitorId is not null && MonitorIdPattern().IsMatch(monitorId);

    [GeneratedRegex(@"\Amon_[0-9a-f]{64}\z", RegexOptions.CultureInvariant)]
    private static partial Regex MonitorIdPattern();
}

internal static class DisplayRectanglePolicy
{
    private const int MaximumDimension = 32_768;
    private const int MaximumCoordinateMagnitude = 1_000_000;

    internal static void Validate(DisplayRectangle rectangle, string parameterName)
    {
        if (rectangle.Width is < 1 or > MaximumDimension ||
            rectangle.Height is < 1 or > MaximumDimension ||
            Math.Abs((long)rectangle.X) > MaximumCoordinateMagnitude ||
            Math.Abs((long)rectangle.Y) > MaximumCoordinateMagnitude)
        {
            throw new ArgumentOutOfRangeException(parameterName);
        }
    }

    internal static bool Contains(DisplayRectangle outer, DisplayRectangle inner) =>
        inner.X >= outer.X &&
        inner.Y >= outer.Y &&
        (long)inner.X + inner.Width <= (long)outer.X + outer.Width &&
        (long)inner.Y + inner.Height <= (long)outer.Y + outer.Height;
}
