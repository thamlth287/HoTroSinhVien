using HoTroSinhVien.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HoTroSinhVien.Data.Configurations;

/// <summary>Cấu hình bảng student_registration_courses (D4.3).</summary>
public class StudentRegistrationCourseConfiguration : IEntityTypeConfiguration<StudentRegistrationCourse>
{
    public void Configure(EntityTypeBuilder<StudentRegistrationCourse> builder)
    {
        builder.ToTable("student_registration_courses");

        builder.HasKey(r => r.RegistrationCourseId);
        builder.Property(r => r.StudentId).HasMaxLength(50).IsUnicode(false);
        builder.Property(r => r.CourseName).HasMaxLength(200);
        builder.Property(r => r.QldtValue).HasMaxLength(50).IsUnicode(false);
        builder.Property(r => r.RegisteredSectionCode).HasMaxLength(150);
        builder.Property(r => r.SyncedAt).HasColumnType("datetime2(0)");

        // Dữ liệu riêng của SV: xoá tài khoản -> xoá theo
        builder.HasOne(r => r.Student).WithMany()
            .HasForeignKey(r => r.StudentId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(r => r.Semester).WithMany()
            .HasForeignKey(r => r.SemesterId)
            .OnDelete(DeleteBehavior.NoAction);

        // Admin xoá môn khỏi danh mục -> chỉ bỏ liên kết, vẫn giữ tên môn QLĐT
        builder.HasOne(r => r.Course).WithMany()
            .HasForeignKey(r => r.CourseId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasIndex(r => new { r.StudentId, r.SemesterId, r.CourseName }).IsUnique();
    }
}
