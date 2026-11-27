using HoTroSinhVien.Common;
using HoTroSinhVien.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HoTroSinhVien.Data.Configurations;

/// <summary>Cấu hình bảng courses.</summary>
public class CourseConfiguration : IEntityTypeConfiguration<Course>
{
    public void Configure(EntityTypeBuilder<Course> builder)
    {
        builder.ToTable("courses", table =>
        {
            // Mã lưu CHỮ IN HOA.
            table.HasCheckConstraint("chk_courses_code_upper",
                "code COLLATE Latin1_General_BIN2 = UPPER(code) COLLATE Latin1_General_BIN2");
            table.HasCheckConstraint("chk_courses_credits",
                $"credits IS NULL OR credits BETWEEN {CourseRules.MinCredits} AND {CourseRules.MaxCredits}");
        });

        builder.HasKey(c => c.CourseId);

        builder.Property(c => c.Code).HasMaxLength(CourseRules.CodeMaxLength);
        builder.Property(c => c.Name).HasMaxLength(CourseRules.NameMaxLength);
        builder.Property(c => c.CreatedAt).HasColumnType("datetime2(0)").HasDefaultValueSql(SqlDefaults.VietnamNow);
        builder.Property(c => c.UpdatedAt).HasColumnType("datetime2(0)").HasDefaultValueSql(SqlDefaults.VietnamNow);

        // Mã có thể NULL: unique chỉ xét môn đã có mã (filtered index)
        builder.HasIndex(c => c.Code).IsUnique().HasFilter("[code] IS NOT NULL");
        builder.HasIndex(c => c.Name);   // tìm theo tên
    }
}
