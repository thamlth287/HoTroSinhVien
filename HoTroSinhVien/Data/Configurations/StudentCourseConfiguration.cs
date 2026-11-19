using HoTroSinhVien.Common;
using HoTroSinhVien.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HoTroSinhVien.Data.Configurations;

/// <summary>Cấu hình bảng student_courses (Module E).</summary>
public class StudentCourseConfiguration : IEntityTypeConfiguration<StudentCourse>
{
    // Biểu thức điểm dùng chung cho 2 cột tính toán (giống bản GPA-Nhaphockma)
    private const string ComponentScoreSql =
        "CAST(ROUND(component_score_1 * 0.7 + component_score_2 * 0.3, 1) AS decimal(3,1))";

    public void Configure(EntityTypeBuilder<StudentCourse> builder)
    {
        builder.ToTable("student_courses", table =>
        {
            // Đúng MỘT trong hai dạng: môn danh mục (course_id) HOẶC môn cá nhân (custom_*)
            table.HasCheckConstraint("chk_sc_course_source",
                "(course_id IS NOT NULL AND custom_code IS NULL AND custom_name IS NULL " +
                "AND custom_credits IS NULL AND custom_counts_toward_gpa IS NULL) " +
                "OR (course_id IS NULL AND custom_name IS NOT NULL " +
                "AND custom_credits IS NOT NULL AND custom_counts_toward_gpa IS NOT NULL)");
            table.HasCheckConstraint("chk_sc_custom_credits",
                $"custom_credits IS NULL OR custom_credits BETWEEN {CourseRules.MinCredits} AND {CourseRules.MaxCredits}");
            table.HasCheckConstraint("chk_sc_custom_code_upper",
                "custom_code IS NULL OR custom_code COLLATE Latin1_General_BIN2 = UPPER(custom_code) COLLATE Latin1_General_BIN2");

            table.HasCheckConstraint("chk_sc_status", "study_status IN ('PLANNED','STUDYING','COMPLETED')");
            table.HasCheckConstraint("chk_sc_component1", "component_score_1 IS NULL OR component_score_1 BETWEEN 0 AND 10");
            table.HasCheckConstraint("chk_sc_component2", "component_score_2 IS NULL OR component_score_2 BETWEEN 0 AND 10");
            table.HasCheckConstraint("chk_sc_final", "final_exam_score IS NULL OR final_exam_score BETWEEN 0 AND 10");
            table.HasCheckConstraint("chk_sc_completed",
                "study_status <> 'COMPLETED' OR (component_score_1 IS NOT NULL AND component_score_2 IS NOT NULL " +
                "AND final_exam_score IS NOT NULL AND special_grade_code IS NULL)");
            table.HasCheckConstraint("chk_sc_official_score",
                "official_course_score IS NULL OR official_course_score BETWEEN 0 AND 10");
            table.HasCheckConstraint("chk_sc_special_code",
                "special_grade_code IS NULL OR (special_grade_code LIKE 'N[0-9]%' AND final_exam_score IS NULL)");
        });

        builder.HasKey(sc => sc.StudentCourseId);

        builder.Property(sc => sc.StudentId).HasMaxLength(50).IsUnicode(false);
        builder.Property(sc => sc.CustomCode).HasMaxLength(CourseRules.CodeMaxLength);
        builder.Property(sc => sc.CustomName).HasMaxLength(CourseRules.NameMaxLength);
        builder.Property(sc => sc.StudyStatus).HasMaxLength(10).IsUnicode(false).HasDefaultValue(StudyStatuses.Planned);
        builder.Property(sc => sc.ComponentScore1).HasColumnType("decimal(4,2)");
        builder.Property(sc => sc.ComponentScore2).HasColumnType("decimal(4,2)");
        builder.Property(sc => sc.FinalExamScore).HasColumnType("decimal(4,2)");
        builder.Property(sc => sc.SpecialGradeCode).HasMaxLength(20).IsUnicode(false);
        builder.Property(sc => sc.OfficialCourseScore).HasColumnType("decimal(4,2)");
        builder.Property(sc => sc.OfficialLetterGrade).HasMaxLength(2).IsUnicode(false);
        builder.Property(sc => sc.OfficialResultCode).HasMaxLength(20);

        // KHÔNG đặt HasDefaultValue cho cột bool: EF coi false là "chưa gán" và để SQL điền mặc định

        builder.Property(sc => sc.ComponentScore)
            .HasColumnType("decimal(3,1)")
            .HasComputedColumnSql(ComponentScoreSql, stored: true);
        builder.Property(sc => sc.CourseScore)
            .HasColumnType("decimal(3,1)")
            .HasComputedColumnSql(
                $"CAST(ROUND({ComponentScoreSql} * 0.3 + final_exam_score * 0.7, 1) AS decimal(3,1))", stored: true);

        builder.Property(sc => sc.CreatedAt).HasColumnType("datetime2(0)").HasDefaultValueSql(SqlDefaults.VietnamNow);
        builder.Property(sc => sc.UpdatedAt).HasColumnType("datetime2(0)").HasDefaultValueSql(SqlDefaults.VietnamNow);

        // Xoá tài khoản -> xoá bảng điểm (dữ liệu riêng của SV, một đường CASCADE từ users)
        builder.HasOne(sc => sc.Student).WithMany()
            .HasForeignKey(sc => sc.StudentId)
            .OnDelete(DeleteBehavior.Cascade);

        // Danh mục: KHÔNG xoá dây chuyền -> xoá học kỳ/môn đang có điểm sẽ bị chặn (lỗi 547 -> 409)
        builder.HasOne(sc => sc.Semester).WithMany()
            .HasForeignKey(sc => sc.SemesterId)
            .OnDelete(DeleteBehavior.NoAction);
        builder.HasOne(sc => sc.Course).WithMany()
            .HasForeignKey(sc => sc.CourseId)
            .OnDelete(DeleteBehavior.NoAction);

        // Đợt nhập PDF gần nhất; không xoá đợt nhập đã ghi điểm
        builder.HasOne(sc => sc.LastImportBatch).WithMany()
            .HasForeignKey(sc => sc.LastImportBatchId)
            .OnDelete(DeleteBehavior.NoAction);
        builder.HasIndex(sc => sc.LastImportBatchId);

        // Một môn chỉ xuất hiện 1 lần trong 1 học kỳ của 1 SV (học lại thì ở học kỳ khác)
        builder.HasIndex(sc => new { sc.StudentId, sc.SemesterId, sc.CourseId })
            .IsUnique()
            .HasFilter("course_id IS NOT NULL");
        builder.HasIndex(sc => new { sc.StudentId, sc.SemesterId, sc.CustomName })
            .IsUnique()
            .HasFilter("course_id IS NULL");

        builder.HasIndex(sc => sc.SemesterId);   // xoá/kiểm tra học kỳ nhanh
        builder.HasIndex(sc => sc.CourseId);     // xoá/kiểm tra môn nhanh
    }
}
