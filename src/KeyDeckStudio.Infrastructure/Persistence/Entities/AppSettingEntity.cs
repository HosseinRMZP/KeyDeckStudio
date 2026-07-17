namespace KeyDeckStudio.Infrastructure.Persistence.Entities;

internal sealed class AppSettingEntity
{
    public required string Key { get; set; }

    public required string Value { get; set; }

    public DateTimeOffset UpdatedAtUtc { get; set; }
}
