using System.Runtime.InteropServices;
using KeyDeckStudio.Application.Windowing;
using KeyDeckStudio.Core.Displays;
using KeyDeckStudio.Core.Future;
using KeyDeckStudio.Core.Windowing;

namespace KeyDeckStudio.Windows.Windowing;

/// <summary>
/// Applies one bounded physical-pixel placement through a one-use ephemeral token.
/// This adapter is intentionally unregistered and disabled in production.
/// </summary>
public sealed class WindowsWindowPlacementExecutor : IWindowPlacementExecutor
{
    private readonly EphemeralWindowHandleRegistry registry;
    private readonly IWindowsWindowPlacementNative native;
    private readonly bool isEnabled;

    /// <summary>
    /// Initializes the production-disabled adapter with the discovery instance that owns
    /// its one-use token registry.
    /// </summary>
    public WindowsWindowPlacementExecutor(WindowsTopLevelWindowDiscovery discovery)
        : this(
            (discovery ?? throw new ArgumentNullException(nameof(discovery))).Registry,
            new WindowsWindowPlacementNative(),
            FutureFeatureDefaults.Values[FutureProductFeature.MultiMonitorAutomation])
    {
    }

    internal WindowsWindowPlacementExecutor(
        EphemeralWindowHandleRegistry registry,
        IWindowsWindowPlacementNative native,
        bool isEnabled)
    {
        this.registry = registry ?? throw new ArgumentNullException(nameof(registry));
        this.native = native ?? throw new ArgumentNullException(nameof(native));
        this.isEnabled = isEnabled;
    }

    /// <inheritdoc />
    public Task<WindowPlacementExecutionResult> PlaceAsync(
        WindowPlacementRequest request,
        DisplayMonitorSnapshot currentSnapshot,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(currentSnapshot);
        if (!isEnabled)
        {
            return Result(WindowPlacementExecutionStatus.Disabled);
        }

        var validation = WindowPlacementValidator.Validate(request, currentSnapshot);
        if (validation.Status != WindowPlacementValidationStatus.Ready)
        {
            return Result(validation.Status switch
            {
                WindowPlacementValidationStatus.MonitorSnapshotChanged =>
                    WindowPlacementExecutionStatus.MonitorSnapshotChanged,
                WindowPlacementValidationStatus.MonitorMissing =>
                    WindowPlacementExecutionStatus.MonitorMissing,
                WindowPlacementValidationStatus.BoundsOutsideWorkingArea =>
                    WindowPlacementExecutionStatus.BoundsOutsideWorkingArea,
                _ => WindowPlacementExecutionStatus.NativeMoveFailed,
            });
        }

        cancellationToken.ThrowIfCancellationRequested();
        if (!registry.TryTake(request.WindowToken, out var window))
        {
            return Result(WindowPlacementExecutionStatus.WindowTokenExpired);
        }

        if (!native.IsWindow(window))
        {
            return Result(WindowPlacementExecutionStatus.WindowUnavailable);
        }

        var bounds = validation.EffectiveBounds!.Value;
        if (!native.SetBounds(window, bounds))
        {
            return Result(WindowPlacementExecutionStatus.NativeMoveFailed);
        }

        if (validation.ShouldMaximize && !native.Maximize(window))
        {
            return Result(WindowPlacementExecutionStatus.NativeMaximizeFailed);
        }

        return Result(WindowPlacementExecutionStatus.Placed);
    }

    private static Task<WindowPlacementExecutionResult> Result(
        WindowPlacementExecutionStatus status) =>
        Task.FromResult(new WindowPlacementExecutionResult(status));
}

internal interface IWindowsWindowPlacementNative
{
    bool IsWindow(nint window);

    bool SetBounds(nint window, DisplayRectangle bounds);

    bool Maximize(nint window);
}

internal sealed class WindowsWindowPlacementNative : IWindowsWindowPlacementNative
{
    private const uint NoActivate = 0x0010;
    private const uint NoOwnerZOrder = 0x0200;
    private const uint NoZOrder = 0x0004;
    private const int ShowMaximized = 3;

    public bool IsWindow(nint window) => WindowPlacementNativeMethods.IsWindow(window);

    public bool SetBounds(nint window, DisplayRectangle bounds) =>
        WindowPlacementNativeMethods.SetWindowPos(
            window,
            nint.Zero,
            bounds.X,
            bounds.Y,
            bounds.Width,
            bounds.Height,
            NoActivate | NoOwnerZOrder | NoZOrder);

    public bool Maximize(nint window) =>
        WindowPlacementNativeMethods.ShowWindowAsync(window, ShowMaximized);
}

internal static class WindowPlacementNativeMethods
{
    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool IsWindow(nint window);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool SetWindowPos(
        nint window,
        nint insertAfter,
        int x,
        int y,
        int width,
        int height,
        uint flags);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool ShowWindowAsync(nint window, int command);
}
