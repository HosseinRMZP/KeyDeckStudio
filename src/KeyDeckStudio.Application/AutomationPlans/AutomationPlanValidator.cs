using KeyDeckStudio.Core.Actions;
using KeyDeckStudio.Core.AutomationPlans;

namespace KeyDeckStudio.Application.AutomationPlans;

/// <summary>Validates proposal structure and save readiness without executing it.</summary>
public static class AutomationPlanValidator
{
    /// <summary>Largest accepted timeout for one proposed step.</summary>
    public const int MaximumStepTimeoutMilliseconds = 30_000;

    /// <summary>Largest accepted total timeout for the first sequential model.</summary>
    public const int MaximumTotalTimeoutMilliseconds = 120_000;

    /// <summary>Largest accepted preview summary.</summary>
    public const int MaximumSummaryLength = 1_000;

    /// <summary>Validates untrusted provider output before preview or persistence.</summary>
    public static AutomationPlanValidationResult Validate(AutomationPlanProposal proposal)
    {
        ArgumentNullException.ThrowIfNull(proposal);
        var issues = new List<AutomationPlanValidationIssue>();

        if (proposal.ProposalId == Guid.Empty)
        {
            AddError(issues, "proposal_id_invalid");
        }

        if (string.IsNullOrWhiteSpace(proposal.OriginalUserText) ||
            proposal.OriginalUserText.Length > AutomationIntentRequest.MaximumTextLength)
        {
            AddError(issues, "intent_text_invalid");
        }

        if (!Enum.IsDefined(proposal.DetectedLanguage) ||
            !Enum.IsDefined(proposal.ExecutionPolicy) ||
            proposal.Confidence is < 0 or > 1)
        {
            AddError(issues, "proposal_metadata_invalid");
        }

        if (string.IsNullOrWhiteSpace(proposal.HumanReadableSummary) ||
            proposal.HumanReadableSummary.Length > MaximumSummaryLength ||
            proposal.HumanReadableSummary.Any(char.IsControl))
        {
            AddError(issues, "proposal_summary_invalid");
        }

        if (proposal.Steps.Count > AutomationPlanProposal.MaximumStepCount)
        {
            AddError(issues, "step_count_invalid");
        }
        else if (proposal.Steps.Count == 0 &&
                 !proposal.MissingInformation.Contains(AutomationMissingInformation.Action))
        {
            AddError(issues, "action_missing_without_resolution_request");
        }

        ValidateSteps(proposal.Steps, proposal.MissingInformation, issues);
        ValidateTrigger(proposal, issues);
        ValidatePermissions(proposal, issues);
        ValidateEnumValues(proposal, issues);

        if (proposal.MissingInformation.Count > 0)
        {
            issues.Add(new AutomationPlanValidationIssue(
                "missing_information",
                AutomationPlanValidationSeverity.BlockingInformation));
        }

        return new AutomationPlanValidationResult(issues);
    }

    private static void ValidateSteps(
        IReadOnlyList<AutomationPlanStep> steps,
        IReadOnlyList<AutomationMissingInformation> missingInformation,
        ICollection<AutomationPlanValidationIssue> issues)
    {
        var seenStepIds = new HashSet<Guid>();
        var totalTimeout = 0;
        foreach (var step in steps)
        {
            if (step is null || step.StepId == Guid.Empty || !seenStepIds.Add(step.StepId))
            {
                AddError(issues, "step_identity_invalid");
                continue;
            }

            if (!Enum.IsDefined(step.ActionType) ||
                step.RunMode != AutomationPlanRunMode.Sequential ||
                step.TimeoutMilliseconds is <= 0 or > MaximumStepTimeoutMilliseconds)
            {
                AddError(issues, "step_metadata_invalid");
            }
            else
            {
                totalTimeout += step.TimeoutMilliseconds;
            }

            if (step.DependsOn.Any(dependency => dependency == Guid.Empty || !seenStepIds.Contains(dependency)) ||
                step.DependsOn.Count != step.DependsOn.Distinct().Count())
            {
                AddError(issues, "step_dependency_invalid");
            }

            ValidateStepParameters(step, missingInformation, issues);
        }

        for (var index = 0; index < steps.Count; index++)
        {
            var step = steps[index];
            if (step is not null &&
                step.ActionType == AutomationPlanActionType.WaitForMediaCompletion &&
                (index == 0 || steps[index - 1]?.ActionType != AutomationPlanActionType.PlayAudio))
            {
                AddError(issues, "media_wait_without_preceding_audio");
            }
        }

        if (totalTimeout > MaximumTotalTimeoutMilliseconds)
        {
            AddError(issues, "plan_timeout_invalid");
        }
    }

    private static void ValidateStepParameters(
        AutomationPlanStep step,
        IReadOnlyList<AutomationMissingInformation> missingInformation,
        ICollection<AutomationPlanValidationIssue> issues)
    {
        var hasText = step.TextValue is not null;
        var hasApplication = step.ApplicationReferenceId is not null;
        var hasMedia = step.MediaReferenceId is not null;
        var isValid = step.ActionType switch
        {
            AutomationPlanActionType.OpenNotepad => !hasText && !hasApplication && !hasMedia,
            AutomationPlanActionType.OpenApplication => !hasText && !hasMedia &&
                (IsValidOpaqueReference(step.ApplicationReferenceId) ||
                 (!hasApplication && missingInformation.Contains(AutomationMissingInformation.Application))),
            AutomationPlanActionType.PlayAudio => !hasText && !hasApplication &&
                (IsValidOpaqueReference(step.MediaReferenceId) ||
                 (!hasMedia && missingInformation.Contains(AutomationMissingInformation.Audio))),
            AutomationPlanActionType.PlayVideo => !hasText && !hasApplication &&
                (IsValidOpaqueReference(step.MediaReferenceId) ||
                 (!hasMedia && missingInformation.Contains(AutomationMissingInformation.Video))),
            AutomationPlanActionType.WaitForMediaCompletion =>
                !hasText && !hasApplication && !hasMedia,
            AutomationPlanActionType.InsertText => !hasApplication && !hasMedia &&
                IsValidText(step.TextValue),
            _ => false,
        };
        if (!isValid)
        {
            AddError(issues, "step_parameters_invalid");
        }
    }

    private static bool IsValidText(string? value) =>
        !string.IsNullOrWhiteSpace(value) &&
        value.Length <= InsertTextAction.MaximumTextLength &&
        !value.Any(char.IsControl);

    private static bool IsValidOpaqueReference(string? value) =>
        value is not null && value.Length is > 0 and <= 128 && !value.Any(char.IsControl);

    private static void ValidateTrigger(
        AutomationPlanProposal proposal,
        ICollection<AutomationPlanValidationIssue> issues)
    {
        if (proposal.DetectedTrigger is null)
        {
            if (!proposal.MissingInformation.Contains(AutomationMissingInformation.Trigger))
            {
                AddError(issues, "trigger_missing_without_resolution_request");
            }

            return;
        }

        var trigger = proposal.DetectedTrigger;
        var isValid = trigger.Kind switch
        {
            AutomationPlanTriggerKind.Press or AutomationPlanTriggerKind.Hold =>
                !string.IsNullOrWhiteSpace(trigger.DeviceId) && trigger.DeviceId.Length <= 512 &&
                trigger.ScanCode is > 0 && trigger.VirtualKey is > 0 && trigger.IsExtended.HasValue &&
                trigger.ApplicationReferenceId is null,
            AutomationPlanTriggerKind.AppStarted =>
                IsValidOpaqueReference(trigger.ApplicationReferenceId) && trigger.DeviceId is null &&
                trigger.ScanCode is null && trigger.VirtualKey is null && trigger.IsExtended is null,
            AutomationPlanTriggerKind.ManualButton =>
                trigger.DeviceId is null && trigger.ScanCode is null && trigger.VirtualKey is null &&
                trigger.IsExtended is null && trigger.ApplicationReferenceId is null,
            _ => false,
        };
        if (!isValid)
        {
            AddError(issues, "trigger_invalid");
        }
    }

    private static void ValidatePermissions(
        AutomationPlanProposal proposal,
        ICollection<AutomationPlanValidationIssue> issues)
    {
        var expected = AutomationPermissionAnalyzer.Analyze(proposal.Steps);
        if (!expected.SequenceEqual(proposal.RequiredPermissions.OrderBy(permission => permission)))
        {
            AddError(issues, "permissions_do_not_match_steps");
        }
    }

    private static void ValidateEnumValues(
        AutomationPlanProposal proposal,
        ICollection<AutomationPlanValidationIssue> issues)
    {
        if (proposal.RequiredPermissions.Any(permission => !Enum.IsDefined(permission)) ||
            proposal.MissingInformation.Any(information => !Enum.IsDefined(information)) ||
            proposal.Warnings.Any(warning => !Enum.IsDefined(warning)))
        {
            AddError(issues, "proposal_enum_value_invalid");
        }
    }

    private static void AddError(ICollection<AutomationPlanValidationIssue> issues, string code) =>
        issues.Add(new AutomationPlanValidationIssue(code, AutomationPlanValidationSeverity.Error));
}

/// <summary>Severity of one safe validation issue.</summary>
public enum AutomationPlanValidationSeverity
{
    /// <summary>The proposal structure is invalid.</summary>
    Error = 0,

    /// <summary>The proposal is safe to preview but cannot yet be saved.</summary>
    BlockingInformation = 1,
}

/// <summary>Safe typed validation issue that never contains user text.</summary>
public sealed record AutomationPlanValidationIssue(
    string Code,
    AutomationPlanValidationSeverity Severity);

/// <summary>Result of validating one inert proposal.</summary>
public sealed class AutomationPlanValidationResult
{
    private readonly IReadOnlyList<AutomationPlanValidationIssue> issueSnapshot;

    /// <summary>Initializes a validation result from a defensive issue snapshot.</summary>
    public AutomationPlanValidationResult(IEnumerable<AutomationPlanValidationIssue> issues)
    {
        ArgumentNullException.ThrowIfNull(issues);
        issueSnapshot = issues.ToArray();
    }

    /// <summary>Gets the safe issue snapshot.</summary>
    public IReadOnlyList<AutomationPlanValidationIssue> Issues => issueSnapshot;

    /// <summary>Gets whether the proposal is structurally valid for preview.</summary>
    public bool IsValid => Issues.All(issue => issue.Severity != AutomationPlanValidationSeverity.Error);

    /// <summary>Gets whether no unresolved information blocks an explicit future save.</summary>
    public bool IsReadyToSave => IsValid &&
        Issues.All(issue => issue.Severity != AutomationPlanValidationSeverity.BlockingInformation);
}
