using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HoTroSinhVien.Migrations
{
    /// <inheritdoc />
    public partial class UseStudentCodeAsUserId : Migration
    {
                /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Đổi khóa chính users.user_id: BIGINT IDENTITY -> VARCHAR(50) = mã SV / tên Admin; bỏ cột username.
            // SQL Server không cho ALTER cột đang là IDENTITY / khóa chính / khóa ngoại, nên phải:
            // xoá dữ liệu thử -> gỡ trigger, khóa ngoại, index, CHECK, khóa chính -> xoá cột cũ -> tạo cột mới -> gắn lại.

            // 0. Xoá dữ liệu thử (các bảng con xoá theo users nhờ CASCADE) và nhật ký
            migrationBuilder.Sql("DELETE FROM login_histories; DELETE FROM api_request_logs; DELETE FROM visitor_presences; DELETE FROM users;");
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS dbo.trg_student_profiles_role;");

            // 1. Gỡ khóa ngoại trỏ tới users.user_id
            migrationBuilder.DropForeignKey(name: "fk_student_profiles_user_id", table: "student_profiles");
            migrationBuilder.DropForeignKey(name: "fk_auth_sessions_user_id", table: "auth_sessions");
            migrationBuilder.DropForeignKey(name: "fk_verification_codes_user_id", table: "verification_codes");
            migrationBuilder.DropForeignKey(name: "fk_login_histories_user_id", table: "login_histories");
            migrationBuilder.DropForeignKey(name: "fk_api_request_logs_user_id", table: "api_request_logs");
            migrationBuilder.DropForeignKey(name: "fk_visitor_presences_user_id", table: "visitor_presences");

            // 2. Gỡ index có cột user_id / username
            migrationBuilder.DropIndex(name: "ix_auth_sessions_user_id_revoked_at_expires_at", table: "auth_sessions");
            migrationBuilder.DropIndex(name: "ix_verification_codes_user_id_purpose_created_at", table: "verification_codes");
            migrationBuilder.DropIndex(name: "ix_login_histories_user_id_attempted_at", table: "login_histories");
            migrationBuilder.DropIndex(name: "ix_api_request_logs_user_id", table: "api_request_logs");
            migrationBuilder.DropIndex(name: "ix_visitor_presences_user_id", table: "visitor_presences");
            migrationBuilder.DropIndex(name: "uq_users_username", table: "users");

            // 3. Gỡ CHECK dùng cột username và khóa chính
            migrationBuilder.DropCheckConstraint(name: "chk_users_student_username_upper", table: "users");
            migrationBuilder.DropCheckConstraint(name: "chk_users_student_school_email", table: "users");
            migrationBuilder.DropPrimaryKey(name: "pk_student_profiles", table: "student_profiles");
            migrationBuilder.DropPrimaryKey(name: "pk_users", table: "users");

            // 4. Xoá cột cũ
            migrationBuilder.DropColumn(name: "username", table: "users");
            foreach (var table in new[] { "users", "student_profiles", "auth_sessions", "verification_codes",
                                          "login_histories", "api_request_logs", "visitor_presences" })
            {
                migrationBuilder.DropColumn(name: "user_id", table: table);
            }

            // 5. Tạo cột user_id mới kiểu VARCHAR(50) (bảng đã trống nên thêm cột NOT NULL được)
            foreach (var table in new[] { "users", "student_profiles", "auth_sessions", "verification_codes" })
            {
                migrationBuilder.AddColumn<string>(name: "user_id", table: table, type: "varchar(50)",
                    unicode: false, maxLength: 50, nullable: false);
            }
            foreach (var table in new[] { "login_histories", "api_request_logs", "visitor_presences" })
            {
                migrationBuilder.AddColumn<string>(name: "user_id", table: table, type: "varchar(50)",
                    unicode: false, maxLength: 50, nullable: true);
            }

            // 6. Gắn lại khóa chính, CHECK, index, khóa ngoại
            migrationBuilder.AddPrimaryKey(name: "pk_users", table: "users", column: "user_id");
            migrationBuilder.AddPrimaryKey(name: "pk_student_profiles", table: "student_profiles", column: "user_id");

            migrationBuilder.AddCheckConstraint(name: "chk_users_student_id_upper", table: "users",
                sql: "role <> 'STUDENT' OR user_id COLLATE Latin1_General_BIN2 = UPPER(user_id) COLLATE Latin1_General_BIN2");
            migrationBuilder.AddCheckConstraint(name: "chk_users_student_school_email", table: "users",
                sql: "role <> 'STUDENT' OR email COLLATE Latin1_General_BIN2 = (user_id + '@actvn.edu.vn') COLLATE Latin1_General_BIN2");

            migrationBuilder.CreateIndex(name: "ix_auth_sessions_user_id_revoked_at_expires_at", table: "auth_sessions",
                columns: new[] { "user_id", "revoked_at", "expires_at" });
            migrationBuilder.CreateIndex(name: "ix_verification_codes_user_id_purpose_created_at", table: "verification_codes",
                columns: new[] { "user_id", "purpose", "created_at" }, descending: new[] { false, false, true });
            migrationBuilder.CreateIndex(name: "ix_login_histories_user_id_attempted_at", table: "login_histories",
                columns: new[] { "user_id", "attempted_at" });
            migrationBuilder.CreateIndex(name: "ix_api_request_logs_user_id", table: "api_request_logs", column: "user_id");
            migrationBuilder.CreateIndex(name: "ix_visitor_presences_user_id", table: "visitor_presences", column: "user_id");

            migrationBuilder.AddForeignKey(name: "fk_student_profiles_user_id", table: "student_profiles", column: "user_id",
                principalTable: "users", principalColumn: "user_id", onDelete: ReferentialAction.Cascade);
            migrationBuilder.AddForeignKey(name: "fk_auth_sessions_user_id", table: "auth_sessions", column: "user_id",
                principalTable: "users", principalColumn: "user_id", onDelete: ReferentialAction.Cascade);
            migrationBuilder.AddForeignKey(name: "fk_verification_codes_user_id", table: "verification_codes", column: "user_id",
                principalTable: "users", principalColumn: "user_id", onDelete: ReferentialAction.Cascade);
            migrationBuilder.AddForeignKey(name: "fk_login_histories_user_id", table: "login_histories", column: "user_id",
                principalTable: "users", principalColumn: "user_id", onDelete: ReferentialAction.SetNull);
            migrationBuilder.AddForeignKey(name: "fk_api_request_logs_user_id", table: "api_request_logs", column: "user_id",
                principalTable: "users", principalColumn: "user_id", onDelete: ReferentialAction.SetNull);
            migrationBuilder.AddForeignKey(name: "fk_visitor_presences_user_id", table: "visitor_presences", column: "user_id",
                principalTable: "users", principalColumn: "user_id", onDelete: ReferentialAction.SetNull);

            // 7. Tạo lại trigger T1 (nội dung không đổi: vẫn so khớp theo cột user_id)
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
            // Hoàn tác: quay về user_id BIGINT IDENTITY + cột username. Dữ liệu thử bị xoá.
            migrationBuilder.Sql("DELETE FROM login_histories; DELETE FROM api_request_logs; DELETE FROM visitor_presences; DELETE FROM users;");
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS dbo.trg_student_profiles_role;");

            migrationBuilder.DropForeignKey(name: "fk_student_profiles_user_id", table: "student_profiles");
            migrationBuilder.DropForeignKey(name: "fk_auth_sessions_user_id", table: "auth_sessions");
            migrationBuilder.DropForeignKey(name: "fk_verification_codes_user_id", table: "verification_codes");
            migrationBuilder.DropForeignKey(name: "fk_login_histories_user_id", table: "login_histories");
            migrationBuilder.DropForeignKey(name: "fk_api_request_logs_user_id", table: "api_request_logs");
            migrationBuilder.DropForeignKey(name: "fk_visitor_presences_user_id", table: "visitor_presences");

            migrationBuilder.DropIndex(name: "ix_auth_sessions_user_id_revoked_at_expires_at", table: "auth_sessions");
            migrationBuilder.DropIndex(name: "ix_verification_codes_user_id_purpose_created_at", table: "verification_codes");
            migrationBuilder.DropIndex(name: "ix_login_histories_user_id_attempted_at", table: "login_histories");
            migrationBuilder.DropIndex(name: "ix_api_request_logs_user_id", table: "api_request_logs");
            migrationBuilder.DropIndex(name: "ix_visitor_presences_user_id", table: "visitor_presences");

            migrationBuilder.DropCheckConstraint(name: "chk_users_student_id_upper", table: "users");
            migrationBuilder.DropCheckConstraint(name: "chk_users_student_school_email", table: "users");
            migrationBuilder.DropPrimaryKey(name: "pk_student_profiles", table: "student_profiles");
            migrationBuilder.DropPrimaryKey(name: "pk_users", table: "users");

            foreach (var table in new[] { "users", "student_profiles", "auth_sessions", "verification_codes",
                                          "login_histories", "api_request_logs", "visitor_presences" })
            {
                migrationBuilder.DropColumn(name: "user_id", table: table);
            }

            migrationBuilder.AddColumn<long>(name: "user_id", table: "users", type: "bigint", nullable: false)
                .Annotation("SqlServer:Identity", "1, 1");
            migrationBuilder.AddColumn<string>(name: "username", table: "users", type: "varchar(50)",
                unicode: false, maxLength: 50, nullable: false);
            foreach (var table in new[] { "student_profiles", "auth_sessions", "verification_codes" })
            {
                migrationBuilder.AddColumn<long>(name: "user_id", table: table, type: "bigint", nullable: false);
            }
            foreach (var table in new[] { "login_histories", "api_request_logs", "visitor_presences" })
            {
                migrationBuilder.AddColumn<long>(name: "user_id", table: table, type: "bigint", nullable: true);
            }

            migrationBuilder.AddPrimaryKey(name: "pk_users", table: "users", column: "user_id");
            migrationBuilder.AddPrimaryKey(name: "pk_student_profiles", table: "student_profiles", column: "user_id");
            migrationBuilder.CreateIndex(name: "uq_users_username", table: "users", column: "username", unique: true);

            migrationBuilder.AddCheckConstraint(name: "chk_users_student_username_upper", table: "users",
                sql: "role <> 'STUDENT' OR username COLLATE Latin1_General_BIN2 = UPPER(username) COLLATE Latin1_General_BIN2");
            migrationBuilder.AddCheckConstraint(name: "chk_users_student_school_email", table: "users",
                sql: "role <> 'STUDENT' OR email COLLATE Latin1_General_BIN2 = (username + '@actvn.edu.vn') COLLATE Latin1_General_BIN2");

            migrationBuilder.CreateIndex(name: "ix_auth_sessions_user_id_revoked_at_expires_at", table: "auth_sessions",
                columns: new[] { "user_id", "revoked_at", "expires_at" });
            migrationBuilder.CreateIndex(name: "ix_verification_codes_user_id_purpose_created_at", table: "verification_codes",
                columns: new[] { "user_id", "purpose", "created_at" }, descending: new[] { false, false, true });
            migrationBuilder.CreateIndex(name: "ix_login_histories_user_id_attempted_at", table: "login_histories",
                columns: new[] { "user_id", "attempted_at" });
            migrationBuilder.CreateIndex(name: "ix_api_request_logs_user_id", table: "api_request_logs", column: "user_id");
            migrationBuilder.CreateIndex(name: "ix_visitor_presences_user_id", table: "visitor_presences", column: "user_id");

            migrationBuilder.AddForeignKey(name: "fk_student_profiles_user_id", table: "student_profiles", column: "user_id",
                principalTable: "users", principalColumn: "user_id", onDelete: ReferentialAction.Cascade);
            migrationBuilder.AddForeignKey(name: "fk_auth_sessions_user_id", table: "auth_sessions", column: "user_id",
                principalTable: "users", principalColumn: "user_id", onDelete: ReferentialAction.Cascade);
            migrationBuilder.AddForeignKey(name: "fk_verification_codes_user_id", table: "verification_codes", column: "user_id",
                principalTable: "users", principalColumn: "user_id", onDelete: ReferentialAction.Cascade);
            migrationBuilder.AddForeignKey(name: "fk_login_histories_user_id", table: "login_histories", column: "user_id",
                principalTable: "users", principalColumn: "user_id", onDelete: ReferentialAction.SetNull);
            migrationBuilder.AddForeignKey(name: "fk_api_request_logs_user_id", table: "api_request_logs", column: "user_id",
                principalTable: "users", principalColumn: "user_id", onDelete: ReferentialAction.SetNull);
            migrationBuilder.AddForeignKey(name: "fk_visitor_presences_user_id", table: "visitor_presences", column: "user_id",
                principalTable: "users", principalColumn: "user_id", onDelete: ReferentialAction.SetNull);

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
    }
}
