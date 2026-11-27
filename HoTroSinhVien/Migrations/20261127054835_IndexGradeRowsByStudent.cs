using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HoTroSinhVien.Migrations
{
    /// <inheritdoc />
    public partial class IndexGradeRowsByStudent : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "ix_grade_import_rows_grade_import_batch_id_student_code",
                table: "grade_import_rows",
                columns: new[] { "grade_import_batch_id", "student_code" });

            migrationBuilder.CreateIndex(
                name: "ix_grade_import_rows_student_code_status",
                table: "grade_import_rows",
                columns: new[] { "student_code", "status" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_grade_import_rows_grade_import_batch_id_student_code",
                table: "grade_import_rows");

            migrationBuilder.DropIndex(
                name: "ix_grade_import_rows_student_code_status",
                table: "grade_import_rows");
        }
    }
}
