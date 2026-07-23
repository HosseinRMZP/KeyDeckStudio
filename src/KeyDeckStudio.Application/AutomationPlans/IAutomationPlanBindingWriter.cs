using KeyDeckStudio.Core.Bindings;

namespace KeyDeckStudio.Application.AutomationPlans;

/// <summary>Idempotent optimistic persistence boundary for one compiled plan assignment.</summary>
public interface IAutomationPlanBindingWriter
{
    /// <summary>Writes one inert compiled binding without executing it.</summary>
    Task<AutomationPlanBindingWriteResult> WriteAsync(
        AutomationPlanBindingWriteRequest request,
        CancellationToken cancellationToken);
}

/// <summary>One reviewed plan-to-binding write request.</summary>
public sealed record AutomationPlanBindingWriteRequest(
    Guid PlanId,
    int PlanRevision,
    KeyBinding Binding,
    Guid OperationId,
    int ExpectedAssignmentRevision);

/// <summary>Closed optimistic assignment-write outcomes.</summary>
public enum AutomationPlanBindingWriteStatus
{
    /// <summary>The compiled binding was stored as a new assignment revision.</summary>
    Applied = 0,

    /// <summary>The exact operation was already stored without another effect.</summary>
    ExactReplay = 1,

    /// <summary>The expected assignment revision was stale or future.</summary>
    StaleRevision = 2,

    /// <summary>An operation, plan or binding identity was reused with different content.</summary>
    Conflict = 3,
}

/// <summary>Result of an assignment write.</summary>
public sealed record AutomationPlanBindingWriteResult(
    AutomationPlanBindingWriteStatus Status,
    int? AssignmentRevision = null);
