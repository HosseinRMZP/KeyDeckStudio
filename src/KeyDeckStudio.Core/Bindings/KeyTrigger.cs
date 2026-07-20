using KeyDeckStudio.Core.Input;

namespace KeyDeckStudio.Core.Bindings;

/// <summary>
/// Identifies an exact physical-key trigger independently from its device.
/// </summary>
/// <param name="ScanCode">Hardware scan code.</param>
/// <param name="VirtualKey">Captured Windows virtual-key value used for display and diagnostics.</param>
/// <param name="IsExtended">Whether the extended-key flag is required.</param>
/// <param name="Transition">Required key transition.</param>
/// <param name="Modifiers">Captured modifier state used for display and diagnostics.</param>
public readonly record struct KeyTrigger(
    ushort ScanCode,
    ushort VirtualKey,
    bool IsExtended,
    KeyTransition Transition,
    KeyModifiers Modifiers)
{
    /// <summary>
    /// Determines whether this physical trigger matches an event.
    /// </summary>
    /// <param name="keyEvent">Normalized event to evaluate.</param>
    /// <returns><see langword="true"/> when scan code, extended flag, and transition match.</returns>
    /// <remarks>
    /// Virtual-key and lock-state values can change for the same physical key (notably the numpad
    /// when Num Lock changes), so they are deliberately not part of physical identity.
    /// </remarks>
    public bool Matches(NormalizedKeyEvent keyEvent) =>
        ScanCode == keyEvent.ScanCode &&
        IsExtended == keyEvent.IsExtended &&
        Transition == keyEvent.Transition;
}
