using KeyDeckStudio.Core.AutomationPlans;

namespace KeyDeckStudio.Application.AutomationPlans;

/// <summary>Production-disabled orchestration of explicit approval through gated key promotion.</summary>
public sealed class LocalAutomationWorkflow(
    IAutomationPlanRepository planRepository,
    AutomationPlanAssignmentService assignmentService,
    AutomationPlanBindingPromotionService promotionService)
{
    /// <summary>Processes one exact user-reviewed proposal without executing provider output.</summary>
    public async Task<LocalAutomationWorkflowResult> SaveAndAssignAsync(
        LocalAutomationWorkflowRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        ValidateRequest(request);
        cancellationToken.ThrowIfCancellationRequested();

        var approval = AutomationPlanApprovalService.Approve(
            request.Proposal,
            request.ConfirmedProposalId,
            request.PlanId,
            request.OccurredAtUtc);
        if (!approval.IsApproved || approval.Plan is null)
        {
            return new LocalAutomationWorkflowResult(approval.Status switch
            {
                AutomationPlanApprovalStatus.ProposalChanged => LocalAutomationWorkflowStatus.ProposalChanged,
                AutomationPlanApprovalStatus.MissingInformation => LocalAutomationWorkflowStatus.MissingInformation,
                _ => LocalAutomationWorkflowStatus.InvalidProposal,
            });
        }

        var saved = await planRepository.SaveAsync(
            new AutomationPlanWriteRequest(
                approval.Plan,
                request.PlanOperationId,
                request.ExpectedPlanRevision,
                request.OccurredAtUtc),
            cancellationToken).ConfigureAwait(false);
        if (saved.Status is not (AutomationPlanWriteStatus.Applied or AutomationPlanWriteStatus.ExactReplay) ||
            saved.StoredPlan is null)
        {
            return new LocalAutomationWorkflowResult(
                saved.Status == AutomationPlanWriteStatus.StaleRevision
                    ? LocalAutomationWorkflowStatus.PlanRevisionConflict
                    : LocalAutomationWorkflowStatus.PlanConflict);
        }

        var assigned = await assignmentService.AssignAsync(
            new AutomationPlanAssignmentRequest(
                request.PlanId,
                saved.StoredPlan.Revision,
                request.BindingId,
                request.AssignmentOperationId,
                request.ExpectedAssignmentRevision),
            cancellationToken).ConfigureAwait(false);
        if (assigned.Status is not (
            AutomationPlanAssignmentStatus.Assigned or AutomationPlanAssignmentStatus.ExactReplay) ||
            assigned.AssignmentRevision is null)
        {
            return new LocalAutomationWorkflowResult(
                LocalAutomationWorkflowStatus.AssignmentRejected,
                saved.StoredPlan.Revision,
                AssignmentStatus: assigned.Status);
        }

        var promoted = await promotionService.PromoteAsync(
            new AutomationPlanBindingPromotionRequest(
                request.BindingId,
                assigned.AssignmentRevision.Value,
                saved.StoredPlan.Revision,
                request.PromotionOperationId),
            cancellationToken).ConfigureAwait(false);
        var status = promoted.Status switch
        {
            AutomationPlanBindingPromotionStatus.Promoted => LocalAutomationWorkflowStatus.Promoted,
            AutomationPlanBindingPromotionStatus.ExactReplay => LocalAutomationWorkflowStatus.ExactReplay,
            AutomationPlanBindingPromotionStatus.RequiresRuntimeUpgrade =>
                LocalAutomationWorkflowStatus.SavedAsDraftRequiresRuntimeUpgrade,
            _ => LocalAutomationWorkflowStatus.PromotionRejected,
        };
        return new LocalAutomationWorkflowResult(
            status,
            saved.StoredPlan.Revision,
            assigned.AssignmentRevision,
            assigned.Status,
            promoted.Status);
    }

    private static void ValidateRequest(LocalAutomationWorkflowRequest request)
    {
        if (request.Proposal is null || request.ConfirmedProposalId == Guid.Empty ||
            request.PlanId == Guid.Empty || request.BindingId == Guid.Empty ||
            request.PlanOperationId == Guid.Empty || request.AssignmentOperationId == Guid.Empty ||
            request.PromotionOperationId == Guid.Empty || request.ExpectedPlanRevision < 0 ||
            request.ExpectedAssignmentRevision < 0 || request.OccurredAtUtc.Offset != TimeSpan.Zero)
        {
            throw new ArgumentException("Local automation workflow request is invalid.", nameof(request));
        }
    }
}

/// <summary>Exact identifiers and revisions for one explicitly reviewed local workflow.</summary>
public sealed record LocalAutomationWorkflowRequest(
    AutomationPlanProposal Proposal,
    Guid ConfirmedProposalId,
    Guid PlanId,
    int ExpectedPlanRevision,
    Guid PlanOperationId,
    Guid BindingId,
    int ExpectedAssignmentRevision,
    Guid AssignmentOperationId,
    Guid PromotionOperationId,
    DateTimeOffset OccurredAtUtc);

/// <summary>Closed end-to-end local workflow outcomes.</summary>
public enum LocalAutomationWorkflowStatus
{
    /// <summary>A Phase 1-compatible binding was persisted.</summary>
    Promoted = 0,
    /// <summary>The exact complete workflow had already been persisted.</summary>
    ExactReplay = 1,
    /// <summary>The plan and draft were saved but require a newer media runtime.</summary>
    SavedAsDraftRequiresRuntimeUpgrade = 2,
    /// <summary>The preview changed before explicit confirmation.</summary>
    ProposalChanged = 3,
    /// <summary>The proposal failed structural validation.</summary>
    InvalidProposal = 4,
    /// <summary>The proposal still contains unresolved information.</summary>
    MissingInformation = 5,
    /// <summary>The approved-plan revision changed.</summary>
    PlanRevisionConflict = 6,
    /// <summary>The approved-plan operation conflicted with stored state.</summary>
    PlanConflict = 7,
    /// <summary>The assignment stage failed closed.</summary>
    AssignmentRejected = 8,
    /// <summary>The promotion stage failed closed.</summary>
    PromotionRejected = 9,
}

/// <summary>Safe workflow result with only revision and closed-stage metadata.</summary>
public sealed record LocalAutomationWorkflowResult(
    LocalAutomationWorkflowStatus Status,
    int? PlanRevision = null,
    int? AssignmentRevision = null,
    AutomationPlanAssignmentStatus? AssignmentStatus = null,
    AutomationPlanBindingPromotionStatus? PromotionStatus = null);
