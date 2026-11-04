using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HoTroSinhVien.Migrations
{
    /// <inheritdoc />
    public partial class AddEmailVerification : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "password_reset_codes");

            migrationBuilder.DropCheckConstraint(
                name: "chk_users_status",
                table: "users");

            migrationBuilder.CreateTable(
                name: "verification_codes",
                columns: table => new
                {
                    verification_code_id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    user_id = table.Column<long>(type: "bigint", nullable: false),
                    purpose = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false),
                    code_hash = table.Column<string>(type: "char(64)", unicode: false, fixedLength: true, maxLength: 64, nullable: false),
                    created_at = table.Column<DateTime>(type: "datetime2(0)", nullable: false, defaultValueSql: "CONVERT(DATETIME2(0), SYSDATETIMEOFFSET() AT TIME ZONE 'SE Asia Standard Time')"),
                    expires_at = table.Column<DateTime>(type: "datetime2(0)", nullable: false),
                    failed_attempts = table.Column<byte>(type: "tinyint", nullable: false, defaultValue: (byte)0),
                    used_at = table.Column<DateTime>(type: "datetime2(0)", nullable: true),
                    request_ip = table.Column<string>(type: "varchar(45)", unicode: false, maxLength: 45, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_verification_codes", x => x.verification_code_id);
                    table.CheckConstraint("chk_verification_codes_attempts", "failed_attempts <= 5");
                    table.CheckConstraint("chk_verification_codes_expiry", "expires_at > created_at");
                    table.CheckConstraint("chk_verification_codes_purpose", "purpose IN ('EMAIL_VERIFY','PASSWORD_RESET')");
                    table.CheckConstraint("chk_verification_codes_used", "used_at IS NULL OR used_at >= created_at");
                    table.ForeignKey(
                        name: "fk_verification_codes_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "user_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.AddCheckConstraint(
                name: "chk_users_status",
                table: "users",
                sql: "status IN ('PENDING','ACTIVE','LOCKED')");

            migrationBuilder.CreateIndex(
                name: "ix_verification_codes_user_id_purpose_created_at",
                table: "verification_codes",
                columns: new[] { "user_id", "purpose", "created_at" },
                descending: new[] { false, false, true });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "verification_codes");

            migrationBuilder.DropCheckConstraint(
                name: "chk_users_status",
                table: "users");

            migrationBuilder.CreateTable(
                name: "password_reset_codes",
                columns: table => new
                {
                    password_reset_code_id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    user_id = table.Column<long>(type: "bigint", nullable: false),
                    code_hash = table.Column<string>(type: "char(64)", unicode: false, fixedLength: true, maxLength: 64, nullable: false),
                    created_at = table.Column<DateTime>(type: "datetime2(0)", nullable: false, defaultValueSql: "CONVERT(DATETIME2(0), SYSDATETIMEOFFSET() AT TIME ZONE 'SE Asia Standard Time')"),
                    expires_at = table.Column<DateTime>(type: "datetime2(0)", nullable: false),
                    failed_attempts = table.Column<byte>(type: "tinyint", nullable: false, defaultValue: (byte)0),
                    request_ip = table.Column<string>(type: "varchar(45)", unicode: false, maxLength: 45, nullable: true),
                    used_at = table.Column<DateTime>(type: "datetime2(0)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_password_reset_codes", x => x.password_reset_code_id);
                    table.CheckConstraint("chk_password_reset_codes_attempts", "failed_attempts <= 5");
                    table.CheckConstraint("chk_password_reset_codes_expiry", "expires_at > created_at");
                    table.CheckConstraint("chk_password_reset_codes_used", "used_at IS NULL OR used_at >= created_at");
                    table.ForeignKey(
                        name: "fk_password_reset_codes_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "user_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.AddCheckConstraint(
                name: "chk_users_status",
                table: "users",
                sql: "status IN ('ACTIVE','LOCKED')");

            migrationBuilder.CreateIndex(
                name: "ix_password_reset_codes_user_id_created_at",
                table: "password_reset_codes",
                columns: new[] { "user_id", "created_at" },
                descending: new[] { false, true });
        }
    }
}
