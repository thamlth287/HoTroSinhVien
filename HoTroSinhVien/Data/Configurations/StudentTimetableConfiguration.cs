using HoTroSinhVien.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HoTroSinhVien.Data.Configurations;

/// <summary>Cấu hình bảng student_timetables và student_timetable_sections (D5).</summary>
public class StudentTimetableConfiguration : IEntityTypeConfiguration<StudentTimetable>
{
    public void Configure(EntityTypeBuilder<StudentTimetable> builder)
    {
        builder.ToTable("student_timetables");

        builder.HasKey(t => t.TimetableId);
        builder.Property(t => t.StudentId).HasMaxLength(50).IsUnicode(false);
        builder.Property(t => t.SyncedAt).HasColumnType("datetime2(0)");
        builder.Property(t => t.CreatedAt).HasColumnType("datetime2(0)").HasDefaultValueSql(SqlDefaults.VietnamNow);

        // Xoá tài khoản -> xoá thời khoá biểu (một đường CASCADE từ users)
        builder.HasOne(t => t.Student).WithMany()
            .HasForeignKey(t => t.StudentId)
            .OnDelete(DeleteBehavior.Cascade);

        // Xoá học kỳ đang có thời khoá biểu sẽ bị chặn (547)
        builder.HasOne(t => t.Semester).WithMany()
            .HasForeignKey(t => t.SemesterId)
            .OnDelete(DeleteBehavior.NoAction);

        // Mỗi sinh viên một thời khoá biểu / học kỳ
        builder.HasIndex(t => new { t.StudentId, t.SemesterId }).IsUnique();
        builder.HasIndex(t => t.SemesterId);
    }
}

public class StudentTimetableSectionConfiguration : IEntityTypeConfiguration<StudentTimetableSection>
{
    public void Configure(EntityTypeBuilder<StudentTimetableSection> builder)
    {
        builder.ToTable("student_timetable_sections");

        builder.HasKey(x => new { x.TimetableId, x.SectionId });

        builder.HasOne(x => x.Timetable).WithMany(t => t.Sections)
            .HasForeignKey(x => x.TimetableId)
            .OnDelete(DeleteBehavior.Cascade);

        // Lớp học phần là danh mục: Admin xoá lớp đang có trong TKB của SV sẽ bị chặn (547 -> 409)
        builder.HasOne(x => x.Section).WithMany()
            .HasForeignKey(x => x.SectionId)
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasIndex(x => x.SectionId);
    }
}
