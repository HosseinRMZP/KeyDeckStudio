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
/// <param name="CaptureExpiresAt">Capture deadline, or <see langword="null"/> when capture is inactive.</param>
/// <param name="CapturedKey">Most recently completed capture.</param>
/// <param name="LastKeyEvent">Most recently observed normalized event.</param>
/// <param name="PressedKeys">Current key-down state only; this is not an input history.</param>
/// <param name="InputSequence">Monotonic sequence incremented for each observed event.</param>
/// <param name="LastNonRepeatKeyDownSequence">Sequence of the last non-repeat key-down event.</param>
/// <param name="LastNonRepeatKeyDown">Most recent non-repeat key-down event only.</param>
/// <param name="LastActionResult">Most recent action result.</param>
public sealed record RuntimeStateSnapshot(
    GlobalOperatingMode Mode,
    string? SelectedDeviceId,
    bool IsCaptureActive,
    DateTimeOffset? CaptureExpiresAt,
    NormalizedKeyEvent? CapturedKey,
    NormalizedKeyEvent? LastKeyEvent,
    IReadOnlyList<NormalizedKeyEvent> PressedKeys,
    long InputSequence,
    long LastNonRepeatKeyDownSequence,
    NormalizedKeyEvent? LastNonRepeatKeyDown,
    ActionExecutionResult? LastActionResult);
