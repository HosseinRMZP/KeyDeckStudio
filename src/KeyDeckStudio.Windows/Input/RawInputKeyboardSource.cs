using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Threading.Channels;
using System.Windows.Interop;
using System.Windows.Threading;
using KeyDeckStudio.Core.Input;

namespace KeyDeckStudio.Windows.Input;

/// <summary>
/// Owns a message-only WPF window that receives per-device Raw Input keyboard events.
/// The window callback performs only native packet decoding, normalization, and a
/// non-blocking write to the caller-provided channel.
/// </summary>
[SupportedOSPlatform("windows10.0.22000")]
public sealed class RawInputKeyboardSource : IAsyncDisposable
{
    private const int VirtualKeyNumLock = 0x90;

    private readonly ChannelWriter<NormalizedKeyEvent> _eventWriter;
    private readonly RawInputDeviceHandleMap _deviceHandleMap = new();
    private readonly RawKeyboardNormalizer _normalizer = new();
    private readonly SemaphoreSlim _lifecycleGate = new(1, 1);
    private readonly Channel<bool> _refreshRequests = Channel.CreateBounded<bool>(
        new BoundedChannelOptions(1)
        {
            AllowSynchronousContinuations = false,
            FullMode = BoundedChannelFullMode.DropWrite,
            SingleReader = true,
            SingleWriter = false,
        });

    private IReadOnlyList<KeyboardDevice> _devices = Array.Empty<KeyboardDevice>();
    private CancellationTokenSource? _lifetimeCancellation;
    private Dispatcher? _dispatcher;
    private Task? _refreshWorker;
    private Thread? _windowThread;
    private Task _windowCompletion = Task.CompletedTask;
    private bool _isStarted;
    private bool _isDisposed;
    private int _isRegistered;
    private long _droppedEventCount;
    private string? _preferredDeviceId;

    /// <summary>Initializes a Raw Input source that writes into a bounded channel.</summary>
    /// <param name="eventWriter">
    /// The writer for a bounded channel. Backpressure never blocks the message callback;
    /// events are counted and dropped when <c>TryWrite</c> fails.
    /// </param>
    public RawInputKeyboardSource(ChannelWriter<NormalizedKeyEvent> eventWriter)
    {
        ArgumentNullException.ThrowIfNull(eventWriter);
        _eventWriter = eventWriter;
    }

    /// <summary>Raised after a complete keyboard enumeration finishes off the window callback.</summary>
    public event EventHandler<KeyboardDevicesChangedEventArgs>? DevicesChanged;

    /// <summary>Raised when an automatic background enumeration fails.</summary>
    public event EventHandler<DeviceEnumerationFailedEventArgs>? DeviceEnumerationFailed;

    /// <summary>Raised when the message loop exits unexpectedly after a successful start.</summary>
    public event EventHandler<InputSourceFaultedEventArgs>? InputSourceFaulted;

    /// <summary>Gets the most recently enumerated keyboard snapshot.</summary>
    public IReadOnlyList<KeyboardDevice> Devices => Volatile.Read(ref _devices);

    /// <summary>Gets whether Windows accepted the Raw Input registration.</summary>
    public bool IsRegistered => Volatile.Read(ref _isRegistered) != 0;

    /// <summary>
    /// Gets a task that completes when the current message loop exits and faults when
    /// it exits unexpectedly. A newly started generation replaces this task.
    /// </summary>
    public Task Completion => Volatile.Read(ref _windowCompletion);

    /// <summary>Gets the number of events dropped because the supplied channel was full or completed.</summary>
    public long DroppedEventCount => Interlocked.Read(ref _droppedEventCount);

    /// <summary>
    /// Prefers a previously persisted interface identity when choosing the representative
    /// for a newly grouped physical keyboard.
    /// </summary>
    /// <param name="deviceId">Previously selected device identifier, or null.</param>
    public void PreferDeviceIdentity(string? deviceId)
    {
        if (deviceId is not null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(deviceId);
        }

        Volatile.Write(ref _preferredDeviceId, deviceId);
    }

    /// <summary>Starts the dedicated STA message thread and registers keyboard Raw Input.</summary>
    public async Task StartAsync(CancellationToken cancellationToken = default)
    {
        IReadOnlyList<KeyboardDevice>? initialDevices = null;
        await _lifecycleGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            ObjectDisposedException.ThrowIf(_isDisposed, this);
            if (_isStarted && !_windowCompletion.IsCompleted)
            {
                return;
            }

            if (_isStarted)
            {
                // A prior generation exited unexpectedly. Finish its cleanup before
                // claiming the process-global registration again.
                await StopCoreAsync().ConfigureAwait(false);
            }

            RawInputRegistrationOwnership.Acquire(this);
            try
            {
                var windowReady = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                var windowCompletion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                _windowCompletion = windowCompletion.Task;
                _lifetimeCancellation = new CancellationTokenSource();
                var lifetimeToken = _lifetimeCancellation.Token;
                _refreshWorker = ProcessRefreshRequestsAsync(lifetimeToken);
                _windowThread = new Thread(() => RunMessageLoop(windowReady, windowCompletion, lifetimeToken))
                {
                    IsBackground = true,
                    Name = "KeyDeckStudio Raw Input",
                };
                _windowThread.SetApartmentState(ApartmentState.STA);
                _windowThread.Start();
                await windowReady.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
                initialDevices = await RefreshDevicesCoreAsync(cancellationToken).ConfigureAwait(false);
                if (windowCompletion.Task.IsCompleted)
                {
                    await windowCompletion.Task.ConfigureAwait(false);
                    throw new InvalidOperationException("The Raw Input message loop exited during startup.");
                }

                _isStarted = true;
            }
            catch
            {
                await StopCoreAsync().ConfigureAwait(false);
                throw;
            }
        }
        finally
        {
            _lifecycleGate.Release();
        }

        if (initialDevices is not null)
        {
            RaiseDevicesChanged(initialDevices);
        }
    }

    /// <summary>Stops input registration and joins the dedicated message thread.</summary>
    public async Task StopAsync()
    {
        await _lifecycleGate.WaitAsync().ConfigureAwait(false);
        try
        {
            await StopCoreAsync().ConfigureAwait(false);
        }
        finally
        {
            _lifecycleGate.Release();
        }
    }

    /// <summary>
    /// Enumerates keyboards on a worker thread and atomically replaces the handle lookup
    /// used by the message callback.
    /// </summary>
    public async Task<IReadOnlyList<KeyboardDevice>> RefreshDevicesAsync(
        CancellationToken cancellationToken = default)
    {
        await _lifecycleGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        IReadOnlyList<KeyboardDevice> snapshot;
        try
        {
            ObjectDisposedException.ThrowIf(_isDisposed, this);
            snapshot = await RefreshDevicesCoreAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _lifecycleGate.Release();
        }

        RaiseDevicesChanged(snapshot);
        return snapshot;
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        await _lifecycleGate.WaitAsync().ConfigureAwait(false);
        try
        {
            if (_isDisposed)
            {
                return;
            }

            _isDisposed = true;
            await StopCoreAsync().ConfigureAwait(false);
        }
        finally
        {
            _lifecycleGate.Release();
        }
    }

    private async Task StopCoreAsync()
    {
        var cancellation = _lifetimeCancellation;
        var dispatcher = _dispatcher;
        var refreshWorker = _refreshWorker;
        var windowThread = _windowThread;
        var windowCompletion = _windowCompletion;

        cancellation?.Cancel();
        if (dispatcher is not null)
        {
            try
            {
                dispatcher.BeginInvokeShutdown(DispatcherPriority.Send);
            }
            catch (InvalidOperationException)
            {
                // The dispatcher has already finished shutting down.
            }
        }

        if (windowThread is not null && windowThread != Thread.CurrentThread && windowThread.IsAlive)
        {
            await Task.Run(windowThread.Join).ConfigureAwait(false);
        }

        if (refreshWorker is not null)
        {
            try
            {
                await refreshWorker.ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellation?.IsCancellationRequested == true)
            {
                // Expected while stopping.
            }
        }

        if (windowCompletion.IsFaulted)
        {
            _ = windowCompletion.Exception;
        }

        cancellation?.Dispose();
        _normalizer.Reset();
        _deviceHandleMap.Clear();
        Volatile.Write(ref _devices, Array.Empty<KeyboardDevice>());
        _lifetimeCancellation = null;
        _refreshWorker = null;
        _windowThread = null;
        _isStarted = false;
        RawInputRegistrationOwnership.Release(this);
    }

    private async Task<IReadOnlyList<KeyboardDevice>> RefreshDevicesCoreAsync(
        CancellationToken cancellationToken)
    {
        for (var attempt = 0; attempt < 3; attempt++)
        {
            var mapVersion = _deviceHandleMap.CaptureVersion();
            var enumerated = await Task.Run(
                RawInputKeyboardEnumerator.Enumerate,
                cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();

            var grouped = RawInputKeyboardDeviceGrouper.Group(
                enumerated,
                Volatile.Read(ref _preferredDeviceId));

            if (!_deviceHandleMap.TryReplace(grouped.Interfaces, mapVersion))
            {
                continue;
            }

            var snapshot = grouped.PhysicalDevices;
            Volatile.Write(ref _devices, snapshot);
            return snapshot;
        }

        throw new InvalidOperationException(
            "The Raw Input device set changed repeatedly while identity data was being published.");
    }

    private void RunMessageLoop(
        TaskCompletionSource<bool> ready,
        TaskCompletionSource<bool> completion,
        CancellationToken lifetimeToken)
    {
        HwndSource? source = null;
        var registered = false;
        Exception? failure = null;
        try
        {
            var dispatcher = Dispatcher.CurrentDispatcher;
            Volatile.Write(ref _dispatcher, dispatcher);

            var parameters = new HwndSourceParameters("KeyDeckStudio.RawInput")
            {
                Height = 0,
                ParentWindow = RawInputNativeMethods.MessageOnlyWindowParent,
                Width = 0,
                WindowStyle = 0,
            };
            source = new HwndSource(parameters);
            source.AddHook(WindowProcedure);
            RegisterKeyboard(source.Handle);
            registered = true;
            Volatile.Write(ref _isRegistered, 1);
            ready.TrySetResult(true);

            if (!lifetimeToken.IsCancellationRequested)
            {
                Dispatcher.Run();
            }

            if (!lifetimeToken.IsCancellationRequested)
            {
                failure = new InvalidOperationException("The Raw Input dispatcher exited unexpectedly.");
            }
        }
        catch (Exception exception)
        {
            failure = exception;
        }
        finally
        {
            try
            {
                if (registered)
                {
                    UnregisterKeyboard();
                }

                if (source is not null)
                {
                    source.RemoveHook(WindowProcedure);
                    source.Dispose();
                }
            }
            catch (Exception exception)
            {
                failure ??= exception;
            }

            Volatile.Write(ref _isRegistered, 0);
            Volatile.Write(ref _dispatcher, null);
            RawInputRegistrationOwnership.Release(this);

            if (failure is null)
            {
                completion.TrySetResult(true);
            }
            else if (ready.TrySetException(failure))
            {
                completion.TrySetException(failure);
            }
            else
            {
                completion.TrySetException(failure);
                RaiseInputSourceFaulted(failure);
            }
        }
    }

    private void RaiseInputSourceFaulted(Exception exception)
    {
        var handlers = InputSourceFaulted;
        if (handlers is null)
        {
            return;
        }

        ThreadPool.QueueUserWorkItem(
            static state =>
            {
                var (source, callback, error) = ((RawInputKeyboardSource, EventHandler<InputSourceFaultedEventArgs>, Exception))state!;
                try
                {
                    callback(source, new InputSourceFaultedEventArgs(error));
                }
                catch (Exception)
                {
                    // Event consumers cannot terminate or mask the input loop fault.
                }
            },
            (this, handlers, exception));
    }

    private void RaiseDevicesChanged(IReadOnlyList<KeyboardDevice> devices)
    {
        var eventArgs = new KeyboardDevicesChangedEventArgs(devices);
        foreach (EventHandler<KeyboardDevicesChangedEventArgs> handler in
                 DevicesChanged?.GetInvocationList() ?? [])
        {
            try
            {
                handler(this, eventArgs);
            }
            catch (Exception)
            {
                // A UI/diagnostics subscriber cannot fault input lifecycle operations.
            }
        }
    }

    private void RaiseDeviceEnumerationFailed(Exception exception)
    {
        var eventArgs = new DeviceEnumerationFailedEventArgs(exception);
        foreach (EventHandler<DeviceEnumerationFailedEventArgs> handler in
                 DeviceEnumerationFailed?.GetInvocationList() ?? [])
        {
            try
            {
                handler(this, eventArgs);
            }
            catch (Exception)
            {
                // Keep the refresh worker alive when an observer fails.
            }
        }
    }

    private nint WindowProcedure(
        nint windowHandle,
        int message,
        nint wordParameter,
        nint longParameter,
        ref bool handled)
    {
        _ = windowHandle;
        _ = handled;

        if (message == RawInputNativeMethods.WmInput)
        {
            ProcessKeyboardInput(longParameter);
        }
        else if (message == RawInputNativeMethods.WmInputDeviceChange)
        {
            ProcessDeviceChange(wordParameter, longParameter);
        }

        // Leave WM_INPUT unhandled so HwndSource performs the required DefWindowProc cleanup.
        return nint.Zero;
    }

    private void ProcessKeyboardInput(nint rawInputHandle)
    {
        if (!RawInputKeyboardReader.TryRead(rawInputHandle, out var packet))
        {
            return;
        }

        if (!_deviceHandleMap.TryGetDeviceId(packet.DeviceHandle, out var deviceId))
        {
            _refreshRequests.Writer.TryWrite(true);
            return;
        }

        // GetKeyState is scoped to this message thread's queue. Under RIDEV_INPUTSINK
        // its Num Lock toggle can lag the foreground queue; Phase 1 treats this flag as
        // best effort and requires the documented background-hardware manual check.
        var numLockEnabled = (RawInputNativeMethods.GetKeyState(VirtualKeyNumLock) & 1) != 0;
        if (!_normalizer.TryNormalize(
                packet,
                deviceId,
                DateTimeOffset.UtcNow,
                numLockEnabled,
                out var keyEvent))
        {
            return;
        }

        if (!_eventWriter.TryWrite(keyEvent))
        {
            Interlocked.Increment(ref _droppedEventCount);
        }
    }

    private void ProcessDeviceChange(nint changeKind, nint deviceHandle)
    {
        var change = (uint)changeKind.ToInt64();
        if (change == RawInputNativeMethods.GidcRemoval)
        {
            // Remove attribution synchronously before any handle can be reused. The
            // full Windows enumeration remains asynchronous.
            if (_deviceHandleMap.MarkRemoved(deviceHandle, out var deviceId))
            {
                _normalizer.ResetDevice(deviceId);
            }
        }
        else if (change == RawInputNativeMethods.GidcArrival)
        {
            if (_deviceHandleMap.MarkArrived(deviceHandle, out var previousDeviceId))
            {
                _normalizer.ResetDevice(previousDeviceId);
            }
        }

        if (change is RawInputNativeMethods.GidcArrival or RawInputNativeMethods.GidcRemoval)
        {
            _refreshRequests.Writer.TryWrite(true);
        }
    }

    private async Task ProcessRefreshRequestsAsync(CancellationToken cancellationToken)
    {
        try
        {
            while (await _refreshRequests.Reader.WaitToReadAsync(cancellationToken).ConfigureAwait(false))
            {
                while (_refreshRequests.Reader.TryRead(out _))
                {
                }

                try
                {
                    await RefreshDevicesAsync(cancellationToken).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    return;
                }
                catch (Exception exception)
                {
                    RaiseDeviceEnumerationFailed(exception);
                }
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Expected while stopping.
        }
    }

    private static void RegisterKeyboard(nint targetWindow)
    {
        var registrations = new[]
        {
            new RawInputDeviceRegistration
            {
                UsagePage = (ushort)RawInputNativeMethods.HidUsagePageGeneric,
                Usage = (ushort)RawInputNativeMethods.HidUsageGenericKeyboard,
                Flags = RawInputNativeMethods.RidevInputSink | RawInputNativeMethods.RidevDevNotify,
                TargetWindow = targetWindow,
            },
        };

        if (!RawInputNativeMethods.RegisterRawInputDevices(
                registrations,
                (uint)registrations.Length,
                (uint)Marshal.SizeOf<RawInputDeviceRegistration>()))
        {
            throw new Win32Exception(Marshal.GetLastWin32Error(), "Windows rejected keyboard Raw Input registration.");
        }
    }

    private static void UnregisterKeyboard()
    {
        var registrations = new[]
        {
            new RawInputDeviceRegistration
            {
                UsagePage = (ushort)RawInputNativeMethods.HidUsagePageGeneric,
                Usage = (ushort)RawInputNativeMethods.HidUsageGenericKeyboard,
                Flags = RawInputNativeMethods.RidevRemove,
                TargetWindow = nint.Zero,
            },
        };

        _ = RawInputNativeMethods.RegisterRawInputDevices(
            registrations,
            (uint)registrations.Length,
            (uint)Marshal.SizeOf<RawInputDeviceRegistration>());
    }
}
