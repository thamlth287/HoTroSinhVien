using HoTroSinhVien.Common;
using HoTroSinhVien.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HoTroSinhVien.Data.Configurations;

/// <summary>Cấu hình bảng plan_custom_courses (D4b).</summary>
public class PlanCustomCourseConfiguration : IEntityTypeConfiguration<PlanCustomCourse>
{
    public void Configure(EntityTypeBuilder<PlanCustomCourse> builder)
    {
        builder.ToTable("plan_custom_courses");

        builder.HasKey(c => c.CustomCourseId);
        builder.Property(c => c.Name).HasMaxLength(PlanRules.CustomNameMaxLength);
        builder.Property(c => c.Note).HasMaxLength(PlanRules.NoteMaxLength);
        builder.Property(c => c.CreatedAt).HasColumnType("datetime2(0)").HasDefaultValueSql(SqlDefaults.VietnamNow);

        // Xoá phương án -> xoá môn cá nhân (một đường CASCADE: users -> schedule_plans -> plan_custom_courses)
        builder.HasOne(c => c.Plan).WithMany(p => p.CustomCourses)
            .HasForeignKey(c => c.PlanId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(c => c.PlanId);
    }
}
