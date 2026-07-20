using System.Runtime.InteropServices;

namespace KeyDeckStudio.Windows.Input;

/// <summary>Resolves a Raw Input interface to the Windows physical-device container.</summary>
internal static class DeviceContainerIdResolver
{
    private const uint DevicePropertyTypeGuid = 0x0000000d;
    private static readonly nint InvalidDeviceInfoSet = new(-1);
    private static readonly Guid InvalidSystemContainerId = new("00000000-0000-0000-FFFF-FFFFFFFFFFFF");
    private static readonly DevicePropertyKey ContainerIdProperty = new(
        new Guid("8C7ED206-3F8A-4827-B3AB-AE9E1FAEFC6C"),
        2);

    internal static bool TryGetContainerId(string deviceInterfacePath, out Guid containerId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(deviceInterfacePath);
        containerId = Guid.Empty;

        if (TryGetDeviceInstanceFromInterface(deviceInterfacePath, out var deviceInstance) &&
            TryGetContainerId(deviceInstance, out containerId))
        {
            return true;
        }

        if (TryLocateDeviceInstanceFallback(deviceInterfacePath, out deviceInstance) &&
            TryGetContainerId(deviceInstance, out containerId))
        {
            return true;
        }

        return false;
    }

    internal static bool TryExtractDeviceInstanceId(
        string deviceInterfacePath,
        out string? deviceInstanceId)
    {
        ArgumentNullException.ThrowIfNull(deviceInterfacePath);
        var normalized = KeyboardDeviceFingerprint.NormalizeDevicePath(deviceInterfacePath);
        var parts = normalized.Split('#');
        if (parts.Length < 4 ||
            !parts[0].StartsWith(@"\\?\", StringComparison.Ordinal) ||
            parts[0].Length <= 4 ||
            !parts[0][4..].Equals("HID", StringComparison.Ordinal) ||
            string.IsNullOrWhiteSpace(parts[1]) ||
            string.IsNullOrWhiteSpace(parts[2]) ||
            !parts[^1].StartsWith('{') ||
            parts.Take(3).Any(part => part.Any(char.IsControl)))
        {
            deviceInstanceId = null;
            return false;
        }

        deviceInstanceId = $"{parts[0][4..]}\\{parts[1]}\\{parts[2]}";
        return true;
    }

    private static bool TryGetDeviceInstanceFromInterface(
        string deviceInterfacePath,
        out uint deviceInstance)
    {
        deviceInstance = 0;

        var deviceInfoSet = NativeMethods.SetupDiCreateDeviceInfoList(nint.Zero, nint.Zero);
        if (deviceInfoSet == InvalidDeviceInfoSet)
        {
            return false;
        }

        try
        {
            var interfaceData = new DeviceInterfaceData
            {
                Size = (uint)Marshal.SizeOf<DeviceInterfaceData>(),
            };
            if (!NativeMethods.SetupDiOpenDeviceInterface(
                    deviceInfoSet,
                    deviceInterfacePath,
                    0,
                    ref interfaceData))
            {
                return false;
            }

            var deviceInfoData = new DeviceInfoData
            {
                Size = (uint)Marshal.SizeOf<DeviceInfoData>(),
            };
            _ = NativeMethods.SetupDiGetDeviceInterfaceDetail(
                deviceInfoSet,
                ref interfaceData,
                nint.Zero,
                0,
                out _,
                ref deviceInfoData);

            deviceInstance = deviceInfoData.DeviceInstance;
            return deviceInstance != 0;
        }
        finally
        {
            _ = NativeMethods.SetupDiDestroyDeviceInfoList(deviceInfoSet);
        }
    }

    private static bool TryLocateDeviceInstanceFallback(
        string deviceInterfacePath,
        out uint deviceInstance)
    {
        deviceInstance = 0;
        return TryExtractDeviceInstanceId(deviceInterfacePath, out var deviceInstanceId) &&
               NativeMethods.CmLocateDevNode(out deviceInstance, deviceInstanceId!, 0) == 0;
    }

    private static bool TryGetContainerId(uint deviceInstance, out Guid containerId)
    {
        var propertyKey = ContainerIdProperty;
        var propertySize = (uint)Marshal.SizeOf<Guid>();
        if (NativeMethods.CmGetDevNodeProperty(
                deviceInstance,
                ref propertyKey,
                out var propertyType,
                out containerId,
                ref propertySize,
                0) != 0 ||
            propertyType != DevicePropertyTypeGuid ||
            propertySize != Marshal.SizeOf<Guid>() ||
            !IsUsableContainerId(containerId))
        {
            containerId = Guid.Empty;
            return false;
        }

        return true;
    }

    internal static bool IsUsableContainerId(Guid containerId) =>
        containerId != Guid.Empty && containerId != InvalidSystemContainerId;

    private static class NativeMethods
    {
        [DllImport("setupapi.dll", SetLastError = true)]
        internal static extern nint SetupDiCreateDeviceInfoList(nint classGuid, nint parentWindow);

        [DllImport("setupapi.dll", EntryPoint = "SetupDiOpenDeviceInterfaceW", CharSet = CharSet.Unicode, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool SetupDiOpenDeviceInterface(
            nint deviceInfoSet,
            string devicePath,
            uint openFlags,
            ref DeviceInterfaceData deviceInterfaceData);

        [DllImport("setupapi.dll", EntryPoint = "SetupDiGetDeviceInterfaceDetailW", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool SetupDiGetDeviceInterfaceDetail(
            nint deviceInfoSet,
            ref DeviceInterfaceData deviceInterfaceData,
            nint deviceInterfaceDetailData,
            uint deviceInterfaceDetailDataSize,
            out uint requiredSize,
            ref DeviceInfoData deviceInfoData);

        [DllImport("cfgmgr32.dll", EntryPoint = "CM_Get_DevNode_PropertyW")]
        internal static extern uint CmGetDevNodeProperty(
            uint deviceInstance,
            ref DevicePropertyKey propertyKey,
            out uint propertyType,
            out Guid propertyBuffer,
            ref uint propertyBufferSize,
            uint flags);

        [DllImport("cfgmgr32.dll", EntryPoint = "CM_Locate_DevNodeW", CharSet = CharSet.Unicode)]
        internal static extern uint CmLocateDevNode(
            out uint deviceInstance,
            string deviceInstanceId,
            uint flags);

        [DllImport("setupapi.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool SetupDiDestroyDeviceInfoList(nint deviceInfoSet);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DeviceInterfaceData
    {
        internal uint Size;
        internal Guid InterfaceClassGuid;
        internal uint Flags;
        internal nuint Reserved;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DeviceInfoData
    {
        internal uint Size;
        internal Guid ClassGuid;
        internal uint DeviceInstance;
        internal nuint Reserved;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DevicePropertyKey(Guid formatId, uint propertyId)
    {
        internal Guid FormatId = formatId;
        internal uint PropertyId = propertyId;
    }
}
