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
                registry.Register(selection.Window.WindowToken, selected.Handle);
                return selection;
            }

            var remaining = deadline - scheduler.GetUtcNow();
            if (remaining <= TimeSpan.Zero)
            {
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
    internal const int MaximumEntryCount = 4;
    internal static readonly TimeSpan EntryLifetime = TimeSpan.FromSeconds(30);

    private readonly object sync = new();
    private readonly Dictionary<string, Entry> entries = new(StringComparer.Ordinal);
    private readonly Func<DateTimeOffset> getUtcNow;

    internal EphemeralWindowHandleRegistry()
        : this(() => TimeProvider.System.GetUtcNow())
    {
    }

    internal EphemeralWindowHandleRegistry(Func<DateTimeOffset> getUtcNow)
    {
        this.getUtcNow = getUtcNow ?? throw new ArgumentNullException(nameof(getUtcNow));
    }

    internal void Replace(string windowToken, nint windowHandle)
    {
        lock (sync)
        {
            entries.Clear();
            RegisterUnsafe(windowToken, windowHandle, getUtcNow());
        }
    }

    internal void Register(string windowToken, nint windowHandle)
    {
        lock (sync)
        {
            var now = getUtcNow();
            PruneExpiredUnsafe(now);
            RegisterUnsafe(windowToken, windowHandle, now);
        }
    }

    internal void Clear()
    {
        lock (sync)
        {
            entries.Clear();
        }
    }

    internal bool TryResolve(string windowToken, out nint windowHandle)
    {
        lock (sync)
        {
            PruneExpiredUnsafe(getUtcNow());
            if (entries.TryGetValue(windowToken, out var entry))
            {
                windowHandle = entry.Handle;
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
            PruneExpiredUnsafe(getUtcNow());
            if (entries.Remove(windowToken, out var entry))
            {
                windowHandle = entry.Handle;
                return true;
            }

            windowHandle = nint.Zero;
            return false;
        }
    }

    private void RegisterUnsafe(
        string windowToken,
        nint windowHandle,
        DateTimeOffset registeredAtUtc)
    {
        if (!EphemeralWindowTokenPolicy.Matches(windowToken) || windowHandle == nint.Zero)
        {
            throw new ArgumentException("A valid token and non-zero window handle are required.");
        }

        if (!entries.ContainsKey(windowToken) && entries.Count >= MaximumEntryCount)
        {
            var oldest = entries.MinBy(pair => pair.Value.RegisteredAtUtc).Key;
            entries.Remove(oldest);
        }

        entries[windowToken] = new Entry(windowHandle, registeredAtUtc);
    }

    private void PruneExpiredUnsafe(DateTimeOffset now)
    {
        foreach (var token in entries
                     .Where(pair => now - pair.Value.RegisteredAtUtc >= EntryLifetime)
                     .Select(pair => pair.Key)
                     .ToArray())
        {
            entries.Remove(token);
        }
    }

    private sealed record Entry(nint Handle, DateTimeOffset RegisteredAtUtc);
}
