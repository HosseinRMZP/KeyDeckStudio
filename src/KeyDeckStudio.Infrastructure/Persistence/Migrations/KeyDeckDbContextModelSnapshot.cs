using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KeyDeckStudio.Infrastructure.Persistence.Migrations;

[DbContext(typeof(KeyDeckDbContext))]
internal sealed class KeyDeckDbContextModelSnapshot : ModelSnapshot
{
    protected override void BuildModel(ModelBuilder modelBuilder)
    {
        modelBuilder.HasAnnotation("ProductVersion", "10.0.10");

        modelBuilder.Entity("KeyDeckStudio.Infrastructure.Persistence.Entities.AppSettingEntity", entity =>
        {
            entity.Property<string>("Key").HasMaxLength(120).HasColumnType("TEXT");
            entity.Property<DateTimeOffset>("UpdatedAtUtc").HasColumnType("TEXT");
            entity.Property<string>("Value").IsRequired().HasMaxLength(2048).HasColumnType("TEXT");
            entity.HasKey("Key");
            entity.ToTable("AppSettings");
        });

        modelBuilder.Entity("KeyDeckStudio.Infrastructure.Persistence.Entities.BindingEntity", entity =>
        {
            entity.Property<Guid>("Id").ValueGeneratedOnAdd().HasColumnType("TEXT");
            entity.Property<DateTimeOffset>("CreatedAtUtc").HasColumnType("TEXT");
            entity.Property<bool>("AllowRepeat").HasColumnType("INTEGER");
            entity.Property<string>("DeviceId").IsRequired().HasMaxLength(128).HasColumnType("TEXT");
            entity.Property<string>("ExecutablePath").IsRequired().HasMaxLength(8192).HasColumnType("TEXT");
            entity.Property<bool>("IsEnabled").HasColumnType("INTEGER");
            entity.Property<bool>("IsExtended").HasColumnType("INTEGER");
            entity.Property<Guid>("LayerId").HasColumnType("TEXT");
            entity.Property<int>("Modifiers").HasColumnType("INTEGER");
            entity.Property<string>("Name").IsRequired().HasMaxLength(120).HasColumnType("TEXT");
            entity.Property<int>("ScanCode").HasColumnType("INTEGER");
            entity.Property<string>("TriggerKind").IsRequired().HasMaxLength(32).HasColumnType("TEXT");
            entity.Property<DateTimeOffset>("UpdatedAtUtc").HasColumnType("TEXT");
            entity.Property<int>("Version").HasColumnType("INTEGER");
            entity.Property<int>("VirtualKey").HasColumnType("INTEGER");
            entity.HasKey("Id");
            entity.HasIndex("LayerId", "DeviceId", "ScanCode", "IsExtended").IsUnique();
            entity.ToTable("Bindings");
        });

        modelBuilder.Entity("KeyDeckStudio.Infrastructure.Persistence.Entities.AutomationProfileEntity", entity =>
        {
            entity.Property<Guid>("Id").ValueGeneratedOnAdd().HasColumnType("TEXT");
            entity.Property<Guid>("ActiveLayerId").HasColumnType("TEXT");
            entity.Property<DateTimeOffset>("CreatedAtUtc").HasColumnType("TEXT");
            entity.Property<Guid>("DefaultLayerId").HasColumnType("TEXT");
            entity.Property<string>("Name").IsRequired().HasMaxLength(64).HasColumnType("TEXT");
            entity.Property<long>("Revision").HasColumnType("INTEGER");
            entity.Property<DateTimeOffset>("UpdatedAtUtc").HasColumnType("TEXT");
            entity.Property<int>("Version").HasColumnType("INTEGER");
            entity.HasKey("Id");
            entity.HasIndex("Name").IsUnique();
            entity.ToTable("AutomationProfiles");
        });

        modelBuilder.Entity("KeyDeckStudio.Infrastructure.Persistence.Entities.AutomationLayerEntity", entity =>
        {
            entity.Property<Guid>("Id").ValueGeneratedOnAdd().HasColumnType("TEXT");
            entity.Property<DateTimeOffset>("CreatedAtUtc").HasColumnType("TEXT");
            entity.Property<bool>("IsEnabled").HasColumnType("INTEGER");
            entity.Property<string>("Name").IsRequired().HasMaxLength(64).HasColumnType("TEXT");
            entity.Property<Guid>("ProfileId").HasColumnType("TEXT");
            entity.Property<int>("SortOrder").HasColumnType("INTEGER");
            entity.Property<DateTimeOffset>("UpdatedAtUtc").HasColumnType("TEXT");
            entity.HasKey("Id");
            entity.HasIndex("ProfileId", "Name").IsUnique();
            entity.HasIndex("ProfileId", "SortOrder").IsUnique();
            entity.ToTable("AutomationLayers");
        });

        modelBuilder.Entity("KeyDeckStudio.Infrastructure.Persistence.Entities.AutomationPlanEntity", entity =>
        {
            entity.Property<Guid>("Id").ValueGeneratedOnAdd().HasColumnType("TEXT");
            entity.Property<Guid>("LastOperationId").HasColumnType("TEXT");
            entity.Property<int>("LastExpectedRevision").HasColumnType("INTEGER");
            entity.Property<string>("PayloadJson").IsRequired().HasMaxLength(32768).HasColumnType("TEXT");
            entity.Property<int>("Revision").IsConcurrencyToken().HasColumnType("INTEGER");
            entity.Property<int>("SchemaVersion").HasColumnType("INTEGER");
            entity.Property<DateTimeOffset>("UpdatedAtUtc").HasColumnType("TEXT");
            entity.HasKey("Id");
            entity.ToTable("AutomationPlans", table =>
            {
                table.HasCheckConstraint("CK_AutomationPlans_LastExpectedRevision", "LastExpectedRevision >= 0");
                table.HasCheckConstraint("CK_AutomationPlans_PayloadLength", "length(PayloadJson) BETWEEN 2 AND 32768");
                table.HasCheckConstraint("CK_AutomationPlans_Revision", "Revision > 0");
                table.HasCheckConstraint("CK_AutomationPlans_SchemaVersion", "SchemaVersion = 1");
            });
        });

        modelBuilder.Entity("KeyDeckStudio.Infrastructure.Persistence.Entities.AutomationPlanBindingDraftEntity", entity =>
        {
            entity.Property<Guid>("Id").ValueGeneratedOnAdd().HasColumnType("TEXT");
            entity.Property<int>("AssignmentRevision").IsConcurrencyToken().HasColumnType("INTEGER");
            entity.Property<string>("DeviceId").IsRequired().HasMaxLength(128).HasColumnType("TEXT");
            entity.Property<bool>("IsExtended").HasColumnType("INTEGER");
            entity.Property<int>("LastExpectedAssignmentRevision").HasColumnType("INTEGER");
            entity.Property<Guid>("LastOperationId").HasColumnType("TEXT");
            entity.Property<string>("PayloadJson").IsRequired().HasMaxLength(65536).HasColumnType("TEXT");
            entity.Property<Guid>("PlanId").HasColumnType("TEXT");
            entity.Property<int>("PlanRevision").HasColumnType("INTEGER");
            entity.Property<int>("ScanCode").HasColumnType("INTEGER");
            entity.Property<int>("SchemaVersion").HasColumnType("INTEGER");
            entity.Property<DateTimeOffset>("UpdatedAtUtc").HasColumnType("TEXT");
            entity.HasKey("Id");
            entity.HasIndex("DeviceId", "ScanCode", "IsExtended").IsUnique();
            entity.ToTable("AutomationPlanBindingDrafts", table =>
            {
                table.HasCheckConstraint("CK_AutomationPlanBindingDrafts_AssignmentRevision", "AssignmentRevision > 0");
                table.HasCheckConstraint("CK_AutomationPlanBindingDrafts_LastExpectedRevision", "LastExpectedAssignmentRevision >= 0");
                table.HasCheckConstraint("CK_AutomationPlanBindingDrafts_PayloadLength", "length(PayloadJson) BETWEEN 2 AND 65536");
                table.HasCheckConstraint("CK_AutomationPlanBindingDrafts_PlanRevision", "PlanRevision > 0");
                table.HasCheckConstraint("CK_AutomationPlanBindingDrafts_SchemaVersion", "SchemaVersion = 1");
            });
        });

        modelBuilder.Entity("KeyDeckStudio.Infrastructure.Persistence.Entities.AutomationPlanBindingPromotionReceiptEntity", entity =>
        {
            entity.Property<Guid>("OperationId").ValueGeneratedOnAdd().HasColumnType("TEXT");
            entity.Property<Guid>("BindingId").HasColumnType("TEXT");
            entity.Property<string>("BindingFingerprint").IsRequired().HasMaxLength(64).HasColumnType("TEXT");
            entity.Property<long>("CompletedAtUtcTicks").HasColumnType("INTEGER");
            entity.HasKey("OperationId");
            entity.HasIndex("BindingId", "CompletedAtUtcTicks");
            entity.ToTable("AutomationPlanBindingPromotionReceipts", table =>
            {
                table.HasCheckConstraint(
                    "CK_AutomationPlanBindingPromotionReceipts_FingerprintLength",
                    "length(BindingFingerprint) = 64");
            });
        });

        modelBuilder.Entity("KeyDeckStudio.Infrastructure.Persistence.Entities.LocalMediaPlaylistEntity", entity =>
        {
            entity.Property<Guid>("Id").ValueGeneratedOnAdd().HasColumnType("TEXT");
            entity.Property<string>("PayloadJson").IsRequired().HasMaxLength(65536).HasColumnType("TEXT");
            entity.Property<long>("Revision").IsConcurrencyToken().HasColumnType("INTEGER");
            entity.Property<int>("SchemaVersion").HasColumnType("INTEGER");
            entity.Property<DateTimeOffset>("UpdatedAtUtc").HasColumnType("TEXT");
            entity.HasKey("Id");
            entity.ToTable("LocalMediaPlaylists", table =>
            {
                table.HasCheckConstraint(
                    "CK_LocalMediaPlaylists_PayloadLength",
                    "length(PayloadJson) BETWEEN 2 AND 65536");
                table.HasCheckConstraint("CK_LocalMediaPlaylists_Revision", "Revision > 0");
                table.HasCheckConstraint("CK_LocalMediaPlaylists_SchemaVersion", "SchemaVersion = 1");
            });
        });

        modelBuilder.Entity("KeyDeckStudio.Infrastructure.Persistence.Entities.AutomationLayerEntity", entity =>
        {
            entity.HasOne("KeyDeckStudio.Infrastructure.Persistence.Entities.AutomationProfileEntity", null)
                .WithMany()
                .HasForeignKey("ProfileId")
                .OnDelete(DeleteBehavior.Cascade)
                .IsRequired();
        });

        modelBuilder.Entity("KeyDeckStudio.Infrastructure.Persistence.Entities.BindingEntity", entity =>
        {
            entity.HasOne("KeyDeckStudio.Infrastructure.Persistence.Entities.AutomationLayerEntity", null)
                .WithMany()
                .HasForeignKey("LayerId")
                .OnDelete(DeleteBehavior.Cascade)
                .IsRequired();
        });
    }
}
