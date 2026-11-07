using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HoTroSinhVien.Migrations
{
    /// <summary>
    /// Nạp sẵn các học kỳ KMA từ năm học 2023-2024 (khóa cũ nhất còn học: AT19 / CT7) đến 2026-2027.
    /// Ngày tính theo lịch trường: kỳ 1 từ thứ Hai đầu tiên của tháng 8 đến Chủ nhật đầu tiên từ 15/1;
    /// kỳ 2 nối tiếp đến Chủ nhật đầu tiên từ 1/7; kỳ 3 (hè) chỉ có ở 2025-2026, kéo đến trước kỳ 1 năm sau.
    /// Đây là ngày GẦN ĐÚNG - Admin sửa lại ở trang Học kỳ nếu trường công bố ngày khác.
    /// AN TOÀN khi CSDL đã có học kỳ: bỏ qua học kỳ trùng TÊN hoặc trùng KHOẢNG NGÀY với học kỳ đã có.
    /// </summary>
    public partial class SeedKmaSemesters : Migration
    {
        private static readonly (string Name, string Start, string End)[] Semesters =
        [
            ("2023_2024_1", "2023-08-07", "2024-01-21"),
            ("2023_2024_2", "2024-01-22", "2024-07-07"),
            ("2024_2025_1", "2024-08-05", "2025-01-19"),
            ("2024_2025_2", "2025-01-20", "2025-07-06"),
            ("2025_2026_1", "2025-08-04", "2026-01-18"),
            ("2025_2026_2", "2026-01-19", "2026-07-05"),
            ("2025_2026_3", "2026-07-06", "2026-08-02"),
            ("2026_2027_1", "2026-08-03", "2027-01-17"),
            ("2026_2027_2", "2027-01-18", "2027-07-04"),
        ];

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            foreach (var (name, start, end) in Semesters)
            {
                migrationBuilder.Sql($"""
                    INSERT INTO semesters (name, start_date, end_date)
                    SELECT N'{name}', '{start}', '{end}'
                    WHERE NOT EXISTS (SELECT 1 FROM semesters WHERE name = N'{name}')
                      AND NOT EXISTS (SELECT 1 FROM semesters WHERE start_date <= '{end}' AND end_date >= '{start}');
                    """);
            }
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Chỉ gỡ học kỳ do migration này thêm (đúng tên + đúng ngày) và chưa có điểm nào dùng tới
            foreach (var (name, start, end) in Semesters)
            {
                migrationBuilder.Sql($"""
                    DELETE FROM semesters
                    WHERE name = N'{name}' AND start_date = '{start}' AND end_date = '{end}'
                      AND NOT EXISTS (SELECT 1 FROM student_courses sc WHERE sc.semester_id = semesters.semester_id);
                    """);
            }
        }
    }
}