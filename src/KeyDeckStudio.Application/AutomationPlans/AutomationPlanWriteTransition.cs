using KeyDeckStudio.Core.AutomationPlans;

namespace KeyDeckStudio.Application.AutomationPlans;

/// <summary>Pure optimistic and idempotent transition used by future repository adapters.</summary>
public static class AutomationPlanWriteTransition
{
    /// <summary>Evaluates one write without I/O or side effects.</summary>
    public static AutomationPlanWriteDecision Evaluate(
        StoredAutomationPlan? current,
        AutomationPlanWriteRequest request)
    {
        ValidateRequest(request);
        if (current is null)
        {
            return request.ExpectedRevision == 0
                ? Applied(request, revision: 1)
                : new AutomationPlanWriteDecision(AutomationPlanWriteStatus.StaleRevision, null);
        }

        ValidateStored(current);
        if (current.Plan.PlanId != request.Plan.PlanId)
        {
            return new AutomationPlanWriteDecision(AutomationPlanWriteStatus.Conflict, current);
        }

        if (current.LastOperationId == request.OperationId)
        {
            var exactReplay = current.LastExpectedRevision == request.ExpectedRevision &&
                              PlansAreEquivalent(current.Plan, request.Plan);
            return new AutomationPlanWriteDecision(
                exactReplay ? AutomationPlanWriteStatus.ExactReplay : AutomationPlanWriteStatus.Conflict,
                current);
        }

        return request.ExpectedRevision == current.Revision
            ? Applied(request, checked(current.Revision + 1))
            : new AutomationPlanWriteDecision(AutomationPlanWriteStatus.StaleRevision, current);
    }

    private static AutomationPlanWriteDecision Applied(AutomationPlanWriteRequest request, int revision) =>
        new(
            AutomationPlanWriteStatus.Applied,
            new StoredAutomationPlan(
                request.Plan,
                revision,
                request.OperationId,
                request.ExpectedRevision,
                request.OccurredAtUtc));

    private static void ValidateRequest(AutomationPlanWriteRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(request.Plan);
        if (request.Plan.PlanId == Guid.Empty ||
            request.OperationId == Guid.Empty ||
            request.ExpectedRevision < 0 ||
            request.OccurredAtUtc.Offset != TimeSpan.Zero ||
            !ApprovedAutomationPlanValidator.Validate(request.Plan).IsReadyToSave)
        {
            throw new ArgumentException("The automation plan write request is invalid.", nameof(request));
        }
    }

    private static void ValidateStored(StoredAutomationPlan stored)
    {
        if (stored.Plan is null ||
            stored.Plan.PlanId == Guid.Empty ||
            stored.Revision <= 0 ||
            stored.LastOperationId == Guid.Empty ||
            stored.LastExpectedRevision < 0 ||
            stored.UpdatedAtUtc.Offset != TimeSpan.Zero ||
            !ApprovedAutomationPlanValidator.Validate(stored.Plan).IsReadyToSave)
        {
            throw new ArgumentException("The stored automation plan is invalid.", nameof(stored));
        }
    }

    private static bool PlansAreEquivalent(ApprovedAutomationPlan left, ApprovedAutomationPlan right) =>
        left.PlanId == right.PlanId &&
        left.SourceProposalId == right.SourceProposalId &&
        left.Trigger == right.Trigger &&
        left.ExecutionPolicy == right.ExecutionPolicy &&
        left.ApprovedAtUtc == right.ApprovedAtUtc &&
        left.RequiredPermissions.SequenceEqual(right.RequiredPermissions) &&
        left.Warnings.SequenceEqual(right.Warnings) &&
        left.Steps.Count == right.Steps.Count &&
        left.Steps.Select((step, index) => StepsAreEquivalent(step, right.Steps[index])).All(value => value);

    private static bool StepsAreEquivalent(
        ApprovedAutomationPlanStep left,
        ApprovedAutomationPlanStep right) =>
        left.StepId == right.StepId &&
        left.ActionType == right.ActionType &&
        left.RunMode == right.RunMode &&
        left.TimeoutMilliseconds == right.TimeoutMilliseconds &&
        left.DependsOn.SequenceEqual(right.DependsOn) &&
        string.Equals(left.TextValue, right.TextValue, StringComparison.Ordinal) &&
        string.Equals(left.ApplicationReferenceId, right.ApplicationReferenceId, StringComparison.Ordinal) &&
        string.Equals(left.MediaReferenceId, right.MediaReferenceId, StringComparison.Ordinal);
}
