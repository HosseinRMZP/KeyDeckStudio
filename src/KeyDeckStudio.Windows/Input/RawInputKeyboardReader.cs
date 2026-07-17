using System.Runtime.InteropServices;

namespace KeyDeckStudio.Windows.Input;

internal static class RawInputKeyboardReader
{
    internal static bool TryRead(nint rawInputHandle, out RawKeyboardPacket packet)
    {
        var input = default(RawInput);
        var inputSize = (uint)Marshal.SizeOf<RawInput>();
        var headerSize = (uint)Marshal.SizeOf<RawInputHeader>();
        var result = RawInputNativeMethods.GetRawInputData(
            rawInputHandle,
            RawInputNativeMethods.RidInput,
            out input,
            ref inputSize,
            headerSize);

        if (result == uint.MaxValue || result == 0)
        {
            packet = default;
            return false;
        }

        return RawInputKeyboardParser.TryParse(input, out packet);
    }
}
