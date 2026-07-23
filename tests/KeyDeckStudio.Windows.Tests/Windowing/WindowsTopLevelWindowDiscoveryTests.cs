using KeyDeckStudio.Core.Windowing;
using KeyDeckStudio.Windows.Windowing;

namespace KeyDeckStudio.Windows.Tests.Windowing;

public sealed class WindowsTopLevelWindowDiscoveryTests
{
    private static readonly DateTimeOffset StartedAt =
        new(2026, 7, 23, 22, 0, 0, TimeSpan.Zero);
    private static readonly LaunchedProcessIdentity Process =
        new(Guid.Parse("602ec11e-6f23-47d6-a146-0dcbd9db98db"), 4242, StartedAt);

    [Fact]
    public async Task ExactSingleCandidateReturnsOpaqueResolvableToken()
    {
        var source = new StubSource(
        [
            new WindowsTopLevelWindowRecord(new nint(123), true, false, false, false),
        ]);
        var registry = new EphemeralWindowHandleRegistry();
        var discovery = new WindowsTopLevelWindowDiscovery(
            source,
            new FakeScheduler(),
            registry);

        var result = await discovery.FindSingleAsync(Request(), CancellationToken.None);

        var window = Assert.IsType<TopLevelWindowCandidate>(result.Window);
        Assert.Equal(TopLevelWindowSelectionStatus.Found, result.Status);
        Assert.True(EphemeralWindowTokenPolicy.Matches(window.WindowToken));
        Assert.True(discovery.TryResolveHandle(window.WindowToken, out var handle));
        Assert.Equal(new nint(123), handle);
    }

    [Fact]
    public async Task NotFoundPollsUntilBoundedTimeout()
    {
        var source = new StubSource([]);
        var scheduler = new FakeScheduler();
        var discovery = new WindowsTopLevelWindowDiscovery(
            source,
            scheduler,
            new EphemeralWindowHandleRegistry());

        var result = await discovery.FindSingleAsync(
            new TopLevelWindowDiscoveryRequest(Process, TimeSpan.FromMilliseconds(250)),
            CancellationToken.None);

        Assert.Equal(TopLevelWindowSelectionStatus.NotFound, result.Status);
        Assert.Equal(4, source.CallCount);
        Assert.Equal(3, scheduler.DelayCount);
        Assert.Equal(TimeSpan.FromMilliseconds(250), scheduler.Elapsed);
    }

    [Fact]
    public async Task AmbiguousResultReturnsImmediatelyAndPreservesUnrelatedLease()
    {
        var registry = new EphemeralWindowHandleRegistry();
        registry.Replace(
            "wnd_0123456789abcdef0123456789abcdef",
            new nint(99));
        var source = new StubSource(
        [
            new WindowsTopLevelWindowRecord(new nint(1), true, false, false, false),
            new WindowsTopLevelWindowRecord(new nint(2), true, false, false, false),
        ]);
        var scheduler = new FakeScheduler();
        var discovery = new WindowsTopLevelWindowDiscovery(source, scheduler, registry);

        var result = await discovery.FindSingleAsync(Request(), CancellationToken.None);

        Assert.Equal(TopLevelWindowSelectionStatus.Ambiguous, result.Status);
        Assert.Equal(0, scheduler.DelayCount);
        Assert.True(registry.TryResolve(
            "wnd_0123456789abcdef0123456789abcdef",
            out _));
    }

    [Fact]
    public async Task CancellationDuringPollingStopsWithoutAnotherEnumeration()
    {
        using var cancellation = new CancellationTokenSource();
        var scheduler = new FakeScheduler(() => cancellation.Cancel());
        var source = new StubSource([]);
        var discovery = new WindowsTopLevelWindowDiscovery(
            source,
            scheduler,
            new EphemeralWindowHandleRegistry());

        await Assert.ThrowsAsync<OperationCanceledException>(() =>
            discovery.FindSingleAsync(Request(), cancellation.Token));

        Assert.Equal(1, source.CallCount);
        Assert.Equal(1, scheduler.DelayCount);
    }

    [Fact]
    public async Task IneligibleCandidateIsIgnoredUntilEligibleCandidateAppears()
    {
        var source = new SequencedSource(
            [new WindowsTopLevelWindowRecord(new nint(1), false, false, false, false)],
            [new WindowsTopLevelWindowRecord(new nint(2), true, false, false, false)]);
        var scheduler = new FakeScheduler();
        var discovery = new WindowsTopLevelWindowDiscovery(
            source,
            scheduler,
            new EphemeralWindowHandleRegistry());

        var result = await discovery.FindSingleAsync(Request(), CancellationToken.None);

        Assert.Equal(TopLevelWindowSelectionStatus.Found, result.Status);
        Assert.Equal(2, source.CallCount);
        Assert.Equal(1, scheduler.DelayCount);
    }

    private static TopLevelWindowDiscoveryRequest Request() =>
        new(Process, TimeSpan.FromSeconds(1));

    private sealed class StubSource(
        IReadOnlyList<WindowsTopLevelWindowRecord> records) : IWindowsTopLevelWindowSource
    {
        private int callCount;

        internal int CallCount => Volatile.Read(ref callCount);

        public IReadOnlyList<WindowsTopLevelWindowRecord> Enumerate(
            LaunchedProcessIdentity process)
        {
            Interlocked.Increment(ref callCount);
            return records;
        }
    }

    private sealed class SequencedSource(
        params IReadOnlyList<WindowsTopLevelWindowRecord>[] snapshots)
        : IWindowsTopLevelWindowSource
    {
        private int callCount;

        internal int CallCount => Volatile.Read(ref callCount);

        public IReadOnlyList<WindowsTopLevelWindowRecord> Enumerate(
            LaunchedProcessIdentity process)
        {
            var index = Interlocked.Increment(ref callCount) - 1;
            return snapshots[index];
        }
    }

    private sealed class FakeScheduler(Action? beforeDelay = null) : IWindowDiscoveryScheduler
    {
        private DateTimeOffset now = StartedAt;

        internal int DelayCount { get; private set; }

        internal TimeSpan Elapsed => now - StartedAt;

        public DateTimeOffset GetUtcNow() => now;

        public Task DelayAsync(TimeSpan delay, CancellationToken cancellationToken)
        {
            DelayCount++;
            beforeDelay?.Invoke();
            cancellationToken.ThrowIfCancellationRequested();
            now += delay;
            return Task.CompletedTask;
        }
    }
}
