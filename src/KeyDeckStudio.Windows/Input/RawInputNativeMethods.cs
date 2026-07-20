using System.Runtime.InteropServices;

namespace KeyDeckStudio.Windows.Input;

internal static class RawInputNativeMethods
{
    internal const int ErrorInsufficientBuffer = 122;
    internal const uint GidcArrival = 1;
    internal const uint GidcRemoval = 2;
    internal const uint HidUsageGenericKeyboard = 0x06;
    internal const uint HidUsagePageGeneric = 0x01;
    internal const uint RidDeviceInfo = 0x2000000b;
    internal const uint RidDeviceName = 0x20000007;
    internal const uint RidInput = 0x10000003;
    internal const uint RidevDevNotify = 0x00002000;
    internal const uint RidevInputSink = 0x00000100;
    internal const uint RidevRemove = 0x00000001;
    internal const uint RimTypeKeyboard = 1;
    internal const uint RimTypeMouse = 0;
    internal const int WmInput = 0x00ff;
    internal const int WmInputDeviceChange = 0x00fe;

    internal static readonly nint MessageOnlyWindowParent = new(-3);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool RegisterRawInputDevices(
        [In] RawInputDeviceRegistration[] devices,
        uint deviceCount,
        uint structureSize);

    [DllImport("user32.dll", SetLastError = true)]
    internal static extern uint GetRawInputData(
        nint rawInputHandle,
        uint command,
        out RawInput data,
        ref uint size,
        uint headerSize);

    [DllImport("user32.dll", SetLastError = true)]
    internal static extern uint GetRawInputDeviceList(
        [Out] RawInputDeviceList[]? devices,
        ref uint deviceCount,
        uint structureSize);

    [DllImport("user32.dll", EntryPoint = "GetRawInputDeviceInfoW", SetLastError = true)]
    internal static extern uint GetRawInputDeviceInfoSize(
        nint deviceHandle,
        uint command,
        nint data,
        ref uint size);

    [DllImport("user32.dll", EntryPoint = "GetRawInputDeviceInfoW", CharSet = CharSet.Unicode, SetLastError = true)]
    internal static extern uint GetRawInputDeviceInfoName(
        nint deviceHandle,
        uint command,
        [Out] char[] data,
        ref uint size);

    [DllImport("user32.dll", EntryPoint = "GetRawInputDeviceInfoW", SetLastError = true)]
    internal static extern uint GetRawInputDeviceInfo(
        nint deviceHandle,
        uint command,
        ref RawInputDeviceInfo data,
        ref uint size);

    [DllImport("user32.dll")]
    internal static extern short GetKeyState(int virtualKey);
}

[StructLayout(LayoutKind.Sequential)]
internal struct RawInputDeviceRegistration
{
    internal ushort UsagePage;
    internal ushort Usage;
    internal uint Flags;
    internal nint TargetWindow;
}

[StructLayout(LayoutKind.Sequential)]
internal struct RawInputHeader
{
    internal uint Type;
    internal uint Size;
    internal nint Device;
    internal nuint WParam;
}

[StructLayout(LayoutKind.Sequential)]
internal struct RawInputKeyboard
{
    internal ushort MakeCode;
    internal ushort Flags;
    internal ushort Reserved;
    internal ushort VirtualKey;
    internal uint Message;
    internal uint ExtraInformation;
}

[StructLayout(LayoutKind.Explicit)]
internal struct RawInputData
{
    [FieldOffset(0)]
    internal RawInputKeyboard Keyboard;
}

[StructLayout(LayoutKind.Sequential)]
internal struct RawInput
{
    internal RawInputHeader Header;
    internal RawInputData Data;
}

[StructLayout(LayoutKind.Sequential)]
internal struct RawInputDeviceList
{
    internal nint Device;
    internal uint Type;
}

[StructLayout(LayoutKind.Sequential)]
internal struct RawInputDeviceInfoKeyboard
{
    internal uint Type;
    internal uint SubType;
    internal uint KeyboardMode;
    internal uint NumberOfFunctionKeys;
    internal uint NumberOfIndicators;
    internal uint NumberOfKeysTotal;
}

[StructLayout(LayoutKind.Explicit)]
internal struct RawInputDeviceInfoUnion
{
    [FieldOffset(0)]
    internal RawInputDeviceInfoKeyboard Keyboard;
}

[StructLayout(LayoutKind.Sequential)]
internal struct RawInputDeviceInfo
{
    internal uint Size;
    internal uint Type;
    internal RawInputDeviceInfoUnion Data;
}
