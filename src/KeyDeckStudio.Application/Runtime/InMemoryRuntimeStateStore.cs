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
    /// <inheritdoc />
    public event Action<GlobalOperatingMode>? ModeChanged;

    /// <summary>Maximum time a capture session can remain active.</summary>
    public static readonly TimeSpan CaptureTimeout = TimeSpan.FromSeconds(15);

    private const int MaximumTrackedPressedKeys = 256;
    private readonly object _gate = new();
    private readonly TimeProvider _timeProvider;
    private readonly Dictionary<PressedKeyIdentity, NormalizedKeyEvent> _pressedKeys = [];
    private GlobalOperatingMode _mode = GlobalOperatingMode.Enabled;
    private string? _selectedDeviceId;
    private bool _isCaptureActive;
    private DateTimeOffset? _captureExpiresAt;
    private NormalizedKeyEvent? _capturedKey;
    private NormalizedKeyEvent? _lastKeyEvent;
    private NormalizedKeyEvent? _lastNonRepeatKeyDown;
    private ActionExecutionResult? _lastActionResult;
    private long _inputSequence;
    private long _lastNonRepeatKeyDownSequence;

    /// <summary>Creates a runtime store using the system clock.</summary>
    public InMemoryRuntimeStateStore()
        : this(TimeProvider.System)
    {
    }

    /// <summary>Creates a runtime store using an injectable clock.</summary>
    /// <param name="timeProvider">Clock used to enforce capture expiry.</param>
    public InMemoryRuntimeStateStore(TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(timeProvider);
        _timeProvider = timeProvider;
    }

    /// <inheritdoc />
    public RuntimeStateSnapshot GetSnapshot()
    {
        lock (_gate)
        {
            ExpireCaptureIfNeeded();
            return new RuntimeStateSnapshot(
                _mode,
                _selectedDeviceId,
                _isCaptureActive,
                _captureExpiresAt,
                _capturedKey,
                _lastKeyEvent,
                _pressedKeys.Values.ToArray(),
                _inputSequence,
                _lastNonRepeatKeyDownSequence,
                _lastNonRepeatKeyDown,
                _lastActionResult);
        }
    }

    /// <inheritdoc />
    public void SetMode(GlobalOperatingMode mode)
    {
        var changed = false;
        lock (_gate)
        {
            changed = _mode != mode;
            _mode = mode;
        }

        if (changed)
        {
            ModeChanged?.Invoke(mode);
        }
    }

    /// <inheritdoc />
    public GlobalOperatingMode ToggleEmergencyMode()
    {
        GlobalOperatingMode mode;
        lock (_gate)
        {
            _mode = _mode == GlobalOperatingMode.Disabled
                ? GlobalOperatingMode.Enabled
                : GlobalOperatingMode.Disabled;
            mode = _mode;
        }

        ModeChanged?.Invoke(mode);
        return mode;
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
            _captureExpiresAt = null;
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
            _captureExpiresAt = _timeProvider.GetUtcNow().Add(CaptureTimeout);
            return true;
        }
    }

    /// <inheritdoc />
    public void CancelCapture()
    {
        lock (_gate)
        {
            _isCaptureActive = false;
            _captureExpiresAt = null;
            _capturedKey = null;
        }
    }

    /// <inheritdoc />
    public bool TryCompleteCapture(NormalizedKeyEvent keyEvent)
    {
        lock (_gate)
        {
            ExpireCaptureIfNeeded();
            if (!_isCaptureActive ||
                keyEvent.IsRepeat ||
                keyEvent.Transition != KeyTransition.Down ||
                !string.Equals(_selectedDeviceId, keyEvent.DeviceId, StringComparison.Ordinal))
            {
                return false;
            }

            if (keyEvent.VirtualKey == 0x1B)
            {
                _capturedKey = null;
                _isCaptureActive = false;
                _captureExpiresAt = null;
                return true;
            }

            _capturedKey = keyEvent;
            _isCaptureActive = false;
            _captureExpiresAt = null;
            return true;
        }
    }

    /// <inheritdoc />
    public void ObserveKeyEvent(NormalizedKeyEvent keyEvent)
    {
        lock (_gate)
        {
            _lastKeyEvent = keyEvent;
            _inputSequence++;

            var identity = new PressedKeyIdentity(
                keyEvent.DeviceId,
                keyEvent.ScanCode,
                keyEvent.IsExtended);

            if (keyEvent.Transition == KeyTransition.Up)
            {
                _pressedKeys.Remove(identity);
            }
            else if (!keyEvent.IsRepeat &&
                     (_pressedKeys.ContainsKey(identity) || _pressedKeys.Count < MaximumTrackedPressedKeys))
            {
                _pressedKeys[identity] = keyEvent;
                _lastNonRepeatKeyDown = keyEvent;
                _lastNonRepeatKeyDownSequence = _inputSequence;
            }
        }
    }

    /// <inheritdoc />
    public void RetainConnectedDevices(IEnumerable<string> deviceIds)
    {
        ArgumentNullException.ThrowIfNull(deviceIds);
        var connected = deviceIds.ToHashSet(StringComparer.Ordinal);
        lock (_gate)
        {
            foreach (var identity in _pressedKeys.Keys
                         .Where(identity => !connected.Contains(identity.DeviceId))
                         .ToArray())
            {
                _pressedKeys.Remove(identity);
            }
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

    private void ExpireCaptureIfNeeded()
    {
        if (_isCaptureActive &&
            _captureExpiresAt is { } deadline &&
            _timeProvider.GetUtcNow() >= deadline)
        {
            _isCaptureActive = false;
            _captureExpiresAt = null;
            _capturedKey = null;
        }
    }

    private readonly record struct PressedKeyIdentity(
        string DeviceId,
        ushort ScanCode,
        bool IsExtended);
}
