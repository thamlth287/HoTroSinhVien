using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HoTroSinhVien.Migrations
{
    /// <summary>
    /// Điền ngành / khóa / lớp hành chính cho sinh viên đã có, suy ra từ mã SV
    /// (CT080248 -> "Công nghệ thông tin", "CT8", "CT8B"). Không đổi cấu trúc bảng.
    /// </summary>
    public partial class BackfillStudentProfilesFromCode : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // 1. Sinh viên chưa có dòng student_profiles -> tạo dòng trống
            migrationBuilder.Sql("""
                INSERT INTO student_profiles (user_id)
                SELECT u.user_id
                FROM users u
                WHERE u.role = 'STUDENT'
                  AND NOT EXISTS (SELECT 1 FROM student_profiles p WHERE p.user_id = u.user_id);
                """);

            // 2. Điền ngành, khóa, lớp cho mọi mã SV đúng định dạng: AT|CT|DT + khóa 01-99 + lớp 01-26 + 2 số
            migrationBuilder.Sql("""
                UPDATE p
                SET major = CASE LEFT(u.user_id, 2)
                                WHEN 'AT' THEN N'An toàn thông tin'
                                WHEN 'CT' THEN N'Công nghệ thông tin'
                                WHEN 'DT' THEN N'Kỹ thuật điện tử viễn thông'
                            END,
                    cohort = LEFT(u.user_id, 2) + CAST(CAST(SUBSTRING(u.user_id, 3, 2) AS int) AS varchar(2)),
                    class_name = LEFT(u.user_id, 2) + CAST(CAST(SUBSTRING(u.user_id, 3, 2) AS int) AS varchar(2))
                                 + CHAR(64 + CAST(SUBSTRING(u.user_id, 5, 2) AS int))
                FROM student_profiles p
                JOIN users u ON u.user_id = p.user_id
                WHERE u.role = 'STUDENT'
                  AND LEN(u.user_id) = 8
                  AND u.user_id LIKE '[ACD]T[0-9][0-9][0-9][0-9][0-9][0-9]'
                  AND CAST(SUBSTRING(u.user_id, 3, 2) AS int) >= 1
                  AND CAST(SUBSTRING(u.user_id, 5, 2) AS int) BETWEEN 1 AND 26;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Chỉ là dữ liệu suy ra lại được từ mã SV -> lùi migration không cần xoá gì.
        }
    }
}