using System.Collections.ObjectModel;

namespace KeyDeckStudio.Core.AutomationPlans;

/// <summary>One typed inert step inside a proposal.</summary>
public sealed class AutomationPlanStep
{
    /// <summary>Initializes one step without executing or resolving any resource.</summary>
    public AutomationPlanStep(
        Guid stepId,
        AutomationPlanActionType actionType,
        AutomationPlanRunMode runMode = AutomationPlanRunMode.Sequential,
        int timeoutMilliseconds = 10_000,
        IEnumerable<Guid>? dependsOn = null,
        string? textValue = null,
        string? applicationReferenceId = null,
        string? mediaReferenceId = null)
    {
        StepId = stepId;
        ActionType = actionType;
        RunMode = runMode;
        TimeoutMilliseconds = timeoutMilliseconds;
        DependsOn = new ReadOnlyCollection<Guid>((dependsOn?.ToArray() ?? []));
        TextValue = textValue;
        ApplicationReferenceId = applicationReferenceId;
        MediaReferenceId = mediaReferenceId;
    }

    /// <summary>Gets the proposal-local step identifier.</summary>
    public Guid StepId { get; }

    /// <summary>Gets the closed action category.</summary>
    public AutomationPlanActionType ActionType { get; }

    /// <summary>Gets the reviewed ordering mode.</summary>
    public AutomationPlanRunMode RunMode { get; }

    /// <summary>Gets the bounded proposed timeout.</summary>
    public int TimeoutMilliseconds { get; }

    /// <summary>Gets proposal-local dependencies.</summary>
    public IReadOnlyList<Guid> DependsOn { get; }

    /// <summary>Gets explicit text only for a text step.</summary>
    public string? TextValue { get; }

    /// <summary>Gets an opaque user-selected application reference.</summary>
    public string? ApplicationReferenceId { get; }

    /// <summary>Gets an opaque user-selected media reference.</summary>
    public string? MediaReferenceId { get; }
}

/// <summary>Typed trigger proposed from explicit UI context or bounded analysis.</summary>
public sealed record AutomationTriggerProposal(
    AutomationPlanTriggerKind Kind,
    string? DeviceId = null,
    ushort? ScanCode = null,
    ushort? VirtualKey = null,
    bool? IsExtended = null,
    string? ApplicationReferenceId = null);
