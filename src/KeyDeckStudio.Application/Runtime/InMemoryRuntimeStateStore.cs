using KeyDeckStudio.Application.Abstractions;
using KeyDeckStudio.Core.Actions;
using KeyDeckStudio.Core.Input;
using KeyDeckStudio.Core.Runtime;

namespace KeyDeckStudio.Application.Runtime;

/// <summary>
/// Provides a lock-protected transient runtime state store.
/// </summary>
public sealed class InMemoryRuntimeStateStore : IRuntimeStateStore
{
    private readonly object _gate = new();
    private GlobalOperatingMode _mode = GlobalOperatingMode.Enabled;
    private string? _selectedDeviceId;
    private bool _isCaptureActive;
    private NormalizedKeyEvent? _capturedKey;
    private NormalizedKeyEvent? _lastKeyEvent;
    private ActionExecutionResult? _lastActionResult;

    /// <inheritdoc />
    public RuntimeStateSnapshot GetSnapshot()
    {
        lock (_gate)
        {
            return new RuntimeStateSnapshot(
                _mode,
                _selectedDeviceId,
                _isCaptureActive,
                _capturedKey,
                _lastKeyEvent,
                _lastActionResult);
        }
    }

    /// <inheritdoc />
    public void SetMode(GlobalOperatingMode mode)
    {
        lock (_gate)
        {
            _mode = mode;
        }
    }

    /// <inheritdoc />
    public GlobalOperatingMode ToggleEmergencyMode()
    {
        lock (_gate)
        {
            _mode = _mode == GlobalOperatingMode.Disabled
                ? GlobalOperatingMode.Enabled
                : GlobalOperatingMode.Disabled;

            return _mode;
        }
    }

    /// <inheritdoc />
    public void SelectDevice(string? deviceId)
    {
        if (deviceId is not null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(deviceId);
        }

        lock (_gate)
        {
            _selectedDeviceId = deviceId;
            _isCaptureActive = false;
            _capturedKey = null;
        }
    }

    /// <inheritdoc />
    public bool BeginCapture()
    {
        lock (_gate)
        {
            if (_selectedDeviceId is null)
            {
                return false;
            }

            _capturedKey = null;
            _isCaptureActive = true;
            return true;
        }
    }

    /// <inheritdoc />
    public void CancelCapture()
    {
        lock (_gate)
        {
            _isCaptureActive = false;
        }
    }

    /// <inheritdoc />
    public bool TryCompleteCapture(NormalizedKeyEvent keyEvent)
    {
        lock (_gate)
        {
            if (!_isCaptureActive ||
                keyEvent.IsRepeat ||
                keyEvent.Transition != KeyTransition.Down ||
                !string.Equals(_selectedDeviceId, keyEvent.DeviceId, StringComparison.Ordinal))
            {
                return false;
            }

            _capturedKey = keyEvent;
            _isCaptureActive = false;
            return true;
        }
    }

    /// <inheritdoc />
    public void ObserveKeyEvent(NormalizedKeyEvent keyEvent)
    {
        lock (_gate)
        {
            _lastKeyEvent = keyEvent;
        }
    }

    /// <inheritdoc />
    public void RecordActionResult(ActionExecutionResult result)
    {
        ArgumentNullException.ThrowIfNull(result);

        lock (_gate)
        {
            _lastActionResult = result;
        }
    }
}
