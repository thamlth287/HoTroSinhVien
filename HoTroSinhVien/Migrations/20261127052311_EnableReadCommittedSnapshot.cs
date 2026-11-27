using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HoTroSinhVien.Migrations
{
    /// <inheritdoc />
    public partial class EnableReadCommittedSnapshot : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Câu đọc (danh sách, thống kê, trang SV...) đọc bản đã commit gần nhất thay vì CHỜ câu ghi đang giữ khoá
            // (VD ghi điểm hàng nghìn dòng). Code không đổi gì; tốn thêm một ít tempdb để giữ phiên bản dòng.
            // ALTER DATABASE không chạy được trong giao dịch -> suppressTransaction.
            // ROLLBACK IMMEDIATE: ngắt các phiên khác đang mở giao dịch -> nên tắt web trước khi chạy migration.
            migrationBuilder.Sql(
                "ALTER DATABASE CURRENT SET READ_COMMITTED_SNAPSHOT ON WITH ROLLBACK IMMEDIATE;",
                suppressTransaction: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                "ALTER DATABASE CURRENT SET READ_COMMITTED_SNAPSHOT OFF WITH ROLLBACK IMMEDIATE;",
                suppressTransaction: true);
        }
    }
}
