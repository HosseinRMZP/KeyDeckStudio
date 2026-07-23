using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KeyDeckStudio.Community.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialCommunityIdentity : Migration
    {
        private static readonly string[] ExternalIdentityKeyColumns = ["Issuer", "Subject"];
        private static readonly string[] RefreshTokenFamilyColumns = ["TokenFamilyId", "CreatedAt"];
        private static readonly string[] UserSessionAccountColumns = ["UserAccountId", "CreatedAt"];

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "IdentityUserAccounts",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SchemaVersion = table.Column<int>(type: "integer", nullable: false),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    SecurityVersion = table.Column<long>(type: "bigint", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Revision = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_IdentityUserAccounts", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "IdentityAuthorizationCodes",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SchemaVersion = table.Column<int>(type: "integer", nullable: false),
                    UserAccountId = table.Column<Guid>(type: "uuid", nullable: false),
                    CodeHash = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: false),
                    RedirectUri = table.Column<string>(type: "character varying(2048)", maxLength: 2048, nullable: false),
                    StateHash = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: false),
                    NonceHash = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: false),
                    PkceMethod = table.Column<int>(type: "integer", nullable: false),
                    PkceChallenge = table.Column<string>(type: "character varying(43)", maxLength: 43, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ExpiresAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ConsumedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    Revision = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_IdentityAuthorizationCodes", x => x.Id);
                    table.ForeignKey(
                        name: "FK_IdentityAuthorizationCodes_IdentityUserAccounts_UserAccount~",
                        column: x => x.UserAccountId,
                        principalTable: "IdentityUserAccounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "IdentityExternalIdentities",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SchemaVersion = table.Column<int>(type: "integer", nullable: false),
                    UserAccountId = table.Column<Guid>(type: "uuid", nullable: false),
                    Issuer = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: false),
                    Subject = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Revision = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_IdentityExternalIdentities", x => x.Id);
                    table.ForeignKey(
                        name: "FK_IdentityExternalIdentities_IdentityUserAccounts_UserAccount~",
                        column: x => x.UserAccountId,
                        principalTable: "IdentityUserAccounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "IdentityUserSessions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SchemaVersion = table.Column<int>(type: "integer", nullable: false),
                    UserAccountId = table.Column<Guid>(type: "uuid", nullable: false),
                    TokenFamilyId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ExpiresAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    RevokedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    Revision = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_IdentityUserSessions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_IdentityUserSessions_IdentityUserAccounts_UserAccountId",
                        column: x => x.UserAccountId,
                        principalTable: "IdentityUserAccounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "IdentityRefreshTokens",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SchemaVersion = table.Column<int>(type: "integer", nullable: false),
                    SessionId = table.Column<Guid>(type: "uuid", nullable: false),
                    TokenFamilyId = table.Column<Guid>(type: "uuid", nullable: false),
                    TokenHash = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ExpiresAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    RotatedToTokenId = table.Column<Guid>(type: "uuid", nullable: true),
                    RevokedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    ReuseDetectedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    Revision = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_IdentityRefreshTokens", x => x.Id);
                    table.ForeignKey(
                        name: "FK_IdentityRefreshTokens_IdentityRefreshTokens_RotatedToTokenId",
                        column: x => x.RotatedToTokenId,
                        principalTable: "IdentityRefreshTokens",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_IdentityRefreshTokens_IdentityUserSessions_SessionId",
                        column: x => x.SessionId,
                        principalTable: "IdentityUserSessions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_IdentityAuthorizationCodes_CodeHash",
                table: "IdentityAuthorizationCodes",
                column: "CodeHash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_IdentityAuthorizationCodes_ExpiresAt",
                table: "IdentityAuthorizationCodes",
                column: "ExpiresAt");

            migrationBuilder.CreateIndex(
                name: "IX_IdentityAuthorizationCodes_UserAccountId",
                table: "IdentityAuthorizationCodes",
                column: "UserAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_IdentityExternalIdentities_Issuer_Subject",
                table: "IdentityExternalIdentities",
                columns: ExternalIdentityKeyColumns,
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_IdentityExternalIdentities_UserAccountId",
                table: "IdentityExternalIdentities",
                column: "UserAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_IdentityRefreshTokens_RotatedToTokenId",
                table: "IdentityRefreshTokens",
                column: "RotatedToTokenId");

            migrationBuilder.CreateIndex(
                name: "IX_IdentityRefreshTokens_SessionId",
                table: "IdentityRefreshTokens",
                column: "SessionId");

            migrationBuilder.CreateIndex(
                name: "IX_IdentityRefreshTokens_TokenFamilyId_CreatedAt",
                table: "IdentityRefreshTokens",
                columns: RefreshTokenFamilyColumns);

            migrationBuilder.CreateIndex(
                name: "IX_IdentityRefreshTokens_TokenHash",
                table: "IdentityRefreshTokens",
                column: "TokenHash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_IdentityUserAccounts_Status",
                table: "IdentityUserAccounts",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_IdentityUserSessions_TokenFamilyId",
                table: "IdentityUserSessions",
                column: "TokenFamilyId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_IdentityUserSessions_UserAccountId_CreatedAt",
                table: "IdentityUserSessions",
                columns: UserSessionAccountColumns);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "IdentityAuthorizationCodes");

            migrationBuilder.DropTable(
                name: "IdentityExternalIdentities");

            migrationBuilder.DropTable(
                name: "IdentityRefreshTokens");

            migrationBuilder.DropTable(
                name: "IdentityUserSessions");

            migrationBuilder.DropTable(
                name: "IdentityUserAccounts");
        }
    }
}
