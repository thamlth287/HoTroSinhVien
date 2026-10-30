using HoTroSinhVien.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HoTroSinhVien.Data.Configurations;

/// <summary>
/// Cấu hình bảng password_reset_codes (bảng mới cho chức năng quên mật khẩu).
/// </summary>
public class PasswordResetCodeConfiguration : IEntityTypeConfiguration<PasswordResetCode>
{
    public void Configure(EntityTypeBuilder<PasswordResetCode> builder)
    {
        builder.ToTable("password_reset_codes", table =>
        {
            table.HasCheckConstraint("chk_password_reset_codes_expiry", "expires_at > created_at");
            table.HasCheckConstraint("chk_password_reset_codes_attempts", "failed_attempts <= 5");
            table.HasCheckConstraint("chk_password_reset_codes_used", "used_at IS NULL OR used_at >= created_at");
        });

        builder.HasKey(c => c.PasswordResetCodeId);

        builder.Property(c => c.CodeHash).HasMaxLength(64).IsUnicode(false).IsFixedLength(); // CHAR(64)
        builder.Property(c => c.FailedAttempts).HasDefaultValue((byte)0);
        builder.Property(c => c.RequestIp).HasMaxLength(45).IsUnicode(false);
        builder.Property(c => c.CreatedAt).HasColumnType("datetime2(0)").HasDefaultValueSql(SqlDefaults.VietnamNow);
        builder.Property(c => c.ExpiresAt).HasColumnType("datetime2(0)");
        builder.Property(c => c.UsedAt).HasColumnType("datetime2(0)");

        // Tra mã mới nhất của một tài khoản; đếm số mã trong 15 phút (BR-27)
        builder.HasIndex(c => new { c.UserId, c.CreatedAt }).IsDescending(false, true);

        builder.HasOne(c => c.User)
            .WithMany(u => u.PasswordResetCodes)
            .HasForeignKey(c => c.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}