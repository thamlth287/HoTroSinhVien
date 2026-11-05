using HoTroSinhVien.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HoTroSinhVien.Data.Configurations;

/// <summary>Cấu hình bảng semesters (D1).</summary>
public class SemesterConfiguration : IEntityTypeConfiguration<Semester>
{
    public void Configure(EntityTypeBuilder<Semester> builder)
    {
        builder.ToTable("semesters", table =>
        {
            table.HasCheckConstraint("chk_semesters_dates", "end_date > start_date");

            // 01/01/1900 là thứ Hai -> số ngày tính từ mốc đó chia hết cho 7 nghĩa là thứ Hai.
            // Không dùng DATEPART(weekday) vì kết quả phụ thuộc cài đặt SET DATEFIRST của máy chủ.
            table.HasCheckConstraint("chk_semesters_start_monday",
                "DATEDIFF(day, '19000101', start_date) % 7 = 0");
            table.HasCheckConstraint("chk_semesters_end_sunday",
                "DATEDIFF(day, '19000101', end_date) % 7 = 6");
        });

        builder.HasKey(s => s.SemesterId);

        builder.Property(s => s.Name).HasMaxLength(50);
        builder.Property(s => s.CreatedAt).HasColumnType("datetime2(0)").HasDefaultValueSql(SqlDefaults.VietnamNow);
        builder.Property(s => s.UpdatedAt).HasColumnType("datetime2(0)").HasDefaultValueSql(SqlDefaults.VietnamNow);

        builder.HasIndex(s => s.Name).IsUnique();
        builder.HasIndex(s => new { s.StartDate, s.EndDate });   // tìm học kỳ chứa một ngày
    }
}