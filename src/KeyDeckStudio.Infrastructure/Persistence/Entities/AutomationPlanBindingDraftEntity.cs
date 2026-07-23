namespace KeyDeckStudio.Infrastructure.Persistence.Entities;

internal sealed class AutomationPlanBindingDraftEntity
{
    public Guid Id { get; set; }

    public int SchemaVersion { get; set; }

    public Guid PlanId { get; set; }

    public int PlanRevision { get; set; }

    public required string DeviceId { get; set; }

    public int ScanCode { get; set; }

    public bool IsExtended { get; set; }

    public required string PayloadJson { get; set; }

    public int AssignmentRevision { get; set; }

    public Guid LastOperationId { get; set; }

    public int LastExpectedAssignmentRevision { get; set; }

    public DateTimeOffset UpdatedAtUtc { get; set; }
}
