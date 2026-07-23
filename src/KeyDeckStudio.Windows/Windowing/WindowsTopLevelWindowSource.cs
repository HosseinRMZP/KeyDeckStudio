using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using KeyDeckStudio.Core.Windowing;

namespace KeyDeckStudio.Windows.Windowing;

internal sealed class WindowsTopLevelWindowSource : IWindowsTopLevelWindowSource
{
    private const int MaximumCandidateCount = 64;
    private const uint GetWindowOwner = 4;
    private const long ToolWindowStyle = 0x00000080L;
    private const uint DwmWindowAttributeCloaked = 14;

    public IReadOnlyList<WindowsTopLevelWindowRecord> Enumerate(
        LaunchedProcessIdentity process)
    {
        ArgumentNullException.ThrowIfNull(process);
        if (!MatchesExactProcess(process))
        {
            return [];
        }

        var records = new List<WindowsTopLevelWindowRecord>();
        Exception? callbackFailure = null;
        NativeWindowMethods.EnumWindowsProc callback = (window, applicationData) =>
        {
            try
            {
                _ = applicationData;
                _ = NativeWindowMethods.GetWindowThreadProcessId(window, out var processId);
                if (processId != checked((uint)process.ProcessId))
                {
                    return true;
                }

                records.Add(new WindowsTopLevelWindowRecord(
                    window,
                    NativeWindowMethods.IsWindowVisible(window),
                    NativeWindowMethods.GetWindow(window, GetWindowOwner) != nint.Zero,
                    (NativeWindowMethods.GetExtendedStyle(window) & ToolWindowStyle) != 0,
                    IsCloaked(window)));
                if (records.Count > MaximumCandidateCount)
                {
                    callbackFailure = new InvalidOperationException(
                        "Windows returned too many candidate windows.");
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

        if (!NativeWindowMethods.EnumWindows(callback, nint.Zero))
        {
            if (callbackFailure is not null)
            {
                throw new InvalidOperationException(
                    "Windows top-level enumeration failed validation.",
                    callbackFailure);
            }

            throw new Win32Exception(Marshal.GetLastWin32Error());
        }

        return records.AsReadOnly();
    }

    private static bool MatchesExactProcess(LaunchedProcessIdentity expected)
    {
        try
        {
            using var process = Process.GetProcessById(expected.ProcessId);
            return process.StartTime.ToUniversalTime() ==
                expected.ProcessStartedAtUtc.UtcDateTime;
        }
        catch (Exception exception) when (exception is
            ArgumentException or
            InvalidOperationException or
            NotSupportedException or
            Win32Exception)
        {
            return false;
        }
    }

    private static bool IsCloaked(nint window)
    {
        var cloaked = 0;
        var result = NativeWindowMethods.DwmGetWindowAttribute(
            window,
            DwmWindowAttributeCloaked,
            ref cloaked,
            checked((uint)sizeof(int)));
        return result != 0 || cloaked != 0;
    }
}

internal static class NativeWindowMethods
{
    internal delegate bool EnumWindowsProc(nint window, nint applicationData);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool EnumWindows(
        EnumWindowsProc callback,
        nint applicationData);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool IsWindowVisible(nint window);

    [DllImport("user32.dll")]
    internal static extern nint GetWindow(nint window, uint command);

    [DllImport("user32.dll", SetLastError = true)]
    internal static extern uint GetWindowThreadProcessId(
        nint window,
        out uint processId);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW", SetLastError = true)]
    private static extern nint GetWindowLongPtr64(nint window, int index);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongW", SetLastError = true)]
    private static extern int GetWindowLong32(nint window, int index);

    [DllImport("dwmapi.dll")]
    internal static extern int DwmGetWindowAttribute(
        nint window,
        uint attribute,
        ref int value,
        uint valueSize);

    internal static long GetExtendedStyle(nint window)
    {
        Marshal.SetLastPInvokeError(0);
        var style = nint.Size == 8
            ? GetWindowLongPtr64(window, -20).ToInt64()
            : GetWindowLong32(window, -20);
        var error = Marshal.GetLastPInvokeError();
        if (style == 0 && error != 0)
        {
            throw new Win32Exception(error);
        }

        return style;
    }
}
