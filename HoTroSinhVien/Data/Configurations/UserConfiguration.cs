using HoTroSinhVien.Common;
using HoTroSinhVien.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HoTroSinhVien.Data.Configurations;

/// <summary>
/// Cấu hình bảng users bằng Fluent API: kiểu dữ liệu, độ dài, mặc định, UNIQUE, CHECK.
/// </summary>
public class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ToTable("users", table =>
        {
            table.HasCheckConstraint("chk_users_role",
                $"role IN ('{UserRoles.Student}','{UserRoles.Admin}')");
            table.HasCheckConstraint("chk_users_status",
                $"status IN ('{UserStatuses.Pending}','{UserStatuses.Active}','{UserStatuses.Locked}')");
            table.HasCheckConstraint("chk_users_gender",
                "gender IS NULL OR gender IN ('MALE','FEMALE','OTHER')");
            table.HasCheckConstraint("chk_users_email",
                "email LIKE '%_@_%._%' AND email NOT LIKE '% %'");
            // BR-07: 10 chữ số, bắt đầu bằng 0 (DTO đã kiểm tra; CSDL chặn thêm lần nữa)
            table.HasCheckConstraint("chk_users_phone",
                "phone IS NULL OR (LEN(phone) = 10 AND phone LIKE '0%' AND phone NOT LIKE '%[^0-9]%')");
            table.HasCheckConstraint("chk_users_failed",
                "failed_login_count <= 20");

            // BR-01: mã sinh viên lưu CHỮ IN HOA. Phải ép collation phân biệt hoa thường (BIN2),
            // vì collation của database là CI (không phân biệt) -> 'ct080101' = 'CT080101' sẽ luôn đúng.
            table.HasCheckConstraint("chk_users_student_id_upper",
                $"role <> '{UserRoles.Student}' OR user_id COLLATE Latin1_General_BIN2 = UPPER(user_id) COLLATE Latin1_General_BIN2");

            // BR-01: email của sinh viên phải ĐÚNG là <MÃ SV IN HOA>@actvn.edu.vn (so sánh phân biệt hoa thường - BIN2)
            table.HasCheckConstraint("chk_users_student_school_email",
                $"role <> '{UserRoles.Student}' OR email COLLATE Latin1_General_BIN2 = (user_id + '@{StudentAccountRules.SchoolEmailDomain}') COLLATE Latin1_General_BIN2");
        });

        // Khóa chính là mã SV / tên Admin (khóa tự nhiên) - hệ thống KHÔNG tự sinh
        builder.HasKey(u => u.UserId);
        builder.Property(u => u.UserId).HasMaxLength(50).IsUnicode(false).ValueGeneratedNever();
        builder.Property(u => u.Email).HasMaxLength(150).IsUnicode(false);
        builder.Property(u => u.PasswordHash).HasMaxLength(255).IsUnicode(false);
        builder.Property(u => u.MustChangePassword).HasDefaultValue(false);
        builder.Property(u => u.Role).HasMaxLength(10).IsUnicode(false).HasDefaultValue(UserRoles.Student);
        builder.Property(u => u.FullName).HasMaxLength(100);   // NVARCHAR vì có tiếng Việt
        builder.Property(u => u.Gender).HasMaxLength(6).IsUnicode(false);
        builder.Property(u => u.Phone).HasMaxLength(15).IsUnicode(false);
        builder.Property(u => u.AvatarUrl).HasMaxLength(500).IsUnicode(false);
        builder.Property(u => u.Status).HasMaxLength(10).IsUnicode(false).HasDefaultValue(UserStatuses.Active);
        builder.Property(u => u.FailedLoginCount).HasDefaultValue((byte)0);

        builder.Property(u => u.LockedUntil).HasColumnType("datetime2(0)");
        builder.Property(u => u.LastLoginAt).HasColumnType("datetime2(0)");
        builder.Property(u => u.PasswordChangedAt).HasColumnType("datetime2(0)");
        builder.Property(u => u.CreatedAt).HasColumnType("datetime2(0)").HasDefaultValueSql(SqlDefaults.VietnamNow);
        builder.Property(u => u.UpdatedAt).HasColumnType("datetime2(0)").HasDefaultValueSql(SqlDefaults.VietnamNow);

        // UNIQUE (BR-01; user_id đã duy nhất vì là khóa chính) và index phục vụ lọc danh sách tài khoản (H1)
        builder.HasIndex(u => u.Email).IsUnique();
        builder.HasIndex(u => new { u.Role, u.Status });
    }
}