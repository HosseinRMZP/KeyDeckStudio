using KeyDeckStudio.Core.Input;
using KeyDeckStudio.Windows.Input;

namespace KeyDeckStudio.Windows.Tests.Input;

public sealed class RawKeyboardNormalizerTests
{
    private static readonly DateTimeOffset RecordedAt = new(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);

    [Theory]
    [InlineData(0x02, 0x0031, 0x0000, 0x0100, false, KeyTransition.Down)]
    [InlineData(0x4f, 0x0061, 0x0000, 0x0100, false, KeyTransition.Down)]
    [InlineData(0x1c, 0x000d, 0x0002, 0x0100, true, KeyTransition.Down)]
    [InlineData(0x35, 0x006f, 0x0003, 0x0101, true, KeyTransition.Up)]
    public void TryNormalizeRecordedVectorsPreserveScanAndExtendedIdentity(
        int makeCode,
        int virtualKey,
        int flags,
        int message,
        bool expectedExtended,
        KeyTransition expectedTransition)
    {
        var normalizer = new RawKeyboardNormalizer();
        var packet = RecordedPacket(
            checked((ushort)makeCode),
            checked((ushort)virtualKey),
            (RawKeyboardFlagSet)checked((ushort)flags),
            checked((uint)message));

        var parsed = normalizer.TryNormalize(
            packet,
            "kbd_recorded",
            RecordedAt,
            numLockEnabled: false,
            out var keyEvent);

        Assert.True(parsed);
        Assert.Equal("kbd_recorded", keyEvent.DeviceId);
        Assert.Equal(checked((ushort)makeCode), keyEvent.ScanCode);
        Assert.Equal(checked((ushort)virtualKey), keyEvent.VirtualKey);
        Assert.Equal(expectedExtended, keyEvent.IsExtended);
        Assert.Equal(expectedTransition, keyEvent.Transition);
        Assert.Equal(RecordedAt, keyEvent.Timestamp);
        Assert.False(keyEvent.IsRepeat);
    }

    [Fact]
    public void TryNormalizeDetectsRepeatUntilMatchingBreakPacket()
    {
        var normalizer = new RawKeyboardNormalizer();
        var down = RecordedPacket(0x4f, 0x61, RawKeyboardFlagSet.Make, 0x0100);
        var up = RecordedPacket(0x4f, 0x61, RawKeyboardFlagSet.Break, 0x0101);

        Assert.True(normalizer.TryNormalize(down, "kbd_a", RecordedAt, false, out var first));
        Assert.True(normalizer.TryNormalize(down, "kbd_a", RecordedAt, false, out var repeat));
        Assert.True(normalizer.TryNormalize(up, "kbd_a", RecordedAt, false, out var release));
        Assert.True(normalizer.TryNormalize(down, "kbd_a", RecordedAt, false, out var afterRelease));

        Assert.False(first.IsRepeat);
        Assert.True(repeat.IsRepeat);
        Assert.False(release.IsRepeat);
        Assert.False(afterRelease.IsRepeat);
    }

    [Fact]
    public void TryNormalizeTracksModifiersPerDevice()
    {
        var normalizer = new RawKeyboardNormalizer();
        var controlDown = RecordedPacket(0x1d, 0x11, RawKeyboardFlagSet.Make, 0x0100);
        var f12Down = RecordedPacket(0x58, 0x7b, RawKeyboardFlagSet.Make, 0x0100);

        Assert.True(normalizer.TryNormalize(controlDown, "kbd_a", RecordedAt, false, out var controlEvent));
        Assert.True(normalizer.TryNormalize(f12Down, "kbd_a", RecordedAt, false, out var sameDeviceEvent));
        Assert.True(normalizer.TryNormalize(f12Down, "kbd_b", RecordedAt, false, out var otherDeviceEvent));

        Assert.Equal((ushort)0xa2, controlEvent.VirtualKey);
        Assert.True(controlEvent.Modifiers.HasFlag(KeyModifiers.Control));
        Assert.True(sameDeviceEvent.Modifiers.HasFlag(KeyModifiers.Control));
        Assert.False(otherDeviceEvent.Modifiers.HasFlag(KeyModifiers.Control));
    }

    [Fact]
    public void TryNormalizeIgnoresKeyboardOverrunMarker()
    {
        var normalizer = new RawKeyboardNormalizer();
        var overrun = RecordedPacket(0, 0xff, RawKeyboardFlagSet.Make, 0x0100);

        var parsed = normalizer.TryNormalize(overrun, "kbd_a", RecordedAt, false, out _);

        Assert.False(parsed);
    }

    [Fact]
    public void TryNormalizeDownOnlyStormResetsAtBoundAndKeepsModifierWorkConstant()
    {
        var normalizer = new RawKeyboardNormalizer();
        var controlDown = RecordedPacket(0x1d, 0x11, RawKeyboardFlagSet.Make, 0x0100);
        Assert.True(normalizer.TryNormalize(controlDown, "kbd_a", RecordedAt, false, out _));

        NormalizedKeyEvent lastEvent = default;
        for (var index = 0; index < RawKeyboardNormalizer.MaximumPressedKeysPerDevice; index++)
        {
            var packet = RecordedPacket(
                checked((ushort)(index + 1)),
                checked((ushort)(0x0200 + index)),
                RawKeyboardFlagSet.Make,
                0x0100);
            Assert.True(normalizer.TryNormalize(packet, "kbd_a", RecordedAt, false, out lastEvent));
        }

        Assert.False(lastEvent.IsRepeat);
        Assert.False(lastEvent.Modifiers.HasFlag(KeyModifiers.Control));
    }

    private static RawKeyboardPacket RecordedPacket(
        ushort makeCode,
        ushort virtualKey,
        RawKeyboardFlagSet flags,
        uint message) =>
        new(
            (nint)0x1234,
            makeCode,
            flags,
            0,
            virtualKey,
            message,
            0);
}
