using KeyDeckStudio.Windows.Input;

namespace KeyDeckStudio.Windows.Tests.Input;

public sealed class NumpadDistinctionTests
{
    [Fact]
    public void NumberRowOneAndNumpadOneHaveDifferentScanCodes()
    {
        var normalizer = new RawKeyboardNormalizer();
        var numberRowOne = Packet(makeCode: 0x02, virtualKey: 0x31, flags: RawKeyboardFlagSet.Make);
        var numpadOne = Packet(makeCode: 0x4f, virtualKey: 0x61, flags: RawKeyboardFlagSet.Make);

        Assert.True(normalizer.TryNormalize(numberRowOne, "kbd", DateTimeOffset.UnixEpoch, false, out var mainEvent));
        Assert.True(normalizer.TryNormalize(numpadOne, "kbd", DateTimeOffset.UnixEpoch, false, out var numpadEvent));

        Assert.NotEqual(mainEvent.ScanCode, numpadEvent.ScanCode);
        Assert.NotEqual(mainEvent.VirtualKey, numpadEvent.VirtualKey);
        Assert.False(mainEvent.IsExtended);
        Assert.False(numpadEvent.IsExtended);
    }

    [Fact]
    public void MainEnterAndNumpadEnterAreSeparatedByExtendedFlag()
    {
        var normalizer = new RawKeyboardNormalizer();
        var mainEnter = Packet(makeCode: 0x1c, virtualKey: 0x0d, flags: RawKeyboardFlagSet.Make);
        var numpadEnter = Packet(makeCode: 0x1c, virtualKey: 0x0d, flags: RawKeyboardFlagSet.E0);

        Assert.True(normalizer.TryNormalize(mainEnter, "kbd", DateTimeOffset.UnixEpoch, false, out var mainEvent));
        Assert.True(normalizer.TryNormalize(numpadEnter, "kbd", DateTimeOffset.UnixEpoch, false, out var numpadEvent));

        Assert.Equal(mainEvent.ScanCode, numpadEvent.ScanCode);
        Assert.Equal(mainEvent.VirtualKey, numpadEvent.VirtualKey);
        Assert.False(mainEvent.IsExtended);
        Assert.True(numpadEvent.IsExtended);
        Assert.False(mainEvent.IsRepeat);
        Assert.False(numpadEvent.IsRepeat);
    }

    [Fact]
    public void NumpadOneAndExtendedEndRemainDistinctWithSamePhysicalScanCode()
    {
        var normalizer = new RawKeyboardNormalizer();
        var numpadOne = Packet(makeCode: 0x4f, virtualKey: 0x61, flags: RawKeyboardFlagSet.Make);
        var extendedEnd = Packet(makeCode: 0x4f, virtualKey: 0x23, flags: RawKeyboardFlagSet.E0);

        Assert.True(normalizer.TryNormalize(numpadOne, "kbd", DateTimeOffset.UnixEpoch, true, out var numpadEvent));
        Assert.True(normalizer.TryNormalize(extendedEnd, "kbd", DateTimeOffset.UnixEpoch, true, out var endEvent));

        Assert.Equal(numpadEvent.ScanCode, endEvent.ScanCode);
        Assert.NotEqual(numpadEvent.VirtualKey, endEvent.VirtualKey);
        Assert.False(numpadEvent.IsExtended);
        Assert.True(endEvent.IsExtended);
    }

    private static RawKeyboardPacket Packet(
        ushort makeCode,
        ushort virtualKey,
        RawKeyboardFlagSet flags) =>
        new(
            (nint)42,
            makeCode,
            flags,
            0,
            virtualKey,
            0x0100,
            0);
}
