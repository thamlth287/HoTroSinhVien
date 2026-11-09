using HoTroSinhVien.Common;
using HoTroSinhVien.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HoTroSinhVien.Data.Configurations;

/// <summary>Cấu hình bảng plan_custom_sessions (D4b) - cùng ràng buộc với section_sessions.</summary>
public class PlanCustomSessionConfiguration : IEntityTypeConfiguration<PlanCustomSession>
{
    public void Configure(EntityTypeBuilder<PlanCustomSession> builder)
    {
        builder.ToTable("plan_custom_sessions", table =>
        {
            table.HasCheckConstraint("chk_plan_custom_sessions_day",
                $"day_of_week BETWEEN {SectionRules.MinDay} AND {SectionRules.MaxDay}");
            table.HasCheckConstraint("chk_plan_custom_sessions_period", "end_period >= start_period");
            table.HasCheckConstraint("chk_plan_custom_sessions_week",
                $"start_week >= 1 AND end_week >= start_week AND end_week <= {SemesterRules.MaxWeeks}");
        });

        builder.HasKey(s => s.CustomSessionId);
        builder.Property(s => s.Room).HasMaxLength(SectionRules.RoomMaxLength);

        builder.HasOne(s => s.CustomCourse).WithMany(c => c.Sessions)
            .HasForeignKey(s => s.CustomCourseId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne<ClassPeriod>().WithMany().HasForeignKey(s => s.StartPeriod).OnDelete(DeleteBehavior.NoAction);
        builder.HasOne<ClassPeriod>().WithMany().HasForeignKey(s => s.EndPeriod).OnDelete(DeleteBehavior.NoAction);
    }
}
