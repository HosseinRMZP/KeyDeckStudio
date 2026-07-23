namespace KeyDeckStudio.Infrastructure.Persistence.Entities;

internal sealed class AutomationProfileEntity
{
    public Guid Id { get; set; }
    public int Version { get; set; }
    public required string Name { get; set; }
    public long Revision { get; set; }
    public Guid DefaultLayerId { get; set; }
    public Guid ActiveLayerId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
}
