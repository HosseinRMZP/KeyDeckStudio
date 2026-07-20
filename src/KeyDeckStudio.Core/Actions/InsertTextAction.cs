namespace KeyDeckStudio.Core.Actions;

/// <summary>Inserts one bounded, explicitly approved single-line text value.</summary>
public sealed class InsertTextAction : BindingAction
{
    /// <summary>Maximum number of UTF-16 characters in one text action.</summary>
    public const int MaximumTextLength = 500;

    /// <summary>Initializes a bounded text insertion action.</summary>
    /// <param name="text">Explicit text approved by the user.</param>
    /// <param name="eraseTriggerCharacter">Whether to erase the foreground character produced by the trigger.</param>
    public InsertTextAction(string text, bool eraseTriggerCharacter = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(text.Length, MaximumTextLength);
        if (text.Any(char.IsControl))
        {
            throw new ArgumentException("Text actions cannot contain control characters.", nameof(text));
        }

        Text = text;
        EraseTriggerCharacter = eraseTriggerCharacter;
    }

    /// <summary>Gets the approved text.</summary>
    public string Text { get; }

    /// <summary>Gets whether the foreground character produced by the trigger must be erased first.</summary>
    public bool EraseTriggerCharacter { get; }

    /// <summary>Determines whether a Windows virtual key normally produces a foreground character.</summary>
    public static bool IsCharacterProducingVirtualKey(ushort virtualKey) =>
        virtualKey is >= 0x30 and <= 0x5A or
            >= 0x60 and <= 0x6F or
            0x20 or
            >= 0xBA and <= 0xC0 or
            >= 0xDB and <= 0xDF or
            0xE2;
}
