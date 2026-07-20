using System.ComponentModel;
using System.Runtime.InteropServices;
using KeyDeckStudio.Core.Input;

namespace KeyDeckStudio.Windows.Input;

internal static class RawInputKeyboardEnumerator
{
    private const uint MaximumReasonableDeviceCount = 4096;
    private const uint MaximumReasonableDevicePathLength = 32768;

    internal static IReadOnlyList<RawInputKeyboardDevice> Enumerate()
    {
        var nativeDevices = GetNativeDeviceList();
        var keyboards = new List<RawInputKeyboardDevice>(nativeDevices.Length);
        var observedAt = DateTimeOffset.UtcNow;
        var mouseContainerIds = GetMouseContainerIds(nativeDevices);

        foreach (var nativeDevice in nativeDevices)
        {
            if (nativeDevice.Type != RawInputNativeMethods.RimTypeKeyboard)
            {
                continue;
            }

            var devicePath = TryGetDevicePath(nativeDevice.Device);
            if (string.IsNullOrWhiteSpace(devicePath))
            {
                continue;
            }

            _ = KeyboardDeviceFingerprint.TryExtractVendorAndProductIds(
                devicePath,
                out var vendorId,
                out var productId);

            var instanceComponent = KeyboardDeviceFingerprint.TryExtractInstanceComponent(devicePath);
            var serialNumber = IsLikelyHardwareSerial(instanceComponent) ? instanceComponent : null;
            var info = TryGetKeyboardInfo(nativeDevice.Device);
            var keyboardType = info is null
                ? "Windows keyboard"
                : $"Windows keyboard type {info.Value.Type}, subtype {info.Value.SubType}";
            var displayName = vendorId != 0 || productId != 0
                ? $"Keyboard VID_{vendorId:X4} PID_{productId:X4}"
                : "Windows keyboard";
            var id = KeyboardDeviceFingerprint.Create(devicePath, vendorId, productId, serialNumber);
            Guid? containerId = DeviceContainerIdResolver.TryGetContainerId(devicePath, out var resolvedContainerId)
                ? resolvedContainerId
                : null;
            var isAuxiliary = IsAuxiliaryKeyboard(
                containerId,
                mouseContainerIds,
                IsAuxiliarySoftwareKeyboard(devicePath));
            var device = new KeyboardDevice(
                id,
                devicePath,
                displayName,
                vendorId,
                productId,
                serialNumber,
                keyboardType,
                observedAt,
                isConnected: true,
                isAuxiliary: isAuxiliary);
            keyboards.Add(new RawInputKeyboardDevice(nativeDevice.Device, device, containerId));
        }

        return keyboards;
    }

    private static HashSet<Guid> GetMouseContainerIds(IReadOnlyList<RawInputDeviceList> nativeDevices)
    {
        var result = new HashSet<Guid>();
        foreach (var nativeDevice in nativeDevices)
        {
            if (nativeDevice.Type != RawInputNativeMethods.RimTypeMouse)
            {
                continue;
            }

            var devicePath = TryGetDevicePath(nativeDevice.Device);
            if (!string.IsNullOrWhiteSpace(devicePath) &&
                DeviceContainerIdResolver.TryGetContainerId(devicePath, out var containerId))
            {
                result.Add(containerId);
            }
        }

        return result;
    }

    private static RawInputDeviceList[] GetNativeDeviceList()
    {
        var structureSize = (uint)Marshal.SizeOf<RawInputDeviceList>();

        for (var attempt = 0; attempt < 3; attempt++)
        {
            uint deviceCount = 0;
            var probeResult = RawInputNativeMethods.GetRawInputDeviceList(
                null,
                ref deviceCount,
                structureSize);
            if (probeResult == uint.MaxValue)
            {
                throw new Win32Exception(Marshal.GetLastWin32Error(), "Unable to count Raw Input devices.");
            }

            if (deviceCount == 0)
            {
                return [];
            }

            if (deviceCount > MaximumReasonableDeviceCount)
            {
                throw new InvalidOperationException($"Windows reported an unreasonable Raw Input device count: {deviceCount}.");
            }

            var devices = new RawInputDeviceList[checked((int)deviceCount)];
            var requestedCount = deviceCount;
            var result = RawInputNativeMethods.GetRawInputDeviceList(
                devices,
                ref requestedCount,
                structureSize);
            if (result != uint.MaxValue)
            {
                return result == devices.Length
                    ? devices
                    : devices[..checked((int)result)];
            }

            if (Marshal.GetLastWin32Error() != RawInputNativeMethods.ErrorInsufficientBuffer)
            {
                throw new Win32Exception(Marshal.GetLastWin32Error(), "Unable to enumerate Raw Input devices.");
            }
        }

        throw new Win32Exception(
            RawInputNativeMethods.ErrorInsufficientBuffer,
            "The Raw Input device list changed repeatedly while it was being enumerated.");
    }

    private static string? TryGetDevicePath(nint deviceHandle)
    {
        uint characterCount = 0;
        var probeResult = RawInputNativeMethods.GetRawInputDeviceInfoSize(
            deviceHandle,
            RawInputNativeMethods.RidDeviceName,
            nint.Zero,
            ref characterCount);
        if (probeResult == uint.MaxValue
            || characterCount == 0
            || characterCount > MaximumReasonableDevicePathLength)
        {
            return null;
        }

        var buffer = new char[checked((int)characterCount)];
        var result = RawInputNativeMethods.GetRawInputDeviceInfoName(
            deviceHandle,
            RawInputNativeMethods.RidDeviceName,
            buffer,
            ref characterCount);
        if (result == uint.MaxValue)
        {
            return null;
        }

        var copiedCharacters = Math.Min(checked((int)result), buffer.Length);
        return new string(buffer, 0, copiedCharacters).TrimEnd('\0');
    }

    private static RawInputDeviceInfoKeyboard? TryGetKeyboardInfo(nint deviceHandle)
    {
        var info = new RawInputDeviceInfo
        {
            Size = (uint)Marshal.SizeOf<RawInputDeviceInfo>(),
        };
        var size = info.Size;
        var result = RawInputNativeMethods.GetRawInputDeviceInfo(
            deviceHandle,
            RawInputNativeMethods.RidDeviceInfo,
            ref info,
            ref size);

        return result == uint.MaxValue || info.Type != RawInputNativeMethods.RimTypeKeyboard
            ? null
            : info.Data.Keyboard;
    }

    private static bool IsLikelyHardwareSerial(string? instanceComponent) =>
        !string.IsNullOrWhiteSpace(instanceComponent)
        && !instanceComponent.Contains('&', StringComparison.Ordinal);

    internal static bool IsAuxiliarySoftwareKeyboard(string devicePath)
    {
        var normalized = KeyboardDeviceFingerprint.NormalizeDevicePath(devicePath);
        return normalized.StartsWith(@"\\?\ROOT#RDP_KBD#", StringComparison.Ordinal) ||
               normalized.StartsWith(@"\\?\ROOT#TERMINPUT#", StringComparison.Ordinal);
    }

    internal static bool IsAuxiliaryKeyboard(
        Guid? keyboardContainerId,
        IReadOnlySet<Guid> mouseContainerIds,
        bool isKnownSoftwareKeyboard)
    {
        ArgumentNullException.ThrowIfNull(mouseContainerIds);
        return isKnownSoftwareKeyboard ||
               keyboardContainerId is { } containerId && mouseContainerIds.Contains(containerId);
    }
}
