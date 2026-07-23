using System.ComponentModel;
using System.Runtime.InteropServices;
using KeyDeckStudio.Core.Displays;

namespace KeyDeckStudio.Windows.Displays;

internal sealed class WindowsDisplayMonitorSource : IWindowsDisplayMonitorSource
{
    private const uint MonitorInfoPrimary = 0x00000001;
    private const uint EffectiveDpi = 0;
    private const int MaximumAdapterCount = 32;
    private const int MaximumChildMonitorCount = 8;

    public IReadOnlyList<WindowsDisplayMonitorRecord> Enumerate()
    {
        var records = new List<WindowsDisplayMonitorRecord>();
        Exception? callbackFailure = null;
        NativeMethods.MonitorEnumProc callback = (monitor, _, _, _) =>
        {
            try
            {
                records.Add(ReadMonitor(monitor));
                if (records.Count > DisplayMonitorSnapshot.MaximumMonitorCount)
                {
                    callbackFailure = new InvalidOperationException(
                        "Windows returned too many active monitors.");
                    return false;
                }

                return true;
            }
            catch (Exception exception) when (exception is
                Win32Exception or
                InvalidOperationException or
                ArgumentException or
                OverflowException)
            {
                callbackFailure = exception;
                return false;
            }
        };

        if (!NativeMethods.EnumDisplayMonitors(nint.Zero, nint.Zero, callback, nint.Zero))
        {
            if (callbackFailure is not null)
            {
                throw new InvalidOperationException(
                    "Windows monitor enumeration failed validation.",
                    callbackFailure);
            }

            throw new Win32Exception(Marshal.GetLastWin32Error());
        }

        if (records.Count > DisplayMonitorSnapshot.MaximumMonitorCount)
        {
            throw new InvalidOperationException("Windows returned too many active monitors.");
        }

        return records.AsReadOnly();
    }

    private static WindowsDisplayMonitorRecord ReadMonitor(nint monitor)
    {
        var monitorInfo = MonitorInfoEx.Create();
        if (!NativeMethods.GetMonitorInfo(monitor, ref monitorInfo))
        {
            throw new Win32Exception(Marshal.GetLastWin32Error());
        }

        var deviceName = monitorInfo.DeviceName.TrimEnd('\0');
        var device = FindMonitorDevice(deviceName);
        var (dpiX, dpiY) = GetDpi(monitor);
        return new WindowsDisplayMonitorRecord(
            device.StableIdentityMaterial,
            deviceName,
            device.FriendlyName,
            ToRectangle(monitorInfo.Monitor),
            ToRectangle(monitorInfo.Work),
            dpiX,
            dpiY,
            (monitorInfo.Flags & MonitorInfoPrimary) != 0);
    }

    private static MonitorDeviceIdentity FindMonitorDevice(string deviceName)
    {
        for (uint adapterIndex = 0; adapterIndex < MaximumAdapterCount; adapterIndex++)
        {
            var adapter = DisplayDevice.Create();
            if (!NativeMethods.EnumDisplayDevices(null, adapterIndex, ref adapter, 0))
            {
                break;
            }

            if (!string.Equals(adapter.DeviceName, deviceName, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            for (uint childIndex = 0; childIndex < MaximumChildMonitorCount; childIndex++)
            {
                var child = DisplayDevice.Create();
                if (!NativeMethods.EnumDisplayDevices(
                        adapter.DeviceName,
                        childIndex,
                        ref child,
                        NativeMethods.GetDeviceInterfaceName))
                {
                    break;
                }

                if (!string.IsNullOrWhiteSpace(child.DeviceId))
                {
                    return new MonitorDeviceIdentity(
                        child.DeviceId,
                        string.IsNullOrWhiteSpace(child.DeviceString)
                            ? "Windows display"
                            : child.DeviceString.Trim());
                }
            }

            throw new InvalidOperationException(
                "Windows did not expose stable identity for an active monitor.");
        }

        throw new InvalidOperationException(
            "Windows did not expose the active monitor adapter.");
    }

    private static (int DpiX, int DpiY) GetDpi(nint monitor)
    {
        try
        {
            var result = NativeMethods.GetDpiForMonitor(
                monitor,
                EffectiveDpi,
                out var dpiX,
                out var dpiY);
            return result == 0 && dpiX is >= 48 and <= 960 && dpiY is >= 48 and <= 960
                ? (checked((int)dpiX), checked((int)dpiY))
                : (96, 96);
        }
        catch (DllNotFoundException)
        {
            return (96, 96);
        }
        catch (EntryPointNotFoundException)
        {
            return (96, 96);
        }
    }

    private static DisplayRectangle ToRectangle(NativeRectangle rectangle) => new(
        rectangle.Left,
        rectangle.Top,
        checked(rectangle.Right - rectangle.Left),
        checked(rectangle.Bottom - rectangle.Top));

    private sealed record MonitorDeviceIdentity(
        string StableIdentityMaterial,
        string FriendlyName);
}

internal static class NativeMethods
{
    internal const uint GetDeviceInterfaceName = 0x00000001;

    internal delegate bool MonitorEnumProc(
        nint monitor,
        nint deviceContext,
        nint monitorRectangle,
        nint applicationData);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool EnumDisplayMonitors(
        nint deviceContext,
        nint clipRectangle,
        MonitorEnumProc callback,
        nint applicationData);

    [DllImport("user32.dll", EntryPoint = "GetMonitorInfoW", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool GetMonitorInfo(
        nint monitor,
        ref MonitorInfoEx monitorInfo);

    [DllImport("user32.dll", EntryPoint = "EnumDisplayDevicesW", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool EnumDisplayDevices(
        string? deviceName,
        uint deviceIndex,
        ref DisplayDevice displayDevice,
        uint flags);

    [DllImport("shcore.dll")]
    internal static extern int GetDpiForMonitor(
        nint monitor,
        uint dpiType,
        out uint dpiX,
        out uint dpiY);
}

[StructLayout(LayoutKind.Sequential)]
internal struct NativeRectangle
{
    internal int Left;
    internal int Top;
    internal int Right;
    internal int Bottom;
}

[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
internal struct MonitorInfoEx
{
    internal uint Size;
    internal NativeRectangle Monitor;
    internal NativeRectangle Work;
    internal uint Flags;

    [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
    internal string DeviceName;

    internal static MonitorInfoEx Create() => new()
    {
        Size = checked((uint)Marshal.SizeOf<MonitorInfoEx>()),
        DeviceName = string.Empty,
    };
}

[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
internal struct DisplayDevice
{
    internal uint Size;

    [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
    internal string DeviceName;

    [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
    internal string DeviceString;

    internal uint StateFlags;

    [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
    internal string DeviceId;

    [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
    internal string DeviceKey;

    internal static DisplayDevice Create() => new()
    {
        Size = checked((uint)Marshal.SizeOf<DisplayDevice>()),
        DeviceName = string.Empty,
        DeviceString = string.Empty,
        DeviceId = string.Empty,
        DeviceKey = string.Empty,
    };
}
