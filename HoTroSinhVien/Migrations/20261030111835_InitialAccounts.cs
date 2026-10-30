using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HoTroSinhVien.Migrations
{
    /// <inheritdoc />
    public partial class InitialAccounts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "users",
                columns: table => new
                {
                    user_id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    username = table.Column<string>(type: "varchar(50)", unicode: false, maxLength: 50, nullable: false),
                    email = table.Column<string>(type: "varchar(150)", unicode: false, maxLength: 150, nullable: false),
                    password_hash = table.Column<string>(type: "varchar(255)", unicode: false, maxLength: 255, nullable: false),
                    must_change_password = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    role = table.Column<string>(type: "varchar(10)", unicode: false, maxLength: 10, nullable: false, defaultValue: "STUDENT"),
                    full_name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    gender = table.Column<string>(type: "varchar(6)", unicode: false, maxLength: 6, nullable: true),
                    date_of_birth = table.Column<DateOnly>(type: "date", nullable: true),
                    phone = table.Column<string>(type: "varchar(15)", unicode: false, maxLength: 15, nullable: true),
                    avatar_url = table.Column<string>(type: "varchar(500)", unicode: false, maxLength: 500, nullable: true),
                    status = table.Column<string>(type: "varchar(10)", unicode: false, maxLength: 10, nullable: false, defaultValue: "ACTIVE"),
                    failed_login_count = table.Column<byte>(type: "tinyint", nullable: false, defaultValue: (byte)0),
                    locked_until = table.Column<DateTime>(type: "datetime2(0)", nullable: true),
                    last_login_at = table.Column<DateTime>(type: "datetime2(0)", nullable: true),
                    password_changed_at = table.Column<DateTime>(type: "datetime2(0)", nullable: true),
                    created_at = table.Column<DateTime>(type: "datetime2(0)", nullable: false, defaultValueSql: "CONVERT(DATETIME2(0), SYSDATETIMEOFFSET() AT TIME ZONE 'SE Asia Standard Time')"),
                    updated_at = table.Column<DateTime>(type: "datetime2(0)", nullable: false, defaultValueSql: "CONVERT(DATETIME2(0), SYSDATETIMEOFFSET() AT TIME ZONE 'SE Asia Standard Time')")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_users", x => x.user_id);
                    table.CheckConstraint("chk_users_email", "email LIKE '%_@_%._%' AND email NOT LIKE '% %'");
                    table.CheckConstraint("chk_users_failed", "failed_login_count <= 20");
                    table.CheckConstraint("chk_users_gender", "gender IS NULL OR gender IN ('MALE','FEMALE','OTHER')");
                    table.CheckConstraint("chk_users_phone", "phone IS NULL OR (LEN(phone) >= 9 AND phone NOT LIKE '%[^0-9+]%')");
                    table.CheckConstraint("chk_users_role", "role IN ('STUDENT','ADMIN')");
                    table.CheckConstraint("chk_users_status", "status IN ('ACTIVE','LOCKED')");
                });

            migrationBuilder.CreateTable(
                name: "api_request_logs",
                columns: table => new
                {
                    api_request_log_id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    user_id = table.Column<long>(type: "bigint", nullable: true),
                    http_method = table.Column<string>(type: "varchar(10)", unicode: false, maxLength: 10, nullable: false),
                    route_template = table.Column<string>(type: "varchar(200)", unicode: false, maxLength: 200, nullable: false),
                    status_code = table.Column<short>(type: "smallint", nullable: false),
                    duration_ms = table.Column<int>(type: "int", nullable: false),
                    occurred_at = table.Column<DateTime>(type: "datetime2(0)", nullable: false, defaultValueSql: "CONVERT(DATETIME2(0), SYSDATETIMEOFFSET() AT TIME ZONE 'SE Asia Standard Time')")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_api_request_logs", x => x.api_request_log_id);
                    table.CheckConstraint("chk_api_request_logs_duration", "duration_ms >= 0");
                    table.CheckConstraint("chk_api_request_logs_status", "status_code BETWEEN 100 AND 599");
                    table.ForeignKey(
                        name: "fk_api_request_logs_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "user_id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "auth_sessions",
                columns: table => new
                {
                    auth_session_id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    user_id = table.Column<long>(type: "bigint", nullable: false),
                    refresh_token_hash = table.Column<string>(type: "char(64)", unicode: false, fixedLength: true, maxLength: 64, nullable: false),
                    user_agent = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: true),
                    ip_address = table.Column<string>(type: "varchar(45)", unicode: false, maxLength: 45, nullable: true),
                    created_at = table.Column<DateTime>(type: "datetime2(0)", nullable: false, defaultValueSql: "CONVERT(DATETIME2(0), SYSDATETIMEOFFSET() AT TIME ZONE 'SE Asia Standard Time')"),
                    expires_at = table.Column<DateTime>(type: "datetime2(0)", nullable: false),
                    revoked_at = table.Column<DateTime>(type: "datetime2(0)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_auth_sessions", x => x.auth_session_id);
                    table.CheckConstraint("chk_auth_sessions_expiry", "expires_at > created_at");
                    table.CheckConstraint("chk_auth_sessions_revoked", "revoked_at IS NULL OR revoked_at >= created_at");
                    table.ForeignKey(
                        name: "fk_auth_sessions_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "user_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "login_histories",
                columns: table => new
                {
                    login_history_id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    user_id = table.Column<long>(type: "bigint", nullable: true),
                    username_attempted = table.Column<string>(type: "varchar(150)", unicode: false, maxLength: 150, nullable: false),
                    is_success = table.Column<bool>(type: "bit", nullable: false),
                    failure_reason = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: true),
                    ip_address = table.Column<string>(type: "varchar(45)", unicode: false, maxLength: 45, nullable: true),
                    user_agent = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: true),
                    attempted_at = table.Column<DateTime>(type: "datetime2(0)", nullable: false, defaultValueSql: "CONVERT(DATETIME2(0), SYSDATETIMEOFFSET() AT TIME ZONE 'SE Asia Standard Time')")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_login_histories", x => x.login_history_id);
                    table.CheckConstraint("chk_login_histories_reason", "(is_success = 1 AND failure_reason IS NULL) OR (is_success = 0 AND failure_reason IS NOT NULL)");
                    table.ForeignKey(
                        name: "fk_login_histories_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "user_id",
                        onDelete: ReferentialAction.SetNull);
                });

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
                    used_at = table.Column<DateTime>(type: "datetime2(0)", nullable: true),
                    request_ip = table.Column<string>(type: "varchar(45)", unicode: false, maxLength: 45, nullable: true)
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

            migrationBuilder.CreateTable(
                name: "student_profiles",
                columns: table => new
                {
                    user_id = table.Column<long>(type: "bigint", nullable: false),
                    class_name = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    major = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    faculty = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    cohort = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    enrollment_year = table.Column<short>(type: "smallint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_student_profiles", x => x.user_id);
                    table.CheckConstraint("chk_student_profiles_year", "enrollment_year IS NULL OR enrollment_year BETWEEN 2000 AND 2100");
                    table.ForeignKey(
                        name: "fk_student_profiles_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "user_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "visitor_presences",
                columns: table => new
                {
                    visitor_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    user_id = table.Column<long>(type: "bigint", nullable: true),
                    user_agent = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: true),
                    first_seen_at = table.Column<DateTime>(type: "datetime2(0)", nullable: false, defaultValueSql: "CONVERT(DATETIME2(0), SYSDATETIMEOFFSET() AT TIME ZONE 'SE Asia Standard Time')"),
                    last_seen_at = table.Column<DateTime>(type: "datetime2(0)", nullable: false, defaultValueSql: "CONVERT(DATETIME2(0), SYSDATETIMEOFFSET() AT TIME ZONE 'SE Asia Standard Time')")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_visitor_presences", x => x.visitor_id);
                    table.CheckConstraint("chk_visitor_presences_seen", "last_seen_at >= first_seen_at");
                    table.ForeignKey(
                        name: "fk_visitor_presences_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "user_id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateIndex(
                name: "ix_api_request_logs_occurred_at",
                table: "api_request_logs",
                column: "occurred_at");

            migrationBuilder.CreateIndex(
                name: "ix_api_request_logs_route_template_occurred_at",
                table: "api_request_logs",
                columns: new[] { "route_template", "occurred_at" });

            migrationBuilder.CreateIndex(
                name: "ix_api_request_logs_user_id",
                table: "api_request_logs",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "ix_auth_sessions_user_id_revoked_at_expires_at",
                table: "auth_sessions",
                columns: new[] { "user_id", "revoked_at", "expires_at" });

            migrationBuilder.CreateIndex(
                name: "uq_auth_sessions_refresh_token_hash",
                table: "auth_sessions",
                column: "refresh_token_hash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_login_histories_attempted_at",
                table: "login_histories",
                column: "attempted_at");

            migrationBuilder.CreateIndex(
                name: "ix_login_histories_user_id_attempted_at",
                table: "login_histories",
                columns: new[] { "user_id", "attempted_at" });

            migrationBuilder.CreateIndex(
                name: "ix_password_reset_codes_user_id_created_at",
                table: "password_reset_codes",
                columns: new[] { "user_id", "created_at" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "ix_users_role_status",
                table: "users",
                columns: new[] { "role", "status" });

            migrationBuilder.CreateIndex(
                name: "uq_users_email",
                table: "users",
                column: "email",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "uq_users_username",
                table: "users",
                column: "username",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_visitor_presences_last_seen_at",
                table: "visitor_presences",
                column: "last_seen_at");

            migrationBuilder.CreateIndex(
                name: "ix_visitor_presences_user_id",
                table: "visitor_presences",
                column: "user_id");
            
            // ===== Trigger T1 (từ CSDL v3): hồ sơ sinh viên chỉ gắn với tài khoản role = STUDENT =====
            migrationBuilder.Sql(@"
CREATE OR ALTER TRIGGER dbo.trg_student_profiles_role
ON dbo.student_profiles AFTER INSERT, UPDATE
AS
BEGIN
    SET NOCOUNT ON;
    IF EXISTS (SELECT 1 FROM inserted i JOIN dbo.users u ON u.user_id = i.user_id WHERE u.role <> 'STUDENT')
        THROW 50001, N'student_profiles chỉ dành cho tài khoản có role = STUDENT.', 1;
END;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS dbo.trg_student_profiles_role;");
            
            migrationBuilder.DropTable(
                name: "api_request_logs");

            migrationBuilder.DropTable(
                name: "auth_sessions");

            migrationBuilder.DropTable(
                name: "login_histories");

            migrationBuilder.DropTable(
                name: "password_reset_codes");

            migrationBuilder.DropTable(
                name: "student_profiles");

            migrationBuilder.DropTable(
                name: "visitor_presences");

            migrationBuilder.DropTable(
                name: "users");
        }
    }
}
