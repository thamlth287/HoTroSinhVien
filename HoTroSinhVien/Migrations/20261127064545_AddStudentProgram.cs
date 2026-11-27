using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HoTroSinhVien.Migrations
{
    /// <inheritdoc />
    public partial class AddStudentProgram : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "program_id",
                table: "student_profiles",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_student_profiles_program_id",
                table: "student_profiles",
                column: "program_id");

            migrationBuilder.AddForeignKey(
                name: "fk_student_profiles_program_id",
                table: "student_profiles",
                column: "program_id",
                principalTable: "training_programs",
                principalColumn: "program_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_student_profiles_program_id",
                table: "student_profiles");

            migrationBuilder.DropIndex(
                name: "ix_student_profiles_program_id",
                table: "student_profiles");

            migrationBuilder.DropColumn(
                name: "program_id",
                table: "student_profiles");
        }
    }
}
