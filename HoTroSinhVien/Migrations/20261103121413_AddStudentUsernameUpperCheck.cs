using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HoTroSinhVien.Migrations
{
    /// <inheritdoc />
    public partial class AddStudentUsernameUpperCheck : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddCheckConstraint(
                name: "chk_users_student_username_upper",
                table: "users",
                sql: "role <> 'STUDENT' OR username COLLATE Latin1_General_BIN2 = UPPER(username) COLLATE Latin1_General_BIN2");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "chk_users_student_username_upper",
                table: "users");
        }
    }
}
