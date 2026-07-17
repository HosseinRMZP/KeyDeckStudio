using System.Buffers.Binary;
using System.Runtime.InteropServices;
using KeyDeckStudio.Windows.Input;

namespace KeyDeckStudio.Windows.Tests.Input;

public sealed class RawInputAbiTests
{
    [Fact]
    public void NativeStructLayoutsMatchWindowsX64Abi()
    {
        Assert.Equal(8, nint.Size);
        Assert.Equal(24, Marshal.SizeOf<RawInputHeader>());
        Assert.Equal(16, Marshal.SizeOf<RawInputKeyboard>());
        Assert.Equal(40, Marshal.SizeOf<RawInput>());
        Assert.Equal(16, Marshal.SizeOf<RawInputDeviceRegistration>());
        Assert.Equal(16, Marshal.SizeOf<RawInputDeviceList>());
        Assert.Equal(32, Marshal.SizeOf<RawInputDeviceInfo>());
        Assert.Equal((nint)24, Marshal.OffsetOf<RawInput>(nameof(RawInput.Data)));
    }

    [Fact]
    public void TryParseReadsRecordedX64RawKeyboardBytes()
    {
        Span<byte> recorded = stackalloc byte[40];
        BinaryPrimitives.WriteUInt32LittleEndian(recorded[0..4], RawInputNativeMethods.RimTypeKeyboard);
        BinaryPrimitives.WriteUInt32LittleEndian(recorded[4..8], 40);
        BinaryPrimitives.WriteInt64LittleEndian(recorded[8..16], 0x1234);
        BinaryPrimitives.WriteUInt16LittleEndian(recorded[24..26], 0x1c);
        BinaryPrimitives.WriteUInt16LittleEndian(recorded[26..28], (ushort)RawKeyboardFlagSet.E0);
        BinaryPrimitives.WriteUInt16LittleEndian(recorded[28..30], 0);
        BinaryPrimitives.WriteUInt16LittleEndian(recorded[30..32], 0x0d);
        BinaryPrimitives.WriteUInt32LittleEndian(recorded[32..36], 0x0100);
        BinaryPrimitives.WriteUInt32LittleEndian(recorded[36..40], 0xfeedbeef);
        var nativeInput = MemoryMarshal.Read<RawInput>(recorded);

        var parsed = RawInputKeyboardParser.TryParse(nativeInput, out var packet);

        Assert.True(parsed);
        Assert.Equal((nint)0x1234, packet.DeviceHandle);
        Assert.Equal((ushort)0x1c, packet.MakeCode);
        Assert.Equal(RawKeyboardFlagSet.E0, packet.Flags);
        Assert.Equal((ushort)0x0d, packet.VirtualKey);
        Assert.Equal(0x0100u, packet.Message);
        Assert.Equal(0xfeedbeefu, packet.ExtraInformation);
    }
}
