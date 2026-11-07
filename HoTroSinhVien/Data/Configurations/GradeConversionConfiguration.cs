using HoTroSinhVien.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HoTroSinhVien.Data.Configurations;

/// <summary>Cấu hình bảng grade_conversions (Module E) - giữ nguyên thang điểm của bản GPA-Nhaphockma.</summary>
public class GradeConversionConfiguration : IEntityTypeConfiguration<GradeConversion>
{
    public void Configure(EntityTypeBuilder<GradeConversion> builder)
    {
        builder.ToTable("grade_conversions", table =>
        {
            table.HasCheckConstraint("chk_grade_conversion_range",
                "min_score >= 0 AND min_score <= max_score AND max_score <= 10");
            table.HasCheckConstraint("chk_grade_conversion_point", "grade_point BETWEEN 0 AND 4");
        });

        builder.HasKey(g => g.LetterGrade);
        builder.Property(g => g.LetterGrade).HasMaxLength(2).IsUnicode(false);
        builder.Property(g => g.MinScore).HasColumnType("decimal(3,1)");
        builder.Property(g => g.MaxScore).HasColumnType("decimal(3,1)");
        builder.Property(g => g.GradePoint).HasColumnType("decimal(2,1)");

        builder.HasIndex(g => g.MinScore).IsUnique();

        builder.HasData(
            new GradeConversion { LetterGrade = "A+", MinScore = 9.0m, MaxScore = 10.0m, GradePoint = 4.0m, IsPassed = true },
            new GradeConversion { LetterGrade = "A", MinScore = 8.5m, MaxScore = 8.9m, GradePoint = 3.8m, IsPassed = true },
            new GradeConversion { LetterGrade = "B+", MinScore = 7.8m, MaxScore = 8.4m, GradePoint = 3.5m, IsPassed = true },
            new GradeConversion { LetterGrade = "B", MinScore = 7.0m, MaxScore = 7.7m, GradePoint = 3.0m, IsPassed = true },
            new GradeConversion { LetterGrade = "C+", MinScore = 6.3m, MaxScore = 6.9m, GradePoint = 2.4m, IsPassed = true },
            new GradeConversion { LetterGrade = "C", MinScore = 5.5m, MaxScore = 6.2m, GradePoint = 2.0m, IsPassed = true },
            new GradeConversion { LetterGrade = "D+", MinScore = 4.8m, MaxScore = 5.4m, GradePoint = 1.5m, IsPassed = true },
            new GradeConversion { LetterGrade = "D", MinScore = 4.0m, MaxScore = 4.7m, GradePoint = 1.0m, IsPassed = true },
            new GradeConversion { LetterGrade = "F", MinScore = 0.0m, MaxScore = 3.9m, GradePoint = 0.0m, IsPassed = false });
    }
}
