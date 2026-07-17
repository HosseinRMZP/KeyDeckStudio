using KeyDeckStudio.Core.Input;

namespace KeyDeckStudio.Core.Bindings;

/// <summary>
/// Identifies an exact physical-key trigger independently from its device.
/// </summary>
/// <param name="ScanCode">Hardware scan code.</param>
/// <param name="VirtualKey">Windows virtual-key value.</param>
/// <param name="IsExtended">Whether the extended-key flag is required.</param>
/// <param name="Transition">Required key transition.</param>
/// <param name="Modifiers">Required modifier state.</param>
public readonly record struct KeyTrigger(
    ushort ScanCode,
    ushort VirtualKey,
    bool IsExtended,
    KeyTransition Transition,
    KeyModifiers Modifiers)
{
    /// <summary>
    /// Determines whether this trigger matches all key identity fields in an event.
    /// </summary>
    /// <param name="keyEvent">Normalized event to evaluate.</param>
    /// <returns><see langword="true"/> when the scan code, virtual key, extended flag, transition, and modifiers match.</returns>
    public bool Matches(NormalizedKeyEvent keyEvent) =>
        ScanCode == keyEvent.ScanCode &&
        VirtualKey == keyEvent.VirtualKey &&
        IsExtended == keyEvent.IsExtended &&
        Transition == keyEvent.Transition &&
        Modifiers == keyEvent.Modifiers;
}
