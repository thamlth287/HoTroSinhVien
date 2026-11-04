using HoTroSinhVien.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HoTroSinhVien.Data.Configurations;

/// <summary>
/// Cấu hình bảng login_histories (nhật ký đăng nhập - H4).
/// </summary>
public class LoginHistoryConfiguration : IEntityTypeConfiguration<LoginHistory>
{
    public void Configure(EntityTypeBuilder<LoginHistory> builder)
    {
        builder.ToTable("login_histories", table =>
        {
            // Thành công thì không có lý do; thất bại thì bắt buộc có lý do
            table.HasCheckConstraint("chk_login_histories_reason",
                "(is_success = 1 AND failure_reason IS NULL) OR (is_success = 0 AND failure_reason IS NOT NULL)");
        });

        builder.HasKey(h => h.LoginHistoryId);
        
        builder.Property(h => h.UserId).HasMaxLength(50).IsUnicode(false);

        builder.Property(h => h.UsernameAttempted).HasMaxLength(150).IsUnicode(false);
        builder.Property(h => h.FailureReason).HasMaxLength(30).IsUnicode(false);
        builder.Property(h => h.IpAddress).HasMaxLength(45).IsUnicode(false);
        builder.Property(h => h.UserAgent).HasMaxLength(255);
        builder.Property(h => h.AttemptedAt).HasColumnType("datetime2(0)").HasDefaultValueSql(SqlDefaults.VietnamNow);

        builder.HasIndex(h => h.AttemptedAt);                       // thống kê đăng nhập theo ngày
        builder.HasIndex(h => new { h.UserId, h.AttemptedAt });     // lịch sử của một tài khoản

        // Không có navigation từ User sang nhật ký (tránh vô tình tải hàng nghìn dòng)
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(h => h.UserId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}