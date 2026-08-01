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

    /// <summary>Creates and selects a local automation profile.</summary>
    CreateAutomationProfile = 16,

    /// <summary>Renames a local automation profile.</summary>
    RenameAutomationProfile = 17,

    /// <summary>Deletes a non-final local automation profile.</summary>
    DeleteAutomationProfile = 18,

    /// <summary>Selects a local automation profile.</summary>
    SelectAutomationProfile = 19,

    /// <summary>Creates an empty layer in a local automation profile.</summary>
    CreateAutomationLayer = 20,

    /// <summary>Renames a local automation layer.</summary>
    RenameAutomationLayer = 21,

    /// <summary>Deletes a non-default local automation layer.</summary>
    DeleteAutomationLayer = 22,

    /// <summary>Atomically switches the active local automation layer.</summary>
    SwitchAutomationLayer = 23,

    /// <summary>Submits one explicitly reviewed, self-versioned local automation workflow.</summary>
    SubmitLocalAutomationWorkflow = 24,

    /// <summary>Saves one controlled local-media reference binding.</summary>
    SaveControlledMediaBinding = 25,

    /// <summary>Saves reviewed text targeted to one newly opened Notepad process.</summary>
    SaveNotepadTextBinding = 26,

    /// <summary>Enables or disables session-only global suppression for active binding keys.</summary>
    SetGlobalKeyOverride = 27,
}
