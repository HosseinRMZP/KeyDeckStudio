using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KeyDeckStudio.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
[DbContext(typeof(KeyDeckDbContext))]
[Migration("202607230002_AddApprovedAutomationPlans")]
public sealed class AddApprovedAutomationPlans : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "AutomationPlans",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                SchemaVersion = table.Column<int>(type: "INTEGER", nullable: false),
                PayloadJson = table.Column<string>(type: "TEXT", maxLength: 32768, nullable: false),
                Revision = table.Column<int>(type: "INTEGER", nullable: false),
                LastOperationId = table.Column<Guid>(type: "TEXT", nullable: false),
                LastExpectedRevision = table.Column<int>(type: "INTEGER", nullable: false),
                UpdatedAtUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AutomationPlans", x => x.Id);
                table.CheckConstraint("CK_AutomationPlans_LastExpectedRevision", "LastExpectedRevision >= 0");
                table.CheckConstraint("CK_AutomationPlans_PayloadLength", "length(PayloadJson) BETWEEN 2 AND 32768");
                table.CheckConstraint("CK_AutomationPlans_Revision", "Revision > 0");
                table.CheckConstraint("CK_AutomationPlans_SchemaVersion", "SchemaVersion = 1");
            });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder) =>
        migrationBuilder.DropTable(name: "AutomationPlans");
}
