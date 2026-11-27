using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HoTroSinhVien.Migrations
{
    /// <inheritdoc />
    public partial class SpeedUpGradeImportRows : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_grade_import_rows_grade_import_batch_id_status",
                table: "grade_import_rows");

            migrationBuilder.CreateIndex(
                name: "ix_grade_import_rows_grade_import_batch_id_status",
                table: "grade_import_rows",
                columns: new[] { "grade_import_batch_id", "status" })
                .Annotation("SqlServer:Include", new[] { "matched_student_id" });

            // JSON gốc của mỗi dòng (1-2 KB) để ngoài trang dữ liệu chính: đọc / quét bảng không phải kéo theo JSON.
            // Chỉ áp cho dòng ghi mới; đợt cũ lớn nên xoá rồi tải lại.
            migrationBuilder.Sql("EXEC sp_tableoption N'grade_import_rows', 'large value types out of row', 1;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("EXEC sp_tableoption N'grade_import_rows', 'large value types out of row', 0;");

            migrationBuilder.DropIndex(
                name: "ix_grade_import_rows_grade_import_batch_id_status",
                table: "grade_import_rows");

            migrationBuilder.CreateIndex(
                name: "ix_grade_import_rows_grade_import_batch_id_status",
                table: "grade_import_rows",
                columns: new[] { "grade_import_batch_id", "status" });
        }
    }
}
