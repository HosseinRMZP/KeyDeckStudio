namespace KeyDeckStudio.Application.Input;

/// <summary>
/// Describes how one normalized event was handled.
/// </summary>
public enum KeyEventProcessingOutcome
{
    /// <summary>The emergency shortcut changed the global mode.</summary>
    EmergencyModeChanged = 0,

    /// <summary>The event completed an active key capture.</summary>
    Captured = 1,

    /// <summary>The current global mode prevented action execution.</summary>
    IgnoredByMode = 2,

    /// <summary>The event did not originate from the selected device.</summary>
    IgnoredByDeviceSelection = 3,

    /// <summary>A matching binding rejected a repeat event.</summary>
    IgnoredRepeat = 4,

    /// <summary>No enabled exact binding matched the event.</summary>
    NoBinding = 5,

    /// <summary>The matched binding was accepted by the background action queue.</summary>
    ActionScheduled = 6,

    /// <summary>The bounded action queue rejected the matched binding.</summary>
    ActionQueueFull = 7,
}
