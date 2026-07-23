using KeyDeckStudio.Application.Windowing;
using KeyDeckStudio.Core.Windowing;

namespace KeyDeckStudio.Windows.Windowing;

/// <summary>
/// Polls bounded Win32 top-level enumeration for one exact launched process.
/// This adapter is intentionally not registered by the App or Agent.
/// </summary>
public sealed class WindowsTopLevelWindowDiscovery : ITopLevelWindowDiscovery
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(100);
    private readonly IWindowsTopLevelWindowSource source;
    private readonly IWindowDiscoveryScheduler scheduler;
    private readonly EphemeralWindowHandleRegistry registry;

    /// <summary>Initializes the unregistered Windows discovery adapter.</summary>
    public WindowsTopLevelWindowDiscovery()
        : this(
            new WindowsTopLevelWindowSource(),
            new SystemWindowDiscoveryScheduler(),
            new EphemeralWindowHandleRegistry())
    {
    }

    internal WindowsTopLevelWindowDiscovery(
        IWindowsTopLevelWindowSource source,
        IWindowDiscoveryScheduler scheduler,
        EphemeralWindowHandleRegistry registry)
    {
        this.source = source ?? throw new ArgumentNullException(nameof(source));
        this.scheduler = scheduler ?? throw new ArgumentNullException(nameof(scheduler));
        this.registry = registry ?? throw new ArgumentNullException(nameof(registry));
    }

    /// <inheritdoc />
    public async Task<TopLevelWindowSelectionResult> FindSingleAsync(
        TopLevelWindowDiscoveryRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var deadline = scheduler.GetUtcNow() + request.Timeout;
        registry.Clear();
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var records = source.Enumerate(request.Process);
            var mapped = records.Select(record =>
            {
                var token = $"wnd_{Guid.NewGuid():N}";
                return new MappedWindow(
                    new TopLevelWindowCandidate(
                        token,
                        request.Process.ProcessId,
                        request.Process.ProcessStartedAtUtc,
                        record.IsVisible,
                        record.HasOwner,
                        record.IsToolWindow,
                        record.IsCloaked),
                    record.Handle);
            }).ToArray();
            var selection = TopLevelWindowSelector.Select(
                request.Process,
                mapped.Select(candidate => candidate.Candidate));
            if (selection.Status == TopLevelWindowSelectionStatus.Ambiguous)
            {
                registry.Clear();
                return selection;
            }

            if (selection is
                {
                    Status: TopLevelWindowSelectionStatus.Found,
                    Window: not null,
                })
            {
                var selected = mapped.Single(candidate =>
                    ReferenceEquals(candidate.Candidate, selection.Window));
                registry.Replace(selection.Window.WindowToken, selected.Handle);
                return selection;
            }

            var remaining = deadline - scheduler.GetUtcNow();
            if (remaining <= TimeSpan.Zero)
            {
                registry.Clear();
                return new TopLevelWindowSelectionResult(
                    TopLevelWindowSelectionStatus.NotFound,
                    null);
            }

            await scheduler.DelayAsync(
                remaining < PollInterval ? remaining : PollInterval,
                cancellationToken);
        }
    }

    internal bool TryResolveHandle(string windowToken, out nint handle) =>
        registry.TryResolve(windowToken, out handle);

    internal EphemeralWindowHandleRegistry Registry => registry;

    private sealed record MappedWindow(TopLevelWindowCandidate Candidate, nint Handle);
}

internal interface IWindowsTopLevelWindowSource
{
    IReadOnlyList<WindowsTopLevelWindowRecord> Enumerate(LaunchedProcessIdentity process);
}

internal sealed record WindowsTopLevelWindowRecord(
    nint Handle,
    bool IsVisible,
    bool HasOwner,
    bool IsToolWindow,
    bool IsCloaked);

internal interface IWindowDiscoveryScheduler
{
    DateTimeOffset GetUtcNow();

    Task DelayAsync(TimeSpan delay, CancellationToken cancellationToken);
}

internal sealed class SystemWindowDiscoveryScheduler : IWindowDiscoveryScheduler
{
    public DateTimeOffset GetUtcNow() => TimeProvider.System.GetUtcNow();

    public Task DelayAsync(TimeSpan delay, CancellationToken cancellationToken) =>
        Task.Delay(delay, cancellationToken);
}

internal sealed class EphemeralWindowHandleRegistry
{
    private readonly object sync = new();
    private string? token;
    private nint handle;

    internal void Replace(string windowToken, nint windowHandle)
    {
        lock (sync)
        {
            token = windowToken;
            handle = windowHandle;
        }
    }

    internal void Clear()
    {
        lock (sync)
        {
            token = null;
            handle = nint.Zero;
        }
    }

    internal bool TryResolve(string windowToken, out nint windowHandle)
    {
        lock (sync)
        {
            if (token is not null &&
                string.Equals(token, windowToken, StringComparison.Ordinal) &&
                handle != nint.Zero)
            {
                windowHandle = handle;
                return true;
            }

            windowHandle = nint.Zero;
            return false;
        }
    }

    internal bool TryTake(string windowToken, out nint windowHandle)
    {
        lock (sync)
        {
            if (token is not null &&
                string.Equals(token, windowToken, StringComparison.Ordinal) &&
                handle != nint.Zero)
            {
                windowHandle = handle;
                token = null;
                handle = nint.Zero;
                return true;
            }

            windowHandle = nint.Zero;
            return false;
        }
    }
}
