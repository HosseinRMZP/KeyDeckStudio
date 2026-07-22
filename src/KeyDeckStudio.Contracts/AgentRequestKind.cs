namespace KeyDeckStudio.Contracts;

/// <summary>
/// Identifies one bounded UI-to-Agent operation.
/// </summary>
public enum AgentRequestKind
{
    /// <summary>Gets the current devices, bindings, runtime state, and diagnostics.</summary>
    GetSnapshot = 0,

    /// <summary>Sets the global operating mode.</summary>
    SetMode = 1,

    /// <summary>Selects the keyboard eligible for capture and execution.</summary>
    SelectDevice = 2,

    /// <summary>Begins capturing one key from the selected device.</summary>
    BeginCapture = 3,

    /// <summary>Cancels a pending key capture.</summary>
    CancelCapture = 4,

    /// <summary>Saves a captured key as a Notepad binding.</summary>
    SaveNotepadBinding = 5,

    /// <summary>Deletes one binding.</summary>
    DeleteBinding = 6,

    /// <summary>Requests an orderly Agent shutdown.</summary>
    Shutdown = 7,

    /// <summary>Refreshes the physical-keyboard inventory.</summary>
    ScanDevices = 8,

    /// <summary>Sets or clears a keyboard nickname.</summary>
    RenameDevice = 9,

    /// <summary>Assigns a versioned visual layout to a keyboard.</summary>
    SetDeviceLayout = 10,

    /// <summary>Saves a key binding for an explicitly selected local application.</summary>
    SaveApplicationBinding = 11,

    /// <summary>Saves a key binding for an explicitly selected local audio file.</summary>
    SaveAudioBinding = 12,

    /// <summary>Saves a bounded text-insertion binding.</summary>
    SaveTextBinding = 13,

    /// <summary>Saves a bounded sequential-action binding.</summary>
    SaveSequenceBinding = 14,

    /// <summary>Saves a binding that opens one reviewed HTTPS website.</summary>
    SaveWebsiteBinding = 15,
}
