using KeyDeckStudio.Core.Automation;
using KeyDeckStudio.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace KeyDeckStudio.Infrastructure.Persistence;

/// <summary>EF Core context for Phase 1 local state.</summary>
public sealed class KeyDeckDbContext(DbContextOptions<KeyDeckDbContext> options) : DbContext(options)
{
    internal DbSet<BindingEntity> Bindings => Set<BindingEntity>();

    internal DbSet<AutomationProfileEntity> AutomationProfiles => Set<AutomationProfileEntity>();

    internal DbSet<AutomationLayerEntity> AutomationLayers => Set<AutomationLayerEntity>();

    internal DbSet<AutomationPlanEntity> AutomationPlans => Set<AutomationPlanEntity>();

    internal DbSet<LocalMediaPlaylistEntity> LocalMediaPlaylists => Set<LocalMediaPlaylistEntity>();

    internal DbSet<AutomationPlanBindingDraftEntity> AutomationPlanBindingDrafts =>
        Set<AutomationPlanBindingDraftEntity>();

    internal DbSet<AutomationPlanBindingPromotionReceiptEntity> AutomationPlanBindingPromotionReceipts =>
        Set<AutomationPlanBindingPromotionReceiptEntity>();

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
            entity.Property(x => x.ExecutablePath).HasMaxLength(8192).IsRequired();
            entity.HasIndex(x => new { x.LayerId, x.DeviceId, x.ScanCode, x.IsExtended }).IsUnique();
            entity.HasOne<AutomationLayerEntity>()
                .WithMany()
                .HasForeignKey(x => x.LayerId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<AutomationProfileEntity>(entity =>
        {
            entity.ToTable("AutomationProfiles");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Name).HasMaxLength(AutomationProfile.MaximumNameLength).IsRequired();
            entity.HasIndex(x => x.Name).IsUnique();
        });

        modelBuilder.Entity<AutomationLayerEntity>(entity =>
        {
            entity.ToTable("AutomationLayers");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Name).HasMaxLength(AutomationLayer.MaximumNameLength).IsRequired();
            entity.HasIndex(x => new { x.ProfileId, x.Name }).IsUnique();
            entity.HasIndex(x => new { x.ProfileId, x.SortOrder }).IsUnique();
            entity.HasOne<AutomationProfileEntity>()
                .WithMany()
                .HasForeignKey(x => x.ProfileId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<AutomationPlanEntity>(entity =>
        {
            entity.ToTable("AutomationPlans", table =>
            {
                table.HasCheckConstraint("CK_AutomationPlans_SchemaVersion", "SchemaVersion = 1");
                table.HasCheckConstraint("CK_AutomationPlans_PayloadLength", "length(PayloadJson) BETWEEN 2 AND 32768");
                table.HasCheckConstraint("CK_AutomationPlans_Revision", "Revision > 0");
                table.HasCheckConstraint("CK_AutomationPlans_LastExpectedRevision", "LastExpectedRevision >= 0");
            });
            entity.HasKey(x => x.Id);
            entity.Property(x => x.PayloadJson).HasMaxLength(32_768).IsRequired();
            entity.Property(x => x.Revision).IsConcurrencyToken();
        });

        modelBuilder.Entity<LocalMediaPlaylistEntity>(entity =>
        {
            entity.ToTable("LocalMediaPlaylists", table =>
            {
                table.HasCheckConstraint("CK_LocalMediaPlaylists_SchemaVersion", "SchemaVersion = 1");
                table.HasCheckConstraint(
                    "CK_LocalMediaPlaylists_PayloadLength",
                    "length(PayloadJson) BETWEEN 2 AND 65536");
                table.HasCheckConstraint("CK_LocalMediaPlaylists_Revision", "Revision > 0");
            });
            entity.HasKey(x => x.Id);
            entity.Property(x => x.PayloadJson).HasMaxLength(65_536).IsRequired();
            entity.Property(x => x.Revision).IsConcurrencyToken();
        });

        modelBuilder.Entity<AutomationPlanBindingDraftEntity>(entity =>
        {
            entity.ToTable("AutomationPlanBindingDrafts", table =>
            {
                table.HasCheckConstraint("CK_AutomationPlanBindingDrafts_SchemaVersion", "SchemaVersion = 1");
                table.HasCheckConstraint("CK_AutomationPlanBindingDrafts_PlanRevision", "PlanRevision > 0");
                table.HasCheckConstraint("CK_AutomationPlanBindingDrafts_AssignmentRevision", "AssignmentRevision > 0");
                table.HasCheckConstraint("CK_AutomationPlanBindingDrafts_LastExpectedRevision", "LastExpectedAssignmentRevision >= 0");
                table.HasCheckConstraint("CK_AutomationPlanBindingDrafts_PayloadLength", "length(PayloadJson) BETWEEN 2 AND 65536");
            });
            entity.HasKey(x => x.Id);
            entity.Property(x => x.DeviceId).HasMaxLength(128).IsRequired();
            entity.Property(x => x.PayloadJson).HasMaxLength(65_536).IsRequired();
            entity.Property(x => x.AssignmentRevision).IsConcurrencyToken();
            entity.HasIndex(x => new { x.DeviceId, x.ScanCode, x.IsExtended }).IsUnique();
        });

        modelBuilder.Entity<AutomationPlanBindingPromotionReceiptEntity>(entity =>
        {
            entity.ToTable("AutomationPlanBindingPromotionReceipts", table =>
            {
                table.HasCheckConstraint(
                    "CK_AutomationPlanBindingPromotionReceipts_FingerprintLength",
                    "length(BindingFingerprint) = 64");
            });
            entity.HasKey(x => x.OperationId);
            entity.Property(x => x.BindingFingerprint).HasMaxLength(64).IsRequired();
            entity.HasIndex(x => new { x.BindingId, x.CompletedAtUtcTicks });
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
