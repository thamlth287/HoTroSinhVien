using HoTroSinhVien.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HoTroSinhVien.Data.Configurations;

/// <summary>Cấu hình bảng visitor_presences (người đang mở trang - H6).</summary>
public class VisitorPresenceConfiguration : IEntityTypeConfiguration<VisitorPresence>
{
    public void Configure(EntityTypeBuilder<VisitorPresence> builder)
    {
        builder.ToTable("visitor_presences", table =>
        {
            table.HasCheckConstraint("chk_visitor_presences_seen", "last_seen_at >= first_seen_at");
        });

        // Khóa chính do trình duyệt sinh (GUID), không phải cột tự tăng
        builder.HasKey(v => v.VisitorId);
        builder.Property(v => v.UserId).HasMaxLength(50).IsUnicode(false);
        builder.Property(v => v.VisitorId).ValueGeneratedNever();

        builder.Property(v => v.UserAgent).HasMaxLength(255);
        builder.Property(v => v.FirstSeenAt).HasColumnType("datetime2(0)").HasDefaultValueSql(SqlDefaults.VietnamNow);
        builder.Property(v => v.LastSeenAt).HasColumnType("datetime2(0)").HasDefaultValueSql(SqlDefaults.VietnamNow);

        builder.HasIndex(v => v.LastSeenAt);   // đếm người có heartbeat trong 60 giây (BR-24)

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(v => v.UserId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
