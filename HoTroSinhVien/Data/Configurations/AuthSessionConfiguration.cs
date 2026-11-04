using HoTroSinhVien.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HoTroSinhVien.Data.Configurations;

/// <summary>
/// Cấu hình bảng auth_sessions (thiết kế v3 + cột revoked_reason).
/// </summary>
public class AuthSessionConfiguration : IEntityTypeConfiguration<AuthSession>
{
    public void Configure(EntityTypeBuilder<AuthSession> builder)
    {
        builder.ToTable("auth_sessions", table =>
        {
            table.HasCheckConstraint("chk_auth_sessions_expiry", "expires_at > created_at");
            table.HasCheckConstraint("chk_auth_sessions_revoked", "revoked_at IS NULL OR revoked_at >= created_at");
            table.HasCheckConstraint("chk_auth_sessions_revoked_reason",
                "revoked_reason IS NULL OR revoked_reason IN ('ROTATED','LOGOUT','LOGOUT_ALL','PASSWORD_CHANGED','ACCOUNT_LOCKED','REUSE_DETECTED')");
        });

        builder.HasKey(s => s.AuthSessionId);
        builder.Property(s => s.UserId).HasMaxLength(50).IsUnicode(false);

        builder.Property(s => s.RefreshTokenHash).HasMaxLength(64).IsUnicode(false).IsFixedLength(); // CHAR(64)
        builder.Property(s => s.UserAgent).HasMaxLength(255);
        builder.Property(s => s.IpAddress).HasMaxLength(45).IsUnicode(false);  // đủ cho IPv6
        builder.Property(s => s.CreatedAt).HasColumnType("datetime2(0)").HasDefaultValueSql(SqlDefaults.VietnamNow);
        builder.Property(s => s.ExpiresAt).HasColumnType("datetime2(0)");
        builder.Property(s => s.RevokedAt).HasColumnType("datetime2(0)");
        builder.Property(s => s.RevokedReason).HasMaxLength(20).IsUnicode(false);

        builder.HasIndex(s => s.RefreshTokenHash).IsUnique();
        builder.HasIndex(s => new { s.UserId, s.RevokedAt, s.ExpiresAt });

        builder.HasOne(s => s.User)
            .WithMany(u => u.AuthSessions)
            .HasForeignKey(s => s.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}