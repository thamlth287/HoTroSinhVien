using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HoTroSinhVien.Migrations
{
    /// <inheritdoc />
    public partial class AddSessionRevokedReason : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "revoked_reason",
                table: "auth_sessions",
                type: "varchar(20)",
                unicode: false,
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "chk_auth_sessions_revoked_reason",
                table: "auth_sessions",
                sql: "revoked_reason IS NULL OR revoked_reason IN ('ROTATED','LOGOUT','LOGOUT_ALL','PASSWORD_CHANGED','ACCOUNT_LOCKED','REUSE_DETECTED')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "chk_auth_sessions_revoked_reason",
                table: "auth_sessions");

            migrationBuilder.DropColumn(
                name: "revoked_reason",
                table: "auth_sessions");
        }
    }
}
