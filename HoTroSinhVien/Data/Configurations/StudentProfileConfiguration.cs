using HoTroSinhVien.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HoTroSinhVien.Data.Configurations;

/// <summary>Cấu hình bảng student_profiles: quan hệ 1-1 với users, xóa theo tài khoản (CASCADE).</summary>
public class StudentProfileConfiguration : IEntityTypeConfiguration<StudentProfile>
{
    public void Configure(EntityTypeBuilder<StudentProfile> builder)
    {
        builder.ToTable("student_profiles", table =>
        {
            table.HasCheckConstraint("chk_student_profiles_year",
                "enrollment_year IS NULL OR enrollment_year BETWEEN 2000 AND 2100");

            // Trigger T1 (hồ sơ chỉ gắn với tài khoản STUDENT) - tạo bằng SQL trong migration.
            table.HasTrigger("trg_student_profiles_role");
        });

        builder.HasKey(p => p.UserId);
        builder.Property(p => p.UserId).HasMaxLength(50).IsUnicode(false).ValueGeneratedNever(); // = users.user_id

        builder.Property(p => p.ClassName).HasMaxLength(50);
        builder.Property(p => p.Major).HasMaxLength(100);
        builder.Property(p => p.Faculty).HasMaxLength(100);
        builder.Property(p => p.Cohort).HasMaxLength(20);

        builder.HasOne(p => p.User)
            .WithOne(u => u.StudentProfile)
            .HasForeignKey<StudentProfile>(p => p.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        // NO ACTION: đã có đường CASCADE users -> student_profiles; xoá chương trình thì service bỏ liên kết trước
        builder.HasOne(p => p.Program).WithMany()
            .HasForeignKey(p => p.ProgramId)
            .OnDelete(DeleteBehavior.NoAction);
        builder.HasIndex(p => p.ProgramId);
    }
}
