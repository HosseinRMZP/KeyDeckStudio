using KeyDeckStudio.Core.AutomationPlans;

namespace KeyDeckStudio.Application.AutomationPlans;

/// <summary>Optimistic persistence boundary for approved plans.</summary>
public interface IAutomationPlanRepository
{
    /// <summary>Atomically applies a validated write request.</summary>
    Task<AutomationPlanWriteDecision> SaveAsync(
        AutomationPlanWriteRequest request,
        CancellationToken cancellationToken);

    /// <summary>Gets one stored plan snapshot, or null when it does not exist.</summary>
    Task<StoredAutomationPlan?> GetAsync(Guid planId, CancellationToken cancellationToken);
}

/// <summary>One idempotent optimistic write command.</summary>
public sealed record AutomationPlanWriteRequest(
    ApprovedAutomationPlan Plan,
    Guid OperationId,
    int ExpectedRevision,
    DateTimeOffset OccurredAtUtc);

/// <summary>Stored metadata around one immutable approved-plan snapshot.</summary>
public sealed record StoredAutomationPlan(
    ApprovedAutomationPlan Plan,
    int Revision,
    Guid LastOperationId,
    int LastExpectedRevision,
    DateTimeOffset UpdatedAtUtc);

/// <summary>Closed optimistic write outcomes.</summary>
public enum AutomationPlanWriteStatus
{
    /// <summary>The write created a new revision.</summary>
    Applied = 0,

    /// <summary>The exact last operation was repeated without another write.</summary>
    ExactReplay = 1,

    /// <summary>The caller expected an old or future revision.</summary>
    StaleRevision = 2,

    /// <summary>An operation ID or plan identity was reused with different content.</summary>
    Conflict = 3,
}

/// <summary>Pure write decision for repository implementations.</summary>
public sealed record AutomationPlanWriteDecision(
    AutomationPlanWriteStatus Status,
    StoredAutomationPlan? StoredPlan);
