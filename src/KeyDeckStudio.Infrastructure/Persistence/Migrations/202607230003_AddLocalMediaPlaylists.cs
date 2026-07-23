using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KeyDeckStudio.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
[DbContext(typeof(KeyDeckDbContext))]
[Migration("202607230003_AddLocalMediaPlaylists")]
public sealed class AddLocalMediaPlaylists : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "LocalMediaPlaylists",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                SchemaVersion = table.Column<int>(type: "INTEGER", nullable: false),
                PayloadJson = table.Column<string>(type: "TEXT", maxLength: 65536, nullable: false),
                Revision = table.Column<long>(type: "INTEGER", nullable: false),
                UpdatedAtUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_LocalMediaPlaylists", x => x.Id);
                table.CheckConstraint(
                    "CK_LocalMediaPlaylists_PayloadLength",
                    "length(PayloadJson) BETWEEN 2 AND 65536");
                table.CheckConstraint("CK_LocalMediaPlaylists_Revision", "Revision > 0");
                table.CheckConstraint("CK_LocalMediaPlaylists_SchemaVersion", "SchemaVersion = 1");
            });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder) =>
        migrationBuilder.DropTable(name: "LocalMediaPlaylists");
}
