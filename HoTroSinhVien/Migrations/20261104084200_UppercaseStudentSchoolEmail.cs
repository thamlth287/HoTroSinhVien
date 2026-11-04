using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HoTroSinhVien.Migrations
{
    /// <inheritdoc />
    public partial class UppercaseStudentSchoolEmail : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "chk_users_student_school_email",
                table: "users");

            migrationBuilder.AddCheckConstraint(
                name: "chk_users_student_school_email",
                table: "users",
                sql: "role <> 'STUDENT' OR email COLLATE Latin1_General_BIN2 = (username + '@actvn.edu.vn') COLLATE Latin1_General_BIN2");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "chk_users_student_school_email",
                table: "users");

            migrationBuilder.AddCheckConstraint(
                name: "chk_users_student_school_email",
                table: "users",
                sql: "role <> 'STUDENT' OR email = LOWER(username) + '@actvn.edu.vn'");
        }
    }
}
