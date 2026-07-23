namespace KeyDeckStudio.Infrastructure.Persistence.Entities;

internal sealed class AutomationPlanEntity
{
    public Guid Id { get; set; }

    public int SchemaVersion { get; set; }

    public required string PayloadJson { get; set; }

    public int Revision { get; set; }

    public Guid LastOperationId { get; set; }

    public int LastExpectedRevision { get; set; }

    public DateTimeOffset UpdatedAtUtc { get; set; }
}
