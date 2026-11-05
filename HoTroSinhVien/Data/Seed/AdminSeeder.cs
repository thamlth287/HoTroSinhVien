using System.Text.RegularExpressions;
using HoTroSinhVien.Common;
using HoTroSinhVien.Entities;
using HoTroSinhVien.Options;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace HoTroSinhVien.Data.Seed;

/// <summary>
/// Tạo tài khoản Admin đầu tiên (BR-03: Admin không tự đăng ký được).
/// Chạy MỖI lần khởi động nhưng chỉ tạo khi chưa có -> chạy lại nhiều lần không sao (idempotent).
/// KHÔNG bao giờ ghi đè mật khẩu của Admin đã tồn tại.
/// </summary>
public static class AdminSeeder
{
    /// <summary>Tên đăng nhập Admin: chữ thường, số, dấu chấm/gạch dưới; 3-50 ký tự; bắt đầu bằng chữ.</summary>
    private const string AdminIdPattern = @"^[a-z][a-z0-9._]{2,49}$";

    public static async Task SeedAsync(IServiceProvider services, CancellationToken cancellationToken = default)
    {
        // DbContext là Scoped -> phải tạo scope riêng khi dùng ngoài request
        await using var scope = services.CreateAsyncScope();
        var provider = scope.ServiceProvider;
        var logger = provider.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(AdminSeeder));
        var options = provider.GetRequiredService<IOptions<AdminSeedOptions>>().Value;

        try
        {
            var db = provider.GetRequiredService<AppDbContext>();
            var adminId = options.UserId.Trim().ToLowerInvariant();

            if (await db.Users.AnyAsync(u => u.UserId == adminId, cancellationToken))
            {
                logger.LogInformation("Tài khoản Admin {AdminId} đã tồn tại - bỏ qua seed", adminId);
                return;
            }

            if (string.IsNullOrWhiteSpace(options.Password) || string.IsNullOrWhiteSpace(options.Email))
            {
                logger.LogWarning(
                    "Chưa có Admin và chưa cấu hình AdminSeed:Email / AdminSeed:Password trong user-secrets - bỏ qua seed");
                return;
            }

            if (!Regex.IsMatch(adminId, AdminIdPattern))
            {
                logger.LogError("AdminSeed:UserId không hợp lệ (chữ thường, số, '.', '_', 3-50 ký tự) - bỏ qua seed");
                return;
            }

            if (options.Password.Length is < PasswordRules.MinLength or > PasswordRules.MaxLength
                || !Regex.IsMatch(options.Password, PasswordRules.Pattern))
            {
                // Không in mật khẩu ra log, chỉ báo là không đạt
                logger.LogError("AdminSeed:Password không đạt BR-02 (8-100 ký tự, có chữ và số) - bỏ qua seed");
                return;
            }

            var admin = new User
            {
                UserId = adminId,
                Email = options.Email.Trim(),
                FullName = options.FullName.Trim(),
                Role = UserRoles.Admin,
                Status = UserStatuses.Active,
                MustChangePassword = false
            };
            admin.PasswordHash = provider.GetRequiredService<IPasswordHasher<User>>()
                .HashPassword(admin, options.Password);

            db.Users.Add(admin);
            await db.SaveChangesAsync(cancellationToken);
            logger.LogInformation("Đã tạo tài khoản Admin {AdminId}", adminId);
        }
        catch (Exception ex)
        {
            // Lỗi seed (VD: CSDL chưa chạy) không làm sập app; xem log để sửa
            logger.LogError(ex, "Không tạo được tài khoản Admin");
        }
    }
}