namespace KeyDeckStudio.Infrastructure.Persistence.Entities;

internal sealed class AutomationLayerEntity
{
    public Guid Id { get; set; }
    public Guid ProfileId { get; set; }
    public required string Name { get; set; }
    public bool IsEnabled { get; set; }
    public int SortOrder { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
}
