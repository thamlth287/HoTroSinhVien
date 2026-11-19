using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HoTroSinhVien.Migrations
{
    /// <inheritdoc />
    public partial class AddGradeImportCorrection : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "chk_grade_import_rows_status",
                table: "grade_import_rows");

            migrationBuilder.DropCheckConstraint(
                name: "chk_grade_import_batches_type",
                table: "grade_import_batches");

            migrationBuilder.AddCheckConstraint(
                name: "chk_grade_import_rows_status",
                table: "grade_import_rows",
                sql: "status IN ('PENDING','VALID','INVALID','SKIPPED','IMPORTED','WAITING')");

            migrationBuilder.AddCheckConstraint(
                name: "chk_grade_import_batches_type",
                table: "grade_import_batches",
                sql: "import_type IN ('ORIGINAL','RETAKE','CORRECTION')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "chk_grade_import_rows_status",
                table: "grade_import_rows");

            migrationBuilder.DropCheckConstraint(
                name: "chk_grade_import_batches_type",
                table: "grade_import_batches");

            migrationBuilder.AddCheckConstraint(
                name: "chk_grade_import_rows_status",
                table: "grade_import_rows",
                sql: "status IN ('PENDING','VALID','INVALID','SKIPPED','IMPORTED')");

            migrationBuilder.AddCheckConstraint(
                name: "chk_grade_import_batches_type",
                table: "grade_import_batches",
                sql: "import_type IN ('ORIGINAL','RETAKE')");
        }
    }
}
