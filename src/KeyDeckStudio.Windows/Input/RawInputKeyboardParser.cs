using System.Runtime.InteropServices;

namespace KeyDeckStudio.Windows.Input;

internal static class RawInputKeyboardParser
{
    internal static bool TryParse(RawInput input, out RawKeyboardPacket packet)
    {
        if (input.Header.Type != RawInputNativeMethods.RimTypeKeyboard
            || input.Header.Size < (uint)Marshal.SizeOf<RawInput>())
        {
            packet = default;
            return false;
        }

        var keyboard = input.Data.Keyboard;
        packet = new RawKeyboardPacket(
            input.Header.Device,
            keyboard.MakeCode,
            (RawKeyboardFlagSet)keyboard.Flags,
            keyboard.Reserved,
            keyboard.VirtualKey,
            keyboard.Message,
            keyboard.ExtraInformation);
        return true;
    }
}
