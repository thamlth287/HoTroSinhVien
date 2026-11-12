using HoTroSinhVien.Common;
using HoTroSinhVien.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HoTroSinhVien.Data.Configurations;

/// <summary>Cấu hình bảng reminder_settings.</summary>
public class ReminderSettingConfiguration : IEntityTypeConfiguration<ReminderSetting>
{
    public void Configure(EntityTypeBuilder<ReminderSetting> builder)
    {
        builder.ToTable("reminder_settings", table =>
        {
            table.HasCheckConstraint("chk_reminder_minutes",
                $"minutes_before BETWEEN {ReminderRules.MinMinutesBefore} AND {ReminderRules.MaxMinutesBefore}");
            table.HasCheckConstraint("chk_reminder_channel", "channel IN ('WEB','EMAIL','BOTH')");
        });

        builder.HasKey(r => r.StudentId);
        builder.Property(r => r.StudentId).HasMaxLength(50).IsUnicode(false);
        // KHÔNG HasDefaultValue cho is_enabled (bool) - service luôn gán giá trị
        builder.Property(r => r.Channel).HasMaxLength(5).IsUnicode(false);
        builder.Property(r => r.UpdatedAt).HasColumnType("datetime2(0)").HasDefaultValueSql(SqlDefaults.VietnamNow);

        builder.HasOne(r => r.Student).WithOne()
            .HasForeignKey<ReminderSetting>(r => r.StudentId)
            .OnDelete(DeleteBehavior.Cascade);

        // Dịch vụ nền chỉ quét SV đang bật nhắc
        builder.HasIndex(r => r.IsEnabled);
    }
}

/// <summary>Cấu hình bảng notifications.</summary>
public class NotificationConfiguration : IEntityTypeConfiguration<Notification>
{
    public void Configure(EntityTypeBuilder<Notification> builder)
    {
        builder.ToTable("notifications", table =>
        {
            table.HasCheckConstraint("chk_notifications_type", "notification_type IN ('SCHEDULE_REMINDER','SYSTEM','ANNOUNCEMENT','FEEDBACK')");
            table.HasCheckConstraint("chk_notifications_channel", "channel IN ('WEB','EMAIL','BOTH')");
            table.HasCheckConstraint("chk_notifications_delivery", "delivery_status IN ('NOT_REQUIRED','PENDING','SENT','FAILED')");
            table.HasCheckConstraint("chk_notifications_retry", $"retry_count <= {ReminderRules.MaxRetries}");
            // Chỉ hiện trên web thì không cần gửi
            table.HasCheckConstraint("chk_notifications_web_only", "channel <> 'WEB' OR delivery_status = 'NOT_REQUIRED'");
            table.HasCheckConstraint("chk_notifications_sent", "delivery_status <> 'SENT' OR sent_at IS NOT NULL");
            table.HasCheckConstraint("chk_notifications_read", "is_read = 0 OR read_at IS NOT NULL");
            table.HasCheckConstraint("chk_notifications_reminder",
                "(notification_type = 'SCHEDULE_REMINDER' AND item_kind IN ('SECTION','PERSONAL') AND item_id IS NOT NULL AND starts_at IS NOT NULL)"
                + " OR (notification_type <> 'SCHEDULE_REMINDER' AND item_kind IS NULL AND item_id IS NULL)");
            // Thông báo chung luôn trỏ về announcements, loại khác thì không
            table.HasCheckConstraint("chk_notifications_announcement",
                "(notification_type = 'ANNOUNCEMENT' AND announcement_id IS NOT NULL)"
                + " OR (notification_type <> 'ANNOUNCEMENT' AND announcement_id IS NULL)");
        });

        builder.HasKey(n => n.NotificationId);
        builder.Property(n => n.UserId).HasMaxLength(50).IsUnicode(false);
        builder.Property(n => n.NotificationType).HasMaxLength(20).IsUnicode(false);
        builder.Property(n => n.Title).HasMaxLength(ReminderRules.TitleMaxLength);
        builder.Property(n => n.Content).HasMaxLength(ReminderRules.ContentMaxLength);
        builder.Property(n => n.ItemKind).HasMaxLength(10).IsUnicode(false);
        builder.Property(n => n.StartsAt).HasColumnType("datetime2(0)");
        builder.Property(n => n.Channel).HasMaxLength(5).IsUnicode(false);
        builder.Property(n => n.DeliveryStatus).HasMaxLength(12).IsUnicode(false);
        builder.Property(n => n.ErrorMessage).HasMaxLength(ReminderRules.ErrorMaxLength);
        builder.Property(n => n.ScheduledAt).HasColumnType("datetime2(0)");
        builder.Property(n => n.SentAt).HasColumnType("datetime2(0)");
        builder.Property(n => n.ReadAt).HasColumnType("datetime2(0)");
        builder.Property(n => n.CreatedAt).HasColumnType("datetime2(0)").HasDefaultValueSql(SqlDefaults.VietnamNow);

        builder.HasOne(n => n.User).WithMany()
            .HasForeignKey(n => n.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        // Xoá thông báo chung thì xoá luôn khỏi hộp thông báo của sinh viên
        builder.HasOne(n => n.Announcement).WithMany(a => a.Notifications)
            .HasForeignKey(n => n.AnnouncementId)
            .OnDelete(DeleteBehavior.Cascade);

        // Mỗi sinh viên nhận một thông báo chung đúng một lần
        builder.HasIndex(n => new { n.AnnouncementId, n.UserId }, "ux_notifications_announcement_user")
            .IsUnique()
            .HasFilter("announcement_id IS NOT NULL");

        // Chống nhắc trùng: mỗi SV - mỗi mục - mỗi giờ bắt đầu chỉ một thông báo
        builder.HasIndex(n => new { n.UserId, n.ItemKind, n.ItemId, n.StartsAt }, "ux_notifications_reminder_once")
            .IsUnique()
            .HasFilter("item_id IS NOT NULL");
        // Hộp thông báo: mới nhất trước, đếm chưa đọc
        builder.HasIndex(n => new { n.UserId, n.IsRead, n.CreatedAt }, "ix_notifications_inbox");
        // Dịch vụ nền tìm thư cần gửi
        builder.HasIndex(n => new { n.DeliveryStatus, n.ScheduledAt }, "ix_notifications_dispatch")
            .HasFilter("delivery_status IN ('PENDING','FAILED')");
    }
}
