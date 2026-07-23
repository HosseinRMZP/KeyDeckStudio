using KeyDeckStudio.Core.AutomationPlans;

namespace KeyDeckStudio.Application.AutomationPlans;

/// <summary>Creates inert approved snapshots only after an exact explicit proposal confirmation.</summary>
public static class AutomationPlanApprovalService
{
    /// <summary>Attempts to approve one fully resolved and validated proposal.</summary>
    public static AutomationPlanApprovalResult Approve(
        AutomationPlanProposal proposal,
        Guid confirmedProposalId,
        Guid planId,
        DateTimeOffset approvedAtUtc)
    {
        ArgumentNullException.ThrowIfNull(proposal);
        if (confirmedProposalId == Guid.Empty)
        {
            throw new ArgumentException("A confirmed proposal ID is required.", nameof(confirmedProposalId));
        }

        if (planId == Guid.Empty)
        {
            throw new ArgumentException("A plan ID is required.", nameof(planId));
        }

        if (approvedAtUtc.Offset != TimeSpan.Zero)
        {
            throw new ArgumentException("Approval time must use UTC.", nameof(approvedAtUtc));
        }

        if (proposal.ProposalId != confirmedProposalId)
        {
            return new AutomationPlanApprovalResult(AutomationPlanApprovalStatus.ProposalChanged);
        }

        var validation = AutomationPlanValidator.Validate(proposal);
        if (!validation.IsValid)
        {
            return new AutomationPlanApprovalResult(AutomationPlanApprovalStatus.InvalidProposal);
        }

        if (!validation.IsReadyToSave || proposal.DetectedTrigger is null)
        {
            return new AutomationPlanApprovalResult(AutomationPlanApprovalStatus.MissingInformation);
        }

        var trigger = proposal.DetectedTrigger;
        var approved = new ApprovedAutomationPlan(
            planId,
            proposal.ProposalId,
            new ApprovedAutomationPlanTrigger(
                trigger.Kind,
                trigger.DeviceId,
                trigger.ScanCode,
                trigger.VirtualKey,
                trigger.IsExtended,
                trigger.ApplicationReferenceId),
            proposal.Steps.Select(step => new ApprovedAutomationPlanStep(
                step.StepId,
                step.ActionType,
                step.RunMode,
                step.TimeoutMilliseconds,
                step.DependsOn,
                step.TextValue,
                step.ApplicationReferenceId,
                step.MediaReferenceId)),
            proposal.ExecutionPolicy,
            proposal.RequiredPermissions,
            proposal.Warnings,
            approvedAtUtc);
        return new AutomationPlanApprovalResult(AutomationPlanApprovalStatus.Approved, approved);
    }
}

/// <summary>Closed result states for an explicit approval attempt.</summary>
public enum AutomationPlanApprovalStatus
{
    /// <summary>A new inert approved snapshot was created.</summary>
    Approved = 0,

    /// <summary>The preview changed after the user's confirmation.</summary>
    ProposalChanged = 1,

    /// <summary>The provider output failed structural validation.</summary>
    InvalidProposal = 2,

    /// <summary>Required trigger or action information is unresolved.</summary>
    MissingInformation = 3,
}

/// <summary>Result containing an approved snapshot only on success.</summary>
public sealed record AutomationPlanApprovalResult(
    AutomationPlanApprovalStatus Status,
    ApprovedAutomationPlan? Plan = null)
{
    /// <summary>Gets whether approval created a safe inert snapshot.</summary>
    public bool IsApproved => Status == AutomationPlanApprovalStatus.Approved && Plan is not null;
}
