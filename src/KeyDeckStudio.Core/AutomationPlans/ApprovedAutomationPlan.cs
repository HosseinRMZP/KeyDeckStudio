using System.Collections.ObjectModel;

namespace KeyDeckStudio.Core.AutomationPlans;

/// <summary>An immutable, fully reviewed automation snapshot with no raw intent text.</summary>
public sealed class ApprovedAutomationPlan
{
    /// <summary>Initializes a reviewed plan snapshot without persistence or execution behavior.</summary>
    public ApprovedAutomationPlan(
        Guid planId,
        Guid sourceProposalId,
        ApprovedAutomationPlanTrigger trigger,
        IEnumerable<ApprovedAutomationPlanStep> steps,
        AutomationExecutionPolicy executionPolicy,
        IEnumerable<AutomationPermissionRequirement> requiredPermissions,
        IEnumerable<AutomationPlanWarning> warnings,
        DateTimeOffset approvedAtUtc)
    {
        ArgumentNullException.ThrowIfNull(trigger);
        ArgumentNullException.ThrowIfNull(steps);
        ArgumentNullException.ThrowIfNull(requiredPermissions);
        ArgumentNullException.ThrowIfNull(warnings);

        PlanId = planId;
        SourceProposalId = sourceProposalId;
        Trigger = trigger;
        Steps = new ReadOnlyCollection<ApprovedAutomationPlanStep>(steps.ToArray());
        ExecutionPolicy = executionPolicy;
        RequiredPermissions = new ReadOnlyCollection<AutomationPermissionRequirement>(
            requiredPermissions.Distinct().OrderBy(value => value).ToArray());
        Warnings = new ReadOnlyCollection<AutomationPlanWarning>(warnings.Distinct().ToArray());
        ApprovedAtUtc = approvedAtUtc;
    }

    /// <summary>Gets the stable local plan identifier.</summary>
    public Guid PlanId { get; }

    /// <summary>Gets the transient proposal identifier explicitly confirmed by the user.</summary>
    public Guid SourceProposalId { get; }

    /// <summary>Gets the reviewed trigger snapshot.</summary>
    public ApprovedAutomationPlanTrigger Trigger { get; }

    /// <summary>Gets the reviewed ordered step snapshot.</summary>
    public IReadOnlyList<ApprovedAutomationPlanStep> Steps { get; }

    /// <summary>Gets the reviewed execution policy.</summary>
    public AutomationExecutionPolicy ExecutionPolicy { get; }

    /// <summary>Gets the derived reviewed permissions.</summary>
    public IReadOnlyList<AutomationPermissionRequirement> RequiredPermissions { get; }

    /// <summary>Gets the safe warnings acknowledged during review.</summary>
    public IReadOnlyList<AutomationPlanWarning> Warnings { get; }

    /// <summary>Gets the UTC approval time.</summary>
    public DateTimeOffset ApprovedAtUtc { get; }
}

/// <summary>Reviewed trigger data copied out of an inert proposal.</summary>
public sealed record ApprovedAutomationPlanTrigger(
    AutomationPlanTriggerKind Kind,
    string? DeviceId = null,
    ushort? ScanCode = null,
    ushort? VirtualKey = null,
    bool? IsExtended = null,
    string? ApplicationReferenceId = null);

/// <summary>Reviewed typed step data copied out of an inert proposal.</summary>
public sealed class ApprovedAutomationPlanStep
{
    /// <summary>Initializes one immutable approved step.</summary>
    public ApprovedAutomationPlanStep(
        Guid stepId,
        AutomationPlanActionType actionType,
        AutomationPlanRunMode runMode,
        int timeoutMilliseconds,
        IEnumerable<Guid> dependsOn,
        string? textValue,
        string? applicationReferenceId,
        string? mediaReferenceId)
    {
        ArgumentNullException.ThrowIfNull(dependsOn);
        StepId = stepId;
        ActionType = actionType;
        RunMode = runMode;
        TimeoutMilliseconds = timeoutMilliseconds;
        DependsOn = new ReadOnlyCollection<Guid>(dependsOn.ToArray());
        TextValue = textValue;
        ApplicationReferenceId = applicationReferenceId;
        MediaReferenceId = mediaReferenceId;
    }

    /// <summary>Gets the stable step identifier within this plan.</summary>
    public Guid StepId { get; }

    /// <summary>Gets the closed action type.</summary>
    public AutomationPlanActionType ActionType { get; }

    /// <summary>Gets the reviewed run mode.</summary>
    public AutomationPlanRunMode RunMode { get; }

    /// <summary>Gets the bounded timeout.</summary>
    public int TimeoutMilliseconds { get; }

    /// <summary>Gets the reviewed dependency snapshot.</summary>
    public IReadOnlyList<Guid> DependsOn { get; }

    /// <summary>Gets approved explicit text when required.</summary>
    public string? TextValue { get; }

    /// <summary>Gets an opaque approved application reference.</summary>
    public string? ApplicationReferenceId { get; }

    /// <summary>Gets an opaque approved media reference.</summary>
    public string? MediaReferenceId { get; }
}
