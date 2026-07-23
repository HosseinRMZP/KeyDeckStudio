using System.Collections.ObjectModel;

namespace KeyDeckStudio.Core.AutomationPlans;

/// <summary>
/// Inert review data produced from a transient intent. This type has no execution behavior.
/// </summary>
public sealed class AutomationPlanProposal
{
    /// <summary>Largest supported step count in the first proposal boundary.</summary>
    public const int MaximumStepCount = 8;

    /// <summary>Initializes an immutable proposal snapshot.</summary>
    public AutomationPlanProposal(
        Guid proposalId,
        string originalUserText,
        AutomationIntentLanguage detectedLanguage,
        AutomationTriggerProposal? detectedTrigger,
        IEnumerable<AutomationPlanStep> steps,
        AutomationExecutionPolicy executionPolicy,
        IEnumerable<AutomationPermissionRequirement> requiredPermissions,
        IEnumerable<AutomationMissingInformation> missingInformation,
        IEnumerable<AutomationPlanWarning> warnings,
        decimal confidence,
        string humanReadableSummary)
    {
        ArgumentNullException.ThrowIfNull(originalUserText);
        ArgumentNullException.ThrowIfNull(steps);
        ArgumentNullException.ThrowIfNull(requiredPermissions);
        ArgumentNullException.ThrowIfNull(missingInformation);
        ArgumentNullException.ThrowIfNull(warnings);
        ArgumentNullException.ThrowIfNull(humanReadableSummary);

        ProposalId = proposalId;
        OriginalUserText = originalUserText;
        DetectedLanguage = detectedLanguage;
        DetectedTrigger = detectedTrigger;
        Steps = new ReadOnlyCollection<AutomationPlanStep>(steps.ToArray());
        ExecutionPolicy = executionPolicy;
        RequiredPermissions = new ReadOnlyCollection<AutomationPermissionRequirement>(requiredPermissions.Distinct().ToArray());
        MissingInformation = new ReadOnlyCollection<AutomationMissingInformation>(missingInformation.Distinct().ToArray());
        Warnings = new ReadOnlyCollection<AutomationPlanWarning>(warnings.Distinct().ToArray());
        Confidence = confidence;
        HumanReadableSummary = humanReadableSummary;
    }

    /// <summary>Gets the transient proposal identifier.</summary>
    public Guid ProposalId { get; }

    /// <summary>Gets transient user text. It must not be persisted or logged without explicit future consent.</summary>
    public string OriginalUserText { get; }

    /// <summary>Gets the detected request language.</summary>
    public AutomationIntentLanguage DetectedLanguage { get; }

    /// <summary>Gets the proposed trigger, when enough context exists.</summary>
    public AutomationTriggerProposal? DetectedTrigger { get; }

    /// <summary>Gets the immutable ordered step snapshot.</summary>
    public IReadOnlyList<AutomationPlanStep> Steps { get; }

    /// <summary>Gets the bounded execution policy.</summary>
    public AutomationExecutionPolicy ExecutionPolicy { get; }

    /// <summary>Gets capabilities that require explicit user review.</summary>
    public IReadOnlyList<AutomationPermissionRequirement> RequiredPermissions { get; }

    /// <summary>Gets unresolved data that blocks saving.</summary>
    public IReadOnlyList<AutomationMissingInformation> MissingInformation { get; }

    /// <summary>Gets safe warnings for the preview.</summary>
    public IReadOnlyList<AutomationPlanWarning> Warnings { get; }

    /// <summary>Gets provider confidence in the inclusive range zero through one.</summary>
    public decimal Confidence { get; }

    /// <summary>Gets a bounded provider-authored preview summary.</summary>
    public string HumanReadableSummary { get; }
}
