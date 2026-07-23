namespace KeyDeckStudio.Core.AutomationPlans;

/// <summary>Language detected from one transient automation intent.</summary>
public enum AutomationIntentLanguage
{
    /// <summary>The language could not be determined.</summary>
    Unknown = 0,

    /// <summary>Persian text was detected.</summary>
    Persian = 1,

    /// <summary>English or language-neutral text was detected.</summary>
    English = 2,
}

/// <summary>Supported trigger categories in the first Automation Composer model.</summary>
public enum AutomationPlanTriggerKind
{
    /// <summary>A completed physical-key press.</summary>
    Press = 0,

    /// <summary>A bounded physical-key hold.</summary>
    Hold = 1,

    /// <summary>A reviewed application starts.</summary>
    AppStarted = 2,

    /// <summary>The user explicitly starts the plan from the App.</summary>
    ManualButton = 3,
}

/// <summary>Action categories currently produced by the deterministic provider.</summary>
public enum AutomationPlanActionType
{
    /// <summary>Open the built-in Windows Notepad application.</summary>
    OpenNotepad = 0,

    /// <summary>Open one explicitly selected local application.</summary>
    OpenApplication = 1,

    /// <summary>Play one explicitly selected local audio asset.</summary>
    PlayAudio = 2,

    /// <summary>Insert one bounded user-approved text value.</summary>
    InsertText = 3,

    /// <summary>Play one explicitly selected controlled local video asset.</summary>
    PlayVideo = 4,

    /// <summary>Wait for the preceding local media session to finish.</summary>
    WaitForMediaCompletion = 5,
}

/// <summary>Execution ordering supported by the first proposal model.</summary>
public enum AutomationPlanRunMode
{
    /// <summary>Run after every earlier dependency completes successfully.</summary>
    Sequential = 0,
}

/// <summary>Bounded execution behavior selected for a proposal.</summary>
public enum AutomationExecutionPolicy
{
    /// <summary>Ignore another trigger while the same plan is active and stop on the first failure.</summary>
    IgnoreWhileRunningAndStopOnFailure = 0,
}

/// <summary>Typed information that must be resolved before a proposal may be saved.</summary>
public enum AutomationMissingInformation
{
    /// <summary>No supported action was identified.</summary>
    Action = 0,

    /// <summary>No trigger was selected or identified.</summary>
    Trigger = 1,

    /// <summary>No physical input device was selected.</summary>
    Device = 2,

    /// <summary>No physical key was selected.</summary>
    Key = 3,

    /// <summary>An application must be chosen with the reviewed picker.</summary>
    Application = 4,

    /// <summary>An audio asset must be chosen with the reviewed picker.</summary>
    Audio = 5,

    /// <summary>A video asset must be chosen with the reviewed picker.</summary>
    Video = 6,
}

/// <summary>Explicit capabilities a user must review before saving a proposal.</summary>
public enum AutomationPermissionRequirement
{
    /// <summary>Start a reviewed local application.</summary>
    LaunchApplication = 0,

    /// <summary>Read and play a reviewed local audio asset.</summary>
    ReadLocalAudio = 1,

    /// <summary>Inject explicitly reviewed text into the foreground application.</summary>
    InsertForegroundText = 2,

    /// <summary>Read and play a reviewed controlled local video asset.</summary>
    ReadLocalVideo = 3,
}

/// <summary>Non-secret warnings shown during proposal review.</summary>
public enum AutomationPlanWarning
{
    /// <summary>The trigger remains non-exclusive and can reach the foreground application.</summary>
    ForegroundKeyNotSuppressed = 0,
}
