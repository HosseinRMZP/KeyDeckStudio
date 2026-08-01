namespace KeyDeckStudio.Contracts;

/// <summary>Serializable global operating modes.</summary>
public enum GlobalOperatingModeDto
{
    /// <summary>Bindings may launch actions.</summary>
    Enabled = 0,

    /// <summary>Action execution is temporarily paused.</summary>
    Paused = 1,

    /// <summary>Action execution is disabled.</summary>
    Disabled = 2,
}

/// <summary>Serializable keyboard transitions.</summary>
public enum KeyTransitionDto
{
    /// <summary>Key-down transition.</summary>
    Down = 0,

    /// <summary>Key-up transition.</summary>
    Up = 1,
}

/// <summary>Serializable modifier flags.</summary>
[Flags]
public enum KeyModifiersDto
{
    /// <summary>No modifier is active.</summary>
    None = 0,

    /// <summary>Shift is active.</summary>
    Shift = 1 << 0,

    /// <summary>Control is active.</summary>
    Control = 1 << 1,

    /// <summary>Alt is active.</summary>
    Alt = 1 << 2,

    /// <summary>A Windows key is active.</summary>
    Windows = 1 << 3,

    /// <summary>Num Lock is active.</summary>
    NumLock = 1 << 4,
}

/// <summary>Serializable reviewed binding action kinds.</summary>
public enum BindingActionKindDto
{
    /// <summary>Launches Windows Notepad.</summary>
    Notepad = 0,

    /// <summary>Launches one explicitly selected local executable without arguments.</summary>
    Application = 1,

    /// <summary>Plays one explicitly selected local audio file.</summary>
    Audio = 2,

    /// <summary>Inserts bounded user-approved text into the foreground application.</summary>
    Text = 3,

    /// <summary>Executes a bounded flat list of reviewed actions in order.</summary>
    Sequence = 4,

    /// <summary>Waits for a bounded interval inside a sequence.</summary>
    Delay = 5,

    /// <summary>Opens one reviewed HTTPS address in the default browser.</summary>
    Website = 6,

    /// <summary>Plays one controlled local audio or video catalog asset.</summary>
    ControlledMedia = 7,

    /// <summary>Writes reviewed text to the exact newly opened Notepad process.</summary>
    NotepadText = 8,
}

/// <summary>Serializable controlled local-media kinds.</summary>
public enum LocalMediaKindDto
{
    /// <summary>Controlled local audio.</summary>
    Audio = 0,

    /// <summary>Controlled local video.</summary>
    Video = 1,
}

/// <summary>Serializable action execution statuses.</summary>
public enum ActionExecutionStatusDto
{
    /// <summary>The action completed successfully.</summary>
    Succeeded = 0,

    /// <summary>The action failed.</summary>
    Failed = 1,

    /// <summary>The action was canceled.</summary>
    Canceled = 2,

    /// <summary>The action timed out.</summary>
    TimedOut = 3,
}
