using KeyDeckStudio.Core.Displays;
using KeyDeckStudio.Windows.Displays;

namespace KeyDeckStudio.Windows.Tests.Displays;

public sealed class WindowsDisplayMonitorDiscoveryTests
{
    private static readonly DateTimeOffset CapturedAt =
        new(2026, 7, 23, 20, 0, 0, TimeSpan.Zero);

    [Fact]
    public void FingerprintNormalizesPathWithoutReturningIt()
    {
        const string first = @"\\?\DISPLAY#DEL4098#5&abc&0&UID4352";
        const string second = "//?/display#del4098#5&ABC&0&uid4352";

        var firstId = DisplayMonitorFingerprint.Create(first);
        var secondId = DisplayMonitorFingerprint.Create(second);

        Assert.Equal(firstId, secondId);
        Assert.True(DisplayMonitorIdPolicy.Matches(firstId));
        Assert.DoesNotContain("DEL4098", firstId, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task MapsNegativeCoordinatesDpiAndPrimaryWithoutRawIdentity()
    {
        var source = new StubSource(
        [
            Monitor(@"\\?\DISPLAY#PRIMARY", @"\\.\DISPLAY1", "Desk", 0, true, 144),
            Monitor(@"\\?\DISPLAY#SECONDARY", @"\\.\DISPLAY2", "Side", -1920, false, 96),
        ]);
        var discovery = new WindowsDisplayMonitorDiscovery(
            source,
            new FixedTimeProvider(CapturedAt));

        var snapshot = await discovery.CaptureAsync(TestContext.Current.CancellationToken);

        Assert.Equal(CapturedAt, snapshot.CapturedAtUtc);
        Assert.True(snapshot.Monitors[0].IsPrimary);
        Assert.Equal(144, snapshot.Monitors[0].DpiX);
        Assert.Equal(-1920, snapshot.Monitors[1].Bounds.X);
        Assert.All(snapshot.Monitors, monitor =>
            Assert.DoesNotContain(@"\\?\", monitor.MonitorId, StringComparison.Ordinal));
    }

    [Fact]
    public async Task CaptureReadsFreshTopologyEveryTime()
    {
        var source = new SequencedSource(
            [Monitor("hardware-a", @"\\.\DISPLAY1", "Desk", 0, true, 96)],
            [
                Monitor("hardware-a", @"\\.\DISPLAY1", "Desk", 0, true, 96),
                Monitor("hardware-b", @"\\.\DISPLAY2", "Side", 1920, false, 96),
            ]);
        var discovery = new WindowsDisplayMonitorDiscovery(
            source,
            new FixedTimeProvider(CapturedAt));

        var first = await discovery.CaptureAsync(TestContext.Current.CancellationToken);
        var second = await discovery.CaptureAsync(TestContext.Current.CancellationToken);

        Assert.Single(first.Monitors);
        Assert.Equal(2, second.Monitors.Count);
        Assert.Equal(2, source.CallCount);
    }

    [Fact]
    public async Task DuplicateStableIdentityFailsClosed()
    {
        var source = new StubSource(
        [
            Monitor("same-hardware", @"\\.\DISPLAY1", "First", 0, true, 96),
            Monitor("same-hardware", @"\\.\DISPLAY2", "Second", 1920, false, 96),
        ]);
        var discovery = new WindowsDisplayMonitorDiscovery(
            source,
            new FixedTimeProvider(CapturedAt));

        await Assert.ThrowsAsync<ArgumentException>(() =>
            discovery.CaptureAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task PreCanceledCaptureNeverCallsNativeSource()
    {
        var source = new StubSource([]);
        var discovery = new WindowsDisplayMonitorDiscovery(
            source,
            new FixedTimeProvider(CapturedAt));
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAsync<OperationCanceledException>(() =>
            discovery.CaptureAsync(cancellation.Token));

        Assert.Equal(0, source.CallCount);
    }

    private static WindowsDisplayMonitorRecord Monitor(
        string identity,
        string deviceName,
        string friendlyName,
        int x,
        bool primary,
        int dpi) => new(
            identity,
            deviceName,
            friendlyName,
            new DisplayRectangle(x, 0, 1920, 1080),
            new DisplayRectangle(x, 0, 1920, 1040),
            dpi,
            dpi,
            primary);

    private sealed class StubSource(
        IReadOnlyList<WindowsDisplayMonitorRecord> records) : IWindowsDisplayMonitorSource
    {
        private int callCount;

        internal int CallCount => Volatile.Read(ref callCount);

        public IReadOnlyList<WindowsDisplayMonitorRecord> Enumerate()
        {
            Interlocked.Increment(ref callCount);
            return records;
        }
    }

    private sealed class SequencedSource(
        params IReadOnlyList<WindowsDisplayMonitorRecord>[] snapshots)
        : IWindowsDisplayMonitorSource
    {
        private int callCount;

        internal int CallCount => Volatile.Read(ref callCount);

        public IReadOnlyList<WindowsDisplayMonitorRecord> Enumerate()
        {
            var index = Interlocked.Increment(ref callCount) - 1;
            return snapshots[index];
        }
    }

    private sealed class FixedTimeProvider(DateTimeOffset value) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => value;
    }
}
