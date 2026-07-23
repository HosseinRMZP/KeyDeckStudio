namespace KeyDeckStudio.Infrastructure.Persistence.Entities;

internal sealed class BindingEntity
{
    public Guid Id { get; set; }

    public Guid LayerId { get; set; }

    public required string Name { get; set; }

    public required string DeviceId { get; set; }

    public int ScanCode { get; set; }

    public int VirtualKey { get; set; }

    public bool IsExtended { get; set; }

    public int Modifiers { get; set; }

    public required string TriggerKind { get; set; }

    public required string ExecutablePath { get; set; }

    public bool IsEnabled { get; set; }

    public bool AllowRepeat { get; set; }

    public int Version { get; set; }

    public DateTimeOffset CreatedAtUtc { get; set; }

    public DateTimeOffset UpdatedAtUtc { get; set; }
}
