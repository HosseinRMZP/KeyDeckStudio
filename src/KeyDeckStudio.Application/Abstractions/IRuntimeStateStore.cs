using KeyDeckStudio.Application.Runtime;
using KeyDeckStudio.Core.Actions;
using KeyDeckStudio.Core.Input;
using KeyDeckStudio.Core.Runtime;

namespace KeyDeckStudio.Application.Abstractions;

/// <summary>
/// Coordinates thread-safe transient state used by input, IPC, and diagnostics.
/// </summary>
public interface IRuntimeStateStore
{
    /// <summary>Raised after the global mode changes.</summary>
    event Action<GlobalOperatingMode>? ModeChanged;

    /// <summary>Gets a consistent snapshot of current state.</summary>
    /// <returns>An immutable runtime snapshot.</returns>
    RuntimeStateSnapshot GetSnapshot();

    /// <summary>Sets the global operating mode.</summary>
    /// <param name="mode">New mode.</param>
    void SetMode(GlobalOperatingMode mode);

    /// <summary>Atomically switches Disabled to Enabled, or Enabled/Paused to Disabled.</summary>
    /// <returns>The resulting mode.</returns>
    GlobalOperatingMode ToggleEmergencyMode();

    /// <summary>Selects the device eligible for capture and binding execution.</summary>
    /// <param name="deviceId">Stable device identifier, or <see langword="null"/> to clear selection.</param>
    void SelectDevice(string? deviceId);

    /// <summary>Begins a single-key capture for the selected device.</summary>
    /// <returns><see langword="false"/> when no device is selected.</returns>
    bool BeginCapture();

    /// <summary>Cancels the pending capture, if any.</summary>
    void CancelCapture();

    /// <summary>Completes a pending capture when the event belongs to the selected device.</summary>
    /// <param name="keyEvent">Normalized event to consider.</param>
    /// <returns><see langword="true"/> when the event completed the capture.</returns>
    bool TryCompleteCapture(NormalizedKeyEvent keyEvent);

    /// <summary>Records the last observed event without retaining key history.</summary>
    /// <param name="keyEvent">Most recent normalized event.</param>
    void ObserveKeyEvent(NormalizedKeyEvent keyEvent);

    /// <summary>Removes current pressed-key state for devices no longer connected.</summary>
    /// <param name="deviceIds">Complete connected-device identifier set.</param>
    void RetainConnectedDevices(IEnumerable<string> deviceIds);

    /// <summary>Records the latest safe action result.</summary>
    /// <param name="result">Action result to expose through diagnostics.</param>
    void RecordActionResult(ActionExecutionResult result);
}
