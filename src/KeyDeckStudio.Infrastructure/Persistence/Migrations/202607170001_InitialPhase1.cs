using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Infrastructure;

#nullable disable

namespace KeyDeckStudio.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
[DbContext(typeof(KeyDeckDbContext))]
[Migration("202607170001_InitialPhase1")]
public partial class InitialPhase1 : Migration
{
    private static readonly string[] BindingIndexColumns = ["DeviceId", "ScanCode", "IsExtended"];

    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "AppSettings",
            columns: table => new
            {
                Key = table.Column<string>(type: "TEXT", maxLength: 120, nullable: false),
                Value = table.Column<string>(type: "TEXT", maxLength: 2048, nullable: false),
                UpdatedAtUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
            },
            constraints: table => table.PrimaryKey("PK_AppSettings", x => x.Key));

        migrationBuilder.CreateTable(
            name: "Bindings",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                Name = table.Column<string>(type: "TEXT", maxLength: 120, nullable: false),
                DeviceId = table.Column<string>(type: "TEXT", maxLength: 128, nullable: false),
                ScanCode = table.Column<int>(type: "INTEGER", nullable: false),
                VirtualKey = table.Column<int>(type: "INTEGER", nullable: false),
                IsExtended = table.Column<bool>(type: "INTEGER", nullable: false),
                Modifiers = table.Column<int>(type: "INTEGER", nullable: false),
                TriggerKind = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                ExecutablePath = table.Column<string>(type: "TEXT", maxLength: 1024, nullable: false),
                IsEnabled = table.Column<bool>(type: "INTEGER", nullable: false),
                AllowRepeat = table.Column<bool>(type: "INTEGER", nullable: false),
                Version = table.Column<int>(type: "INTEGER", nullable: false),
                CreatedAtUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                UpdatedAtUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
            },
            constraints: table => table.PrimaryKey("PK_Bindings", x => x.Id));

        migrationBuilder.CreateIndex(
            name: "IX_Bindings_DeviceId_ScanCode_IsExtended",
            table: "Bindings",
            columns: BindingIndexColumns);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "AppSettings");
        migrationBuilder.DropTable(name: "Bindings");
    }
}
