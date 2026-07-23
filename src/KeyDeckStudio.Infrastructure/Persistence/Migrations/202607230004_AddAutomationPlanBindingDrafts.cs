using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KeyDeckStudio.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
[DbContext(typeof(KeyDeckDbContext))]
[Migration("202607230004_AddAutomationPlanBindingDrafts")]
public sealed class AddAutomationPlanBindingDrafts : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "AutomationPlanBindingDrafts",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                SchemaVersion = table.Column<int>(type: "INTEGER", nullable: false),
                PlanId = table.Column<Guid>(type: "TEXT", nullable: false),
                PlanRevision = table.Column<int>(type: "INTEGER", nullable: false),
                DeviceId = table.Column<string>(type: "TEXT", maxLength: 128, nullable: false),
                ScanCode = table.Column<int>(type: "INTEGER", nullable: false),
                IsExtended = table.Column<bool>(type: "INTEGER", nullable: false),
                PayloadJson = table.Column<string>(type: "TEXT", maxLength: 65536, nullable: false),
                AssignmentRevision = table.Column<int>(type: "INTEGER", nullable: false),
                LastOperationId = table.Column<Guid>(type: "TEXT", nullable: false),
                LastExpectedAssignmentRevision = table.Column<int>(type: "INTEGER", nullable: false),
                UpdatedAtUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AutomationPlanBindingDrafts", x => x.Id);
                table.CheckConstraint("CK_AutomationPlanBindingDrafts_AssignmentRevision", "AssignmentRevision > 0");
                table.CheckConstraint("CK_AutomationPlanBindingDrafts_LastExpectedRevision", "LastExpectedAssignmentRevision >= 0");
                table.CheckConstraint("CK_AutomationPlanBindingDrafts_PayloadLength", "length(PayloadJson) BETWEEN 2 AND 65536");
                table.CheckConstraint("CK_AutomationPlanBindingDrafts_PlanRevision", "PlanRevision > 0");
                table.CheckConstraint("CK_AutomationPlanBindingDrafts_SchemaVersion", "SchemaVersion = 1");
            });

        migrationBuilder.CreateIndex(
            name: "IX_AutomationPlanBindingDrafts_DeviceId_ScanCode_IsExtended",
            table: "AutomationPlanBindingDrafts",
            columns: ["DeviceId", "ScanCode", "IsExtended"],
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder) =>
        migrationBuilder.DropTable(name: "AutomationPlanBindingDrafts");
}
