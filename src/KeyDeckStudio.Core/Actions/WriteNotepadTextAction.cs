namespace KeyDeckStudio.Core.Actions;

/// <summary>
/// Opens the built-in Windows Notepad and writes one bounded reviewed value to
/// the editable control owned by that exact new process.
/// </summary>
public sealed class WriteNotepadTextAction : BindingAction
{
    /// <summary>Initializes a target-bound Notepad text action.</summary>
    /// <param name="text">Explicit single-line text approved by the user.</param>
    public WriteNotepadTextAction(string text)
    {
        _ = new InsertTextAction(text);
        Text = text;
    }

    /// <summary>Gets the approved text.</summary>
    public string Text { get; }
}
