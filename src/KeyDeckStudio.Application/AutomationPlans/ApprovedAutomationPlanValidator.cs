using KeyDeckStudio.Core.AutomationPlans;

namespace KeyDeckStudio.Application.AutomationPlans;

/// <summary>Revalidates approved or persisted plan snapshots without requiring raw intent text.</summary>
public static class ApprovedAutomationPlanValidator
{
    /// <summary>Validates one approved snapshot at a persistence or runtime trust boundary.</summary>
    public static AutomationPlanValidationResult Validate(ApprovedAutomationPlan plan)
    {
        ArgumentNullException.ThrowIfNull(plan);
        var issues = new List<AutomationPlanValidationIssue>();
        if (plan.PlanId == Guid.Empty)
        {
            issues.Add(new AutomationPlanValidationIssue(
                "approved_plan_id_invalid",
                AutomationPlanValidationSeverity.Error));
        }

        if (plan.ApprovedAtUtc == default || plan.ApprovedAtUtc.Offset != TimeSpan.Zero)
        {
            issues.Add(new AutomationPlanValidationIssue(
                "approved_time_invalid",
                AutomationPlanValidationSeverity.Error));
        }

        var validation = AutomationPlanValidator.Validate(new AutomationPlanProposal(
            plan.SourceProposalId,
            "Approved automation plan",
            AutomationIntentLanguage.Unknown,
            new AutomationTriggerProposal(
                plan.Trigger.Kind,
                plan.Trigger.DeviceId,
                plan.Trigger.ScanCode,
                plan.Trigger.VirtualKey,
                plan.Trigger.IsExtended,
                plan.Trigger.ApplicationReferenceId),
            plan.Steps.Select(step => new AutomationPlanStep(
                step.StepId,
                step.ActionType,
                step.RunMode,
                step.TimeoutMilliseconds,
                step.DependsOn,
                step.TextValue,
                step.ApplicationReferenceId,
                step.MediaReferenceId)),
            plan.ExecutionPolicy,
            plan.RequiredPermissions,
            [],
            plan.Warnings,
            1,
            "Approved automation plan"));
        issues.AddRange(validation.Issues);
        return new AutomationPlanValidationResult(issues);
    }
}
