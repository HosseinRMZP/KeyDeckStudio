namespace KeyDeckStudio.Infrastructure.Persistence.Entities;

internal sealed class LocalMediaPlaylistEntity
{
    public Guid Id { get; set; }

    public int SchemaVersion { get; set; }

    public string PayloadJson { get; set; } = string.Empty;

    public long Revision { get; set; }

    public DateTimeOffset UpdatedAtUtc { get; set; }
}
