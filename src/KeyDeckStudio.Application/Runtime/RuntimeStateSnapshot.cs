using KeyDeckStudio.Core.Actions;
using KeyDeckStudio.Core.Input;
using KeyDeckStudio.Core.Runtime;

namespace KeyDeckStudio.Application.Runtime;

/// <summary>
/// Represents a consistent immutable view of transient Agent state.
/// </summary>
/// <param name="Mode">Current global operating mode.</param>
/// <param name="SelectedDeviceId">Currently selected stable device identifier.</param>
/// <param name="IsCaptureActive">Whether a one-key capture is waiting.</param>
/// <param name="CapturedKey">Most recently completed capture.</param>
/// <param name="LastKeyEvent">Most recently observed normalized event.</param>
/// <param name="LastActionResult">Most recent action result.</param>
public sealed record RuntimeStateSnapshot(
    GlobalOperatingMode Mode,
    string? SelectedDeviceId,
    bool IsCaptureActive,
    NormalizedKeyEvent? CapturedKey,
    NormalizedKeyEvent? LastKeyEvent,
    ActionExecutionResult? LastActionResult);
