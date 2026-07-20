using KeyDeckStudio.Core.Input;
using KeyDeckStudio.Core.KeyboardLayouts;

namespace KeyDeckStudio.Application.KeyboardLayouts;

/// <summary>Maps normalized physical events to keys in one validated template.</summary>
public sealed class KeyboardLayoutMatcher
{
    private readonly Dictionary<(ushort ScanCode, bool IsExtended), KeyboardKeyDefinition> mappings;

    /// <summary>Creates a matcher for one validated layout.</summary>
    public KeyboardLayoutMatcher(KeyboardLayoutDefinition layout)
    {
        KeyboardLayoutValidator.Validate(layout);
        Layout = layout;
        mappings = layout.Keys
            .Where(key => key.IsSupported)
            .ToDictionary(key => (key.ScanCode, key.IsExtended));
    }

    /// <summary>Gets the matched template.</summary>
    public KeyboardLayoutDefinition Layout { get; }

    /// <summary>Finds the physical key for an event, independent of display text.</summary>
    public KeyboardKeyDefinition? FindKey(NormalizedKeyEvent keyEvent)
    {
        if (!mappings.TryGetValue((keyEvent.ScanCode, keyEvent.IsExtended), out var key))
        {
            return null;
        }

        return key.VirtualKeys.Contains(keyEvent.VirtualKey) ? key : null;
    }
}
