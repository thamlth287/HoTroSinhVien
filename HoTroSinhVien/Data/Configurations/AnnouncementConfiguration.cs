using HoTroSinhVien.Common;
using HoTroSinhVien.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HoTroSinhVien.Data.Configurations;

/// <summary>Cấu hình bảng announcements.</summary>
public class AnnouncementConfiguration : IEntityTypeConfiguration<Announcement>
{
    public void Configure(EntityTypeBuilder<Announcement> builder)
    {
        builder.ToTable("announcements", table =>
        {
            table.HasCheckConstraint("chk_announcements_audience", "audience IN ('ALL','MAJOR','COHORT')");
            // ALL không có giá trị lọc, MAJOR/COHORT bắt buộc có
            table.HasCheckConstraint("chk_announcements_target",
                "(audience = 'ALL' AND target_value IS NULL) OR (audience <> 'ALL' AND target_value IS NOT NULL)");
            table.HasCheckConstraint("chk_announcements_recipients", "recipient_count >= 0");
        });

        builder.HasKey(a => a.AnnouncementId);
        builder.Property(a => a.Title).HasMaxLength(AnnouncementRules.TitleMaxLength);
        builder.Property(a => a.Content).HasMaxLength(AnnouncementRules.ContentMaxLength);
        builder.Property(a => a.Audience).HasMaxLength(6).IsUnicode(false);
        builder.Property(a => a.TargetValue).HasMaxLength(10).IsUnicode(false);
        builder.Property(a => a.CreatedBy).HasMaxLength(50).IsUnicode(false);
        builder.Property(a => a.CreatedAt).HasColumnType("datetime2(0)").HasDefaultValueSql(SqlDefaults.VietnamNow);
        builder.Property(a => a.UpdatedAt).HasColumnType("datetime2(0)");

        // Không cascade từ users: tránh 2 đường xoá dây chuyền tới notifications (SQL Server không cho)
        builder.HasOne(a => a.Creator).WithMany()
            .HasForeignKey(a => a.CreatedBy)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(a => a.CreatedAt);
    }
}
