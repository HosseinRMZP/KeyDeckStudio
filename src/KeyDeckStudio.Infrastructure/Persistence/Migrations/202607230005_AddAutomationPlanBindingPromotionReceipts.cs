using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KeyDeckStudio.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
[DbContext(typeof(KeyDeckDbContext))]
[Migration("202607230005_AddAutomationPlanBindingPromotionReceipts")]
public sealed class AddAutomationPlanBindingPromotionReceipts : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "AutomationPlanBindingPromotionReceipts",
            columns: table => new
            {
                OperationId = table.Column<Guid>(type: "TEXT", nullable: false),
                BindingId = table.Column<Guid>(type: "TEXT", nullable: false),
                BindingFingerprint = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                CompletedAtUtcTicks = table.Column<long>(type: "INTEGER", nullable: false),
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AutomationPlanBindingPromotionReceipts", x => x.OperationId);
                table.CheckConstraint(
                    "CK_AutomationPlanBindingPromotionReceipts_FingerprintLength",
                    "length(BindingFingerprint) = 64");
            });

        migrationBuilder.CreateIndex(
            name: "IX_AutomationPlanBindingPromotionReceipts_BindingId_CompletedAtUtcTicks",
            table: "AutomationPlanBindingPromotionReceipts",
            columns: ["BindingId", "CompletedAtUtcTicks"]);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder) =>
        migrationBuilder.DropTable(name: "AutomationPlanBindingPromotionReceipts");
}
