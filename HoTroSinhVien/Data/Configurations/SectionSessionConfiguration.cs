using HoTroSinhVien.Common;
using HoTroSinhVien.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HoTroSinhVien.Data.Configurations;

/// <summary>Cấu hình bảng section_sessions (D3).</summary>
public class SectionSessionConfiguration : IEntityTypeConfiguration<SectionSession>
{
    public void Configure(EntityTypeBuilder<SectionSession> builder)
    {
        builder.ToTable("section_sessions", table =>
        {
            table.HasCheckConstraint("chk_section_sessions_type", "session_type IN ('THEORY','PRACTICE')");
            table.HasCheckConstraint("chk_section_sessions_day",
                $"day_of_week BETWEEN {SectionRules.MinDay} AND {SectionRules.MaxDay}");
            table.HasCheckConstraint("chk_section_sessions_period", "end_period >= start_period");
            table.HasCheckConstraint("chk_section_sessions_week",
                $"start_week >= 1 AND end_week >= start_week AND end_week <= {SemesterRules.MaxWeeks}");
        });

        builder.HasKey(s => s.SessionId);
        builder.Property(s => s.SessionType).HasMaxLength(10).IsUnicode(false).HasDefaultValue(SectionRules.SessionTypes.Theory);
        builder.Property(s => s.Room).HasMaxLength(SectionRules.RoomMaxLength);

        // Xoá lớp -> xoá các buổi của lớp
        builder.HasOne(s => s.Section).WithMany(c => c.Sessions)
            .HasForeignKey(s => s.SectionId)
            .OnDelete(DeleteBehavior.Cascade);

        // Tiết phải có trong bảng khung giờ
        builder.HasOne<ClassPeriod>().WithMany().HasForeignKey(s => s.StartPeriod).OnDelete(DeleteBehavior.NoAction);
        builder.HasOne<ClassPeriod>().WithMany().HasForeignKey(s => s.EndPeriod).OnDelete(DeleteBehavior.NoAction);

        builder.HasIndex(s => new { s.DayOfWeek, s.StartPeriod, s.EndPeriod });   // tìm lớp trùng giờ khi lập lịch
    }
}
