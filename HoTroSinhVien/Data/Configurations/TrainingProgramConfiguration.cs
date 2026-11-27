using HoTroSinhVien.Common;
using HoTroSinhVien.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HoTroSinhVien.Data.Configurations;

/// <summary>Cấu hình bảng training_programs.</summary>
public class TrainingProgramConfiguration : IEntityTypeConfiguration<TrainingProgram>
{
    public void Configure(EntityTypeBuilder<TrainingProgram> builder)
    {
        builder.ToTable("training_programs");
        builder.HasKey(p => p.ProgramId);
        builder.Property(p => p.Name).HasMaxLength(ProgramRules.NameMaxLength);
        builder.Property(p => p.Note).HasMaxLength(ProgramRules.NoteMaxLength);
        builder.Property(p => p.CreatedAt).HasColumnType("datetime2(0)").HasDefaultValueSql(SqlDefaults.VietnamNow);
        builder.Property(p => p.UpdatedAt).HasColumnType("datetime2(0)").HasDefaultValueSql(SqlDefaults.VietnamNow);
        builder.HasIndex(p => p.Name).IsUnique();
    }
}

/// <summary>Cấu hình bảng elective_groups.</summary>
public class ElectiveGroupConfiguration : IEntityTypeConfiguration<ElectiveGroup>
{
    public void Configure(EntityTypeBuilder<ElectiveGroup> builder)
    {
        builder.ToTable("elective_groups", table =>
        {
            table.HasCheckConstraint("chk_elective_groups_semester", $"semester_no BETWEEN 1 AND {ProgramRules.MaxSemesterNo}");
            table.HasCheckConstraint("chk_elective_groups_credits", $"credits_required BETWEEN 1 AND {ProgramRules.MaxGroupCredits}");
        });
        builder.HasKey(g => g.GroupId);
        builder.Property(g => g.Title).HasMaxLength(ProgramRules.GroupTitleMaxLength);
        builder.Property(g => g.GroupCode).HasMaxLength(CourseRules.CodeMaxLength);
        builder.Property(g => g.Note).HasMaxLength(ProgramRules.NoteMaxLength);

        // Xoá chương trình -> xoá nhóm (danh mục của chính chương trình)
        builder.HasOne(g => g.Program).WithMany(p => p.ElectiveGroups)
            .HasForeignKey(g => g.ProgramId).OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(g => new { g.ProgramId, g.SemesterNo });
    }
}

/// <summary>Cấu hình bảng program_courses.</summary>
public class ProgramCourseConfiguration : IEntityTypeConfiguration<ProgramCourse>
{
    public void Configure(EntityTypeBuilder<ProgramCourse> builder)
    {
        builder.ToTable("program_courses", table =>
        {
            table.HasCheckConstraint("chk_program_courses_semester", $"semester_no BETWEEN 1 AND {ProgramRules.MaxSemesterNo}");
            table.HasCheckConstraint("chk_program_courses_requirement", "requirement IN ('REQUIRED','ELECTIVE')");
            // Tự chọn phải thuộc một nhóm; bắt buộc thì không
            table.HasCheckConstraint("chk_program_courses_group",
                "(requirement = 'ELECTIVE' AND group_id IS NOT NULL) OR (requirement = 'REQUIRED' AND group_id IS NULL)");
            table.HasCheckConstraint("chk_program_courses_track", "track IS NULL OR track IN ('DO_AN','THI_TN')");
        });
        builder.HasKey(pc => pc.ProgramCourseId);
        builder.Property(pc => pc.Requirement).HasMaxLength(10).IsUnicode(false);
        builder.Property(pc => pc.Track).HasMaxLength(10).IsUnicode(false);

        builder.HasOne(pc => pc.Program).WithMany(p => p.Courses)
            .HasForeignKey(pc => pc.ProgramId).OnDelete(DeleteBehavior.Cascade);
        // Môn là danh mục dùng chung: môn đang thuộc chương trình thì không xoá được (547 -> 409)
        builder.HasOne(pc => pc.Course).WithMany()
            .HasForeignKey(pc => pc.CourseId).OnDelete(DeleteBehavior.NoAction);
        // NO ACTION: tránh 2 đường cascade từ training_programs; xoá nhóm do service xử lý
        builder.HasOne(pc => pc.Group).WithMany(g => g.Courses)
            .HasForeignKey(pc => pc.GroupId).OnDelete(DeleteBehavior.NoAction);

        // Một môn xuất hiện 1 lần trong chương trình cho mỗi hướng (Thực tập TN có ở cả DO_AN và THI_TN)
        builder.HasIndex(pc => new { pc.ProgramId, pc.CourseId, pc.Track }).IsUnique().HasFilter(null);
        builder.HasIndex(pc => new { pc.ProgramId, pc.SemesterNo });
        builder.HasIndex(pc => pc.GroupId);
        builder.HasIndex(pc => pc.CourseId);
    }
}
