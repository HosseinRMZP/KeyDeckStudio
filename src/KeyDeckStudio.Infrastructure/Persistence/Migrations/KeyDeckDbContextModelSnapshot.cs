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
            entity.Property<int>("Modifiers").HasColumnType("INTEGER");
            entity.Property<string>("Name").IsRequired().HasMaxLength(120).HasColumnType("TEXT");
            entity.Property<int>("ScanCode").HasColumnType("INTEGER");
            entity.Property<string>("TriggerKind").IsRequired().HasMaxLength(32).HasColumnType("TEXT");
            entity.Property<DateTimeOffset>("UpdatedAtUtc").HasColumnType("TEXT");
            entity.Property<int>("Version").HasColumnType("INTEGER");
            entity.Property<int>("VirtualKey").HasColumnType("INTEGER");
            entity.HasKey("Id");
            entity.HasIndex("DeviceId", "ScanCode", "IsExtended");
            entity.ToTable("Bindings");
        });
    }
}
