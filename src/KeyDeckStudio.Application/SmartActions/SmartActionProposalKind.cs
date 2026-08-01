namespace KeyDeckStudio.Application.SmartActions;

/// <summary>Supported safe proposal categories produced by the local planner.</summary>
public enum SmartActionProposalKind
{
    /// <summary>Open the built-in Windows Notepad application.</summary>
    Notepad = 0,

    /// <summary>Ask the user to select one local application.</summary>
    Application = 1,

    /// <summary>Ask the user to select one supported local audio file.</summary>
    Audio = 2,

    /// <summary>Insert one explicit, bounded text value.</summary>
    Text = 3,

    /// <summary>Open one explicit, reviewed HTTPS website address.</summary>
    Website = 4,

    /// <summary>Write explicit text to the exact newly opened Notepad process.</summary>
    NotepadText = 5,
}
