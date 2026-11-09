using HoTroSinhVien.Common;
using HoTroSinhVien.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HoTroSinhVien.Data.Configurations;

/// <summary>Cấu hình bảng course_sections (D3).</summary>
public class CourseSectionConfiguration : IEntityTypeConfiguration<CourseSection>
{
    public void Configure(EntityTypeBuilder<CourseSection> builder)
    {
        builder.ToTable("course_sections", table =>
        {
            table.HasCheckConstraint("chk_course_sections_status", "status IN ('PLANNED','CANCELLED')");
            table.HasCheckConstraint("chk_course_sections_capacity",
                $"capacity IS NULL OR capacity BETWEEN 1 AND {SectionRules.MaxCapacity}");
        });

        // Lớp đã có trước D4.4 đều do Admin nhập -> mặc định ADMIN
        builder.Property(s => s.Source).HasMaxLength(10).IsUnicode(false).HasDefaultValue(SectionRules.Sources.Admin);

        builder.HasKey(s => s.SectionId);
        builder.Property(s => s.SectionCode).HasMaxLength(SectionRules.CodeMaxLength);
        builder.Property(s => s.LecturerName).HasMaxLength(SectionRules.LecturerMaxLength);
        builder.Property(s => s.Status).HasMaxLength(10).IsUnicode(false).HasDefaultValue(SectionRules.Statuses.Planned);
        builder.Property(s => s.CohortGroup).HasMaxLength(SectionRules.CohortGroupMaxLength);
        builder.Property(s => s.Note).HasMaxLength(SectionRules.NoteMaxLength);
        builder.Property(s => s.CreatedAt).HasColumnType("datetime2(0)").HasDefaultValueSql(SqlDefaults.VietnamNow);
        builder.Property(s => s.UpdatedAt).HasColumnType("datetime2(0)").HasDefaultValueSql(SqlDefaults.VietnamNow);

        // Danh mục: NO ACTION -> xoá học kỳ/môn đang có lớp sẽ bị chặn (547 -> 409)
        builder.HasOne(s => s.Semester).WithMany().HasForeignKey(s => s.SemesterId).OnDelete(DeleteBehavior.NoAction);
        builder.HasOne(s => s.Course).WithMany().HasForeignKey(s => s.CourseId).OnDelete(DeleteBehavior.NoAction);

        builder.HasIndex(s => new { s.SemesterId, s.SectionCode }).IsUnique();
        builder.HasIndex(s => new { s.CourseId, s.SemesterId });
        builder.HasIndex(s => new { s.SemesterId, s.CohortGroup });   // lọc lớp theo khóa
        builder.HasIndex(s => s.LecturerName);
    }
}
