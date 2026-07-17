using KeyDeckStudio.Core.Input;

namespace KeyDeckStudio.Application.Input;

/// <summary>
/// Detects the fixed Ctrl+Alt+Shift+F12 emergency shortcut independently from profiles.
/// </summary>
public sealed class EmergencyShortcutDetector
{
    /// <summary>Windows virtual-key value for F12.</summary>
    public const ushort F12VirtualKey = 0x7B;

    /// <summary>Required emergency-shortcut modifiers.</summary>
    public const KeyModifiers RequiredModifiers =
        KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Shift;

    private const KeyModifiers CommandModifierMask =
        KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Shift | KeyModifiers.Windows;

    private readonly KeyModifiers _requiredModifiers = RequiredModifiers;

    /// <summary>
    /// Determines whether an event is the first key-down of the emergency shortcut.
    /// </summary>
    /// <param name="keyEvent">Normalized event to inspect.</param>
    /// <returns><see langword="true"/> for a non-repeat F12 down event with exactly Ctrl, Alt, and Shift.</returns>
    public bool IsEmergencyShortcut(NormalizedKeyEvent keyEvent) =>
        keyEvent.VirtualKey == F12VirtualKey &&
        keyEvent.Transition == KeyTransition.Down &&
        !keyEvent.IsRepeat &&
        (keyEvent.Modifiers & CommandModifierMask) == _requiredModifiers;
}
