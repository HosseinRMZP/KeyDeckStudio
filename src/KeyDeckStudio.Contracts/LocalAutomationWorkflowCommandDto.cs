namespace KeyDeckStudio.Contracts;

/// <summary>
/// Versioned, inert payload for a reviewed local-automation workflow request.
/// The transient intent text must never be logged or persisted.
/// </summary>
public sealed record LocalAutomationWorkflowCommandDto(
    int SchemaVersion,
    AutomationPlanProposalDto Proposal,
    Guid ConfirmedProposalId,
    Guid PlanId,
    int ExpectedPlanRevision,
    Guid PlanOperationId,
    Guid BindingId,
    int ExpectedAssignmentRevision,
    Guid AssignmentOperationId,
    Guid PromotionOperationId,
    DateTimeOffset OccurredAtUtc);

/// <summary>Bounded wire representation of one inert automation proposal.</summary>
public sealed record AutomationPlanProposalDto(
    Guid ProposalId,
    string OriginalUserText,
    AutomationIntentLanguageDto DetectedLanguage,
    AutomationTriggerProposalDto? DetectedTrigger,
    IReadOnlyList<AutomationPlanStepDto> Steps,
    AutomationExecutionPolicyDto ExecutionPolicy,
    IReadOnlyList<AutomationPermissionRequirementDto> RequiredPermissions,
    IReadOnlyList<AutomationMissingInformationDto> MissingInformation,
    IReadOnlyList<AutomationPlanWarningDto> Warnings,
    decimal Confidence,
    string HumanReadableSummary);

/// <summary>Bounded wire representation of one proposed trigger.</summary>
public sealed record AutomationTriggerProposalDto(
    AutomationPlanTriggerKindDto Kind,
    string? DeviceId = null,
    ushort? ScanCode = null,
    ushort? VirtualKey = null,
    bool? IsExtended = null,
    string? ApplicationReferenceId = null);

/// <summary>Bounded wire representation of one inert proposal step.</summary>
public sealed record AutomationPlanStepDto(
    Guid StepId,
    AutomationPlanActionTypeDto ActionType,
    AutomationPlanRunModeDto RunMode,
    int TimeoutMilliseconds,
    IReadOnlyList<Guid> DependsOn,
    string? TextValue = null,
    string? ApplicationReferenceId = null,
    string? MediaReferenceId = null);

/// <summary>Detected language carried by the workflow wire contract.</summary>
public enum AutomationIntentLanguageDto
{
    /// <summary>Unknown language.</summary>
    Unknown = 0,
    /// <summary>Persian text.</summary>
    Persian = 1,
    /// <summary>English or language-neutral text.</summary>
    English = 2,
}

/// <summary>Closed trigger categories carried by the workflow wire contract.</summary>
public enum AutomationPlanTriggerKindDto
{
    /// <summary>Physical-key press.</summary>
    Press = 0,
    /// <summary>Bounded physical-key hold.</summary>
    Hold = 1,
    /// <summary>Reviewed application start.</summary>
    AppStarted = 2,
    /// <summary>Explicit manual start.</summary>
    ManualButton = 3,
}

/// <summary>Closed action categories carried by the workflow wire contract.</summary>
public enum AutomationPlanActionTypeDto
{
    /// <summary>Open Notepad.</summary>
    OpenNotepad = 0,
    /// <summary>Open a reviewed application.</summary>
    OpenApplication = 1,
    /// <summary>Play reviewed audio.</summary>
    PlayAudio = 2,
    /// <summary>Insert reviewed text.</summary>
    InsertText = 3,
    /// <summary>Play reviewed video.</summary>
    PlayVideo = 4,
    /// <summary>Wait for controlled media completion.</summary>
    WaitForMediaCompletion = 5,
}

/// <summary>Closed execution ordering carried by the workflow wire contract.</summary>
public enum AutomationPlanRunModeDto
{
    /// <summary>Run in reviewed sequence.</summary>
    Sequential = 0,
}

/// <summary>Closed execution policy carried by the workflow wire contract.</summary>
public enum AutomationExecutionPolicyDto
{
    /// <summary>Ignore re-entry and stop at the first failure.</summary>
    IgnoreWhileRunningAndStopOnFailure = 0,
}

/// <summary>Unresolved proposal information carried by the workflow wire contract.</summary>
public enum AutomationMissingInformationDto
{
    /// <summary>Action is missing.</summary>
    Action = 0,
    /// <summary>Trigger is missing.</summary>
    Trigger = 1,
    /// <summary>Device is missing.</summary>
    Device = 2,
    /// <summary>Key is missing.</summary>
    Key = 3,
    /// <summary>Application selection is missing.</summary>
    Application = 4,
    /// <summary>Audio selection is missing.</summary>
    Audio = 5,
    /// <summary>Video selection is missing.</summary>
    Video = 6,
}

/// <summary>Reviewed capability requirements carried by the workflow wire contract.</summary>
public enum AutomationPermissionRequirementDto
{
    /// <summary>Launch a reviewed application.</summary>
    LaunchApplication = 0,
    /// <summary>Read reviewed local audio.</summary>
    ReadLocalAudio = 1,
    /// <summary>Insert reviewed foreground text.</summary>
    InsertForegroundText = 2,
    /// <summary>Read reviewed local video.</summary>
    ReadLocalVideo = 3,
}

/// <summary>Safe warning categories carried by the workflow wire contract.</summary>
public enum AutomationPlanWarningDto
{
    /// <summary>The physical key remains visible to the foreground application.</summary>
    ForegroundKeyNotSuppressed = 0,
}
