using KeyDeckStudio.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace KeyDeckStudio.Infrastructure.Persistence;

/// <summary>EF Core context for Phase 1 local state.</summary>
public sealed class KeyDeckDbContext(DbContextOptions<KeyDeckDbContext> options) : DbContext(options)
{
    internal DbSet<BindingEntity> Bindings => Set<BindingEntity>();

    internal DbSet<AppSettingEntity> AppSettings => Set<AppSettingEntity>();

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);

        modelBuilder.Entity<BindingEntity>(entity =>
        {
            entity.ToTable("Bindings");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Name).HasMaxLength(120).IsRequired();
            entity.Property(x => x.DeviceId).HasMaxLength(128).IsRequired();
            entity.Property(x => x.TriggerKind).HasMaxLength(32).IsRequired();
            entity.Property(x => x.ExecutablePath).HasMaxLength(1024).IsRequired();
            entity.HasIndex(x => new { x.DeviceId, x.ScanCode, x.IsExtended });
        });

        modelBuilder.Entity<AppSettingEntity>(entity =>
        {
            entity.ToTable("AppSettings");
            entity.HasKey(x => x.Key);
            entity.Property(x => x.Key).HasMaxLength(120);
            entity.Property(x => x.Value).HasMaxLength(2048).IsRequired();
        });
    }
}
