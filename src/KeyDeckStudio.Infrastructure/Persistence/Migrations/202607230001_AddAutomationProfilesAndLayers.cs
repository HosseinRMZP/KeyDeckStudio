using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KeyDeckStudio.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
[DbContext(typeof(KeyDeckDbContext))]
[Migration("202607230001_AddAutomationProfilesAndLayers")]
public sealed class AddAutomationProfilesAndLayers : Migration
{
    internal static readonly Guid DefaultProfileId = Guid.Parse("bdf52608-6ed7-4d88-a41a-30759830f09b");
    internal static readonly Guid DefaultLayerId = Guid.Parse("32bf4e40-5078-4de4-aa20-a95b2fcabb51");
    private static readonly string DefaultProfileValue = DefaultProfileId.ToString("D").ToUpperInvariant();
    private static readonly string DefaultLayerValue = DefaultLayerId.ToString("D").ToUpperInvariant();
    private static readonly DateTimeOffset MigrationTimestamp =
        new(2026, 7, 23, 0, 0, 0, TimeSpan.Zero);

    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "AutomationProfiles",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                Version = table.Column<int>(type: "INTEGER", nullable: false),
                Name = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                Revision = table.Column<long>(type: "INTEGER", nullable: false),
                DefaultLayerId = table.Column<Guid>(type: "TEXT", nullable: false),
                ActiveLayerId = table.Column<Guid>(type: "TEXT", nullable: false),
                CreatedAtUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                UpdatedAtUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
            },
            constraints: table => table.PrimaryKey("PK_AutomationProfiles", x => x.Id));

        migrationBuilder.CreateTable(
            name: "AutomationLayers",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                ProfileId = table.Column<Guid>(type: "TEXT", nullable: false),
                Name = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                IsEnabled = table.Column<bool>(type: "INTEGER", nullable: false),
                SortOrder = table.Column<int>(type: "INTEGER", nullable: false),
                CreatedAtUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                UpdatedAtUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AutomationLayers", x => x.Id);
                table.ForeignKey(
                    name: "FK_AutomationLayers_AutomationProfiles_ProfileId",
                    column: x => x.ProfileId,
                    principalTable: "AutomationProfiles",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.Sql($"""
            INSERT INTO AutomationProfiles
                (Id, Version, Name, Revision, DefaultLayerId, ActiveLayerId, CreatedAtUtc, UpdatedAtUtc)
            VALUES
                ('{DefaultProfileValue}', 1, 'Local profile', 1, '{DefaultLayerValue}', '{DefaultLayerValue}',
                 '{MigrationTimestamp:O}', '{MigrationTimestamp:O}');
            INSERT INTO AutomationLayers
                (Id, ProfileId, Name, IsEnabled, SortOrder, CreatedAtUtc, UpdatedAtUtc)
            VALUES
                ('{DefaultLayerValue}', '{DefaultProfileValue}', 'Default', 1, 0,
                 '{MigrationTimestamp:O}', '{MigrationTimestamp:O}');
            INSERT INTO AppSettings (Key, Value, UpdatedAtUtc)
            VALUES ('SelectedAutomationProfileId', '{DefaultProfileValue}', '{MigrationTimestamp:O}');
            """);

        migrationBuilder.AddColumn<Guid>(
            name: "LayerId",
            table: "Bindings",
            type: "TEXT",
            nullable: false,
            defaultValue: DefaultLayerId);

        migrationBuilder.DropIndex(
            name: "IX_Bindings_DeviceId_ScanCode_IsExtended",
            table: "Bindings");

        migrationBuilder.Sql(
            """
            DELETE FROM Bindings
            WHERE Id IN (
                SELECT Id FROM (
                    SELECT Id,
                           ROW_NUMBER() OVER (
                               PARTITION BY LayerId, DeviceId, ScanCode, IsExtended
                               ORDER BY UpdatedAtUtc DESC, Id DESC) AS DuplicateRank
                    FROM Bindings)
                WHERE DuplicateRank > 1);
            """);

        migrationBuilder.CreateIndex(
            name: "IX_AutomationProfiles_Name",
            table: "AutomationProfiles",
            column: "Name",
            unique: true);
        migrationBuilder.CreateIndex(
            name: "IX_AutomationLayers_ProfileId_Name",
            table: "AutomationLayers",
            columns: ["ProfileId", "Name"],
            unique: true);
        migrationBuilder.CreateIndex(
            name: "IX_AutomationLayers_ProfileId_SortOrder",
            table: "AutomationLayers",
            columns: ["ProfileId", "SortOrder"],
            unique: true);
        migrationBuilder.CreateIndex(
            name: "IX_Bindings_LayerId_DeviceId_ScanCode_IsExtended",
            table: "Bindings",
            columns: ["LayerId", "DeviceId", "ScanCode", "IsExtended"],
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(name: "IX_Bindings_LayerId_DeviceId_ScanCode_IsExtended", table: "Bindings");
        migrationBuilder.DropColumn(name: "LayerId", table: "Bindings");
        migrationBuilder.CreateIndex(
            name: "IX_Bindings_DeviceId_ScanCode_IsExtended",
            table: "Bindings",
            columns: ["DeviceId", "ScanCode", "IsExtended"]);
        migrationBuilder.Sql("DELETE FROM AppSettings WHERE Key = 'SelectedAutomationProfileId';");
        migrationBuilder.DropTable(name: "AutomationLayers");
        migrationBuilder.DropTable(name: "AutomationProfiles");
    }
}
