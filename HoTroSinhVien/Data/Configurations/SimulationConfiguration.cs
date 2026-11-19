using HoTroSinhVien.Common;
using HoTroSinhVien.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HoTroSinhVien.Data.Configurations;

/// <summary>Cấu hình bảng simulation_plans.</summary>
public class SimulationPlanConfiguration : IEntityTypeConfiguration<SimulationPlan>
{
    public void Configure(EntityTypeBuilder<SimulationPlan> builder)
    {
        builder.ToTable("simulation_plans", table =>
        {
            table.HasCheckConstraint("chk_simulation_plans_target",
                $"target_gpa BETWEEN {SimulationRules.MinTargetGpa} AND {SimulationRules.MaxTargetGpa}");
        });

        builder.HasKey(p => p.SimulationPlanId);
        builder.Property(p => p.StudentId).HasMaxLength(50).IsUnicode(false);
        builder.Property(p => p.TargetGpa).HasColumnType("decimal(3,2)");
        builder.Property(p => p.CreatedAt).HasColumnType("datetime2(0)").HasDefaultValueSql(SqlDefaults.VietnamNow);
        builder.Property(p => p.UpdatedAt).HasColumnType("datetime2(0)").HasDefaultValueSql(SqlDefaults.VietnamNow);
        builder.Property(p => p.RowVersion).IsRowVersion();

        // Mỗi SV một bảng giả lập
        builder.HasIndex(p => p.StudentId).IsUnique();
        builder.HasOne(p => p.Student).WithMany()
            .HasForeignKey(p => p.StudentId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

/// <summary>Cấu hình bảng simulation_courses.</summary>
public class SimulationCourseConfiguration : IEntityTypeConfiguration<SimulationCourse>
{
    public void Configure(EntityTypeBuilder<SimulationCourse> builder)
    {
        builder.ToTable("simulation_courses", table =>
        {
            table.HasCheckConstraint("chk_simulation_courses_credits",
                $"credits IS NULL OR credits BETWEEN {CourseRules.MinCredits} AND {CourseRules.MaxCredits}");
            table.HasCheckConstraint("chk_simulation_courses_scores",
                "(component_score_1 IS NULL OR component_score_1 BETWEEN 0 AND 10) " +
                "AND (component_score_2 IS NULL OR component_score_2 BETWEEN 0 AND 10) " +
                "AND (final_exam_score IS NULL OR final_exam_score BETWEEN 0 AND 10) " +
                "AND (course_score IS NULL OR course_score BETWEEN 0 AND 10)");
        });

        builder.HasKey(c => c.SimulationCourseId);
        builder.Property(c => c.CourseCode).HasMaxLength(CourseRules.CodeMaxLength);
        builder.Property(c => c.CourseName).HasMaxLength(CourseRules.NameMaxLength);
        builder.Property(c => c.ComponentScore1).HasColumnType("decimal(4,2)");
        builder.Property(c => c.ComponentScore2).HasColumnType("decimal(4,2)");
        builder.Property(c => c.FinalExamScore).HasColumnType("decimal(4,2)");
        builder.Property(c => c.CourseScore).HasColumnType("decimal(4,2)");
        builder.Property(c => c.LetterGrade).HasMaxLength(2).IsUnicode(false);
        builder.Property(c => c.ResultCode).HasMaxLength(20);
        builder.Property(c => c.CreatedAt).HasColumnType("datetime2(0)").HasDefaultValueSql(SqlDefaults.VietnamNow);
        builder.Property(c => c.UpdatedAt).HasColumnType("datetime2(0)").HasDefaultValueSql(SqlDefaults.VietnamNow);
        builder.Property(c => c.RowVersion).IsRowVersion();

        builder.HasOne(c => c.Plan).WithMany(p => p.Courses)
            .HasForeignKey(c => c.SimulationPlanId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(c => c.Semester).WithMany()
            .HasForeignKey(c => c.SemesterId)
            .OnDelete(DeleteBehavior.NoAction);
        // Đã có đường CASCADE users -> simulation_plans -> simulation_courses nên đường này không cascade được.
        // Xoá môn ở bảng điểm thật: service bỏ liên kết (source_student_course_id = NULL) trước.
        builder.HasOne(c => c.SourceStudentCourse).WithMany()
            .HasForeignKey(c => c.SourceStudentCourseId)
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasIndex(c => new { c.SimulationPlanId, c.SemesterId });
        builder.HasIndex(c => new { c.SimulationPlanId, c.SourceStudentCourseId }, "ux_simulation_courses_source")
            .IsUnique()
            .HasFilter("source_student_course_id IS NOT NULL");
        builder.HasIndex(c => c.SourceStudentCourseId);
        builder.HasIndex(c => c.SemesterId);
    }
}
