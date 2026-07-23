using KeyDeckStudio.Application.Displays;
using KeyDeckStudio.Core.Displays;

namespace KeyDeckStudio.Windows.Displays;

/// <summary>
/// Captures Windows display topology into the strict platform-neutral monitor contract.
/// This adapter is intentionally not registered by the App or Agent.
/// </summary>
public sealed class WindowsDisplayMonitorDiscovery : IDisplayMonitorDiscovery
{
    private readonly IWindowsDisplayMonitorSource source;
    private readonly TimeProvider timeProvider;

    /// <summary>Initializes discovery over the bounded Win32 enumeration source.</summary>
    public WindowsDisplayMonitorDiscovery()
        : this(new WindowsDisplayMonitorSource(), TimeProvider.System)
    {
    }

    internal WindowsDisplayMonitorDiscovery(
        IWindowsDisplayMonitorSource source,
        TimeProvider timeProvider)
    {
        this.source = source ?? throw new ArgumentNullException(nameof(source));
        this.timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
    }

    /// <inheritdoc />
    public Task<DisplayMonitorSnapshot> CaptureAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var records = source.Enumerate();
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(Map(records, timeProvider.GetUtcNow()));
    }

    internal static DisplayMonitorSnapshot Map(
        IReadOnlyList<WindowsDisplayMonitorRecord> records,
        DateTimeOffset capturedAtUtc)
    {
        ArgumentNullException.ThrowIfNull(records);
        if (records.Count > DisplayMonitorSnapshot.MaximumMonitorCount)
        {
            throw new InvalidOperationException("Windows returned too many active monitors.");
        }

        var monitors = records
            .Select(record => new DisplayMonitorDescriptor(
                DisplayMonitorDescriptor.CurrentVersion,
                DisplayMonitorFingerprint.Create(record.StableIdentityMaterial),
                record.DeviceName,
                record.FriendlyName,
                record.Bounds,
                record.WorkingArea,
                record.DpiX,
                record.DpiY,
                record.IsPrimary))
            .OrderByDescending(monitor => monitor.IsPrimary)
            .ThenBy(monitor => monitor.Bounds.X)
            .ThenBy(monitor => monitor.Bounds.Y)
            .ThenBy(monitor => monitor.MonitorId, StringComparer.Ordinal)
            .ToArray();
        return new DisplayMonitorSnapshot(
            DisplayMonitorSnapshot.CurrentVersion,
            monitors,
            capturedAtUtc);
    }
}

internal interface IWindowsDisplayMonitorSource
{
    IReadOnlyList<WindowsDisplayMonitorRecord> Enumerate();
}

internal sealed record WindowsDisplayMonitorRecord(
    string StableIdentityMaterial,
    string DeviceName,
    string FriendlyName,
    DisplayRectangle Bounds,
    DisplayRectangle WorkingArea,
    int DpiX,
    int DpiY,
    bool IsPrimary);
