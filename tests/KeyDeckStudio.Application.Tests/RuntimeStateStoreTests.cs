using KeyDeckStudio.Application.Runtime;
using KeyDeckStudio.Core.Input;

namespace KeyDeckStudio.Application.Tests;

public sealed class RuntimeStateStoreTests
{
    private static readonly DateTimeOffset Start = new(2026, 7, 18, 8, 0, 0, TimeSpan.Zero);

    [Fact]
    public void DownAndUpMaintainCurrentPressedStateWithoutHistory()
    {
        var state = new InMemoryRuntimeStateStore();
        var down = CreateEvent(KeyTransition.Down);

        state.ObserveKeyEvent(down);
        state.ObserveKeyEvent(down with { IsRepeat = true });

        var pressed = Assert.Single(state.GetSnapshot().PressedKeys);
        Assert.Equal(down, pressed);
        Assert.Equal(2, state.GetSnapshot().InputSequence);
        Assert.Equal(1, state.GetSnapshot().LastNonRepeatKeyDownSequence);

        state.ObserveKeyEvent(down with { Transition = KeyTransition.Up, IsRepeat = false });

        Assert.Empty(state.GetSnapshot().PressedKeys);
        Assert.Equal(3, state.GetSnapshot().InputSequence);
    }

    [Fact]
    public void RepeatDoesNotReplaceLastNonRepeatKeyDown()
    {
        var state = new InMemoryRuntimeStateStore();
        var down = CreateEvent(KeyTransition.Down);

        state.ObserveKeyEvent(down);
        state.ObserveKeyEvent(down with { VirtualKey = 0x62, IsRepeat = true });

        Assert.Equal(down, state.GetSnapshot().LastNonRepeatKeyDown);
    }

    [Fact]
    public void DisconnectedDeviceCannotLeaveAStuckVisualKey()
    {
        var state = new InMemoryRuntimeStateStore();
        state.ObserveKeyEvent(CreateEvent(KeyTransition.Down));

        state.RetainConnectedDevices(["different-device"]);

        Assert.Empty(state.GetSnapshot().PressedKeys);
    }

    [Fact]
    public void CaptureExpiresAfterFifteenSeconds()
    {
        var clock = new ManualTimeProvider(Start);
        var state = new InMemoryRuntimeStateStore(clock);
        state.SelectDevice("device-a");

        Assert.True(state.BeginCapture());
        Assert.Equal(Start.AddSeconds(15), state.GetSnapshot().CaptureExpiresAt);

        clock.Advance(TimeSpan.FromSeconds(15));

        Assert.False(state.GetSnapshot().IsCaptureActive);
        Assert.Null(state.GetSnapshot().CaptureExpiresAt);
        Assert.False(state.TryCompleteCapture(CreateEvent(KeyTransition.Down)));
    }

    [Fact]
    public void EscapeCancelsCaptureWithoutBecomingCapturedKey()
    {
        var state = new InMemoryRuntimeStateStore();
        state.SelectDevice("device-a");
        Assert.True(state.BeginCapture());

        var consumed = state.TryCompleteCapture(
            CreateEvent(KeyTransition.Down) with { VirtualKey = 0x1B, ScanCode = 0x01 });

        Assert.True(consumed);
        Assert.False(state.GetSnapshot().IsCaptureActive);
        Assert.Null(state.GetSnapshot().CapturedKey);
    }

    private static NormalizedKeyEvent CreateEvent(KeyTransition transition) => new(
        "device-a",
        ScanCode: 0x4F,
        VirtualKey: 0x61,
        IsExtended: false,
        transition,
        KeyModifiers.NumLock,
        IsRepeat: false,
        Start);

    private sealed class ManualTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        private DateTimeOffset _utcNow = utcNow;

        public override DateTimeOffset GetUtcNow() => _utcNow;

        public void Advance(TimeSpan amount) => _utcNow = _utcNow.Add(amount);
    }
}
