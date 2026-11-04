using HoTroSinhVien.Common;
using HoTroSinhVien.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HoTroSinhVien.Data.Configurations;

/// <summary>
/// Cấu hình bảng verification_codes (thay cho password_reset_codes, thêm cột purpose).
/// </summary>
public class VerificationCodeConfiguration : IEntityTypeConfiguration<VerificationCode>
{
    public void Configure(EntityTypeBuilder<VerificationCode> builder)
    {
        builder.ToTable("verification_codes", table =>
        {
            table.HasCheckConstraint("chk_verification_codes_purpose",
                $"purpose IN ('{VerificationPurposes.EmailVerification}','{VerificationPurposes.PasswordReset}')");
            table.HasCheckConstraint("chk_verification_codes_expiry", "expires_at > created_at");
            table.HasCheckConstraint("chk_verification_codes_attempts", "failed_attempts <= 5");
            table.HasCheckConstraint("chk_verification_codes_used", "used_at IS NULL OR used_at >= created_at");
        });

        builder.HasKey(c => c.VerificationCodeId);
        
        builder.Property(c => c.UserId).HasMaxLength(50).IsUnicode(false);

        builder.Property(c => c.Purpose).HasMaxLength(20).IsUnicode(false);
        builder.Property(c => c.CodeHash).HasMaxLength(64).IsUnicode(false).IsFixedLength(); // CHAR(64)
        builder.Property(c => c.FailedAttempts).HasDefaultValue((byte)0);
        builder.Property(c => c.RequestIp).HasMaxLength(45).IsUnicode(false);
        builder.Property(c => c.CreatedAt).HasColumnType("datetime2(0)").HasDefaultValueSql(SqlDefaults.VietnamNow);
        builder.Property(c => c.ExpiresAt).HasColumnType("datetime2(0)");
        builder.Property(c => c.UsedAt).HasColumnType("datetime2(0)");

        // Tra mã mới nhất theo mục đích; đếm số mã đã gửi trong 15 phút (BR-27)
        builder.HasIndex(c => new { c.UserId, c.Purpose, c.CreatedAt }).IsDescending(false, false, true);

        builder.HasOne(c => c.User)
            .WithMany(u => u.VerificationCodes)
            .HasForeignKey(c => c.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}