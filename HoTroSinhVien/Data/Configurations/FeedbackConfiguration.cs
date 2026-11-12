using HoTroSinhVien.Common;
using HoTroSinhVien.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HoTroSinhVien.Data.Configurations;

/// <summary>Cấu hình bảng feedbacks.</summary>
public class FeedbackConfiguration : IEntityTypeConfiguration<Feedback>
{
    public void Configure(EntityTypeBuilder<Feedback> builder)
    {
        builder.ToTable("feedbacks", table =>
        {
            table.HasCheckConstraint("chk_feedbacks_category", "category IN ('BUG','SUGGESTION','OTHER')");
            table.HasCheckConstraint("chk_feedbacks_status", "status IN ('NEW','IN_PROGRESS','RESOLVED','REJECTED')");
            // Đã xử lý / không xử lý thì phải có câu trả lời
            table.HasCheckConstraint("chk_feedbacks_reply",
                "status NOT IN ('RESOLVED','REJECTED') OR (admin_reply IS NOT NULL AND handled_by IS NOT NULL)");
        });

        builder.HasKey(f => f.FeedbackId);
        builder.Property(f => f.StudentId).HasMaxLength(50).IsUnicode(false);
        builder.Property(f => f.Category).HasMaxLength(10).IsUnicode(false);
        builder.Property(f => f.Title).HasMaxLength(FeedbackRules.TitleMaxLength);
        builder.Property(f => f.Content).HasMaxLength(FeedbackRules.ContentMaxLength);
        builder.Property(f => f.Status).HasMaxLength(11).IsUnicode(false);
        builder.Property(f => f.AdminReply).HasMaxLength(FeedbackRules.ReplyMaxLength);
        builder.Property(f => f.HandledBy).HasMaxLength(50).IsUnicode(false);
        builder.Property(f => f.HandledAt).HasColumnType("datetime2(0)");
        builder.Property(f => f.CreatedAt).HasColumnType("datetime2(0)").HasDefaultValueSql(SqlDefaults.VietnamNow);

        builder.HasOne(f => f.Student).WithMany()
            .HasForeignKey(f => f.StudentId)
            .OnDelete(DeleteBehavior.Cascade);
        // Hai khoá ngoại cùng tới users: chỉ một đường được cascade
        builder.HasOne(f => f.Handler).WithMany()
            .HasForeignKey(f => f.HandledBy)
            .OnDelete(DeleteBehavior.Restrict);

        // SV xem góp ý của mình, đếm số góp ý trong 24 giờ
        builder.HasIndex(f => new { f.StudentId, f.CreatedAt });
        // Admin lọc theo trạng thái
        builder.HasIndex(f => new { f.Status, f.CreatedAt });
    }
}
