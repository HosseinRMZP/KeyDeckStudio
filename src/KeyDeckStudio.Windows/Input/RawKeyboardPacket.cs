namespace KeyDeckStudio.Windows.Input;

/// <summary>
/// A managed, recordable representation of the keyboard portion of a Windows
/// Raw Input message.
/// </summary>
/// <param name="DeviceHandle">The process-local Raw Input device handle.</param>
/// <param name="MakeCode">The hardware scan code reported by the keyboard.</param>
/// <param name="Flags">Raw keyboard flags supplied by Windows.</param>
/// <param name="Reserved">The reserved RAWKEYBOARD field.</param>
/// <param name="VirtualKey">The Windows virtual-key value.</param>
/// <param name="Message">The corresponding keyboard window message.</param>
/// <param name="ExtraInformation">Device-specific extra information.</param>
public readonly record struct RawKeyboardPacket(
    nint DeviceHandle,
    ushort MakeCode,
    RawKeyboardFlagSet Flags,
    ushort Reserved,
    ushort VirtualKey,
    uint Message,
    uint ExtraInformation);

/// <summary>Flags from the Win32 RAWKEYBOARD structure.</summary>
[Flags]
public enum RawKeyboardFlagSet : ushort
{
    /// <summary>The key is being pressed.</summary>
    Make = 0x0000,

    /// <summary>The key is being released.</summary>
    Break = 0x0001,

    /// <summary>The scan code has an E0 prefix.</summary>
    E0 = 0x0002,

    /// <summary>The scan code has an E1 prefix.</summary>
    E1 = 0x0004,
}
