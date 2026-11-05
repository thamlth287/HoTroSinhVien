namespace HoTroSinhVien.Options;

/// <summary>
/// Tài khoản Admin đầu tiên, tạo tự động khi khởi động nếu chưa có (mục "AdminSeed").
/// Email và Password đặt trong user-secrets (Development) / biến môi trường (Production).
/// </summary>
public class AdminSeedOptions
{
    public const string SectionName = "AdminSeed";

    /// <summary>Tên đăng nhập của Admin, VD "admin".</summary>
    public string UserId { get; set; } = "admin";

    public string FullName { get; set; } = "Quản trị viên";

    public string? Email { get; set; }

    /// <summary>Mật khẩu ban đầu - BÍ MẬT, chỉ dùng một lần để tạo tài khoản rồi lưu bản băm.</summary>
    public string? Password { get; set; }
}