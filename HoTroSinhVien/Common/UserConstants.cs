namespace HoTroSinhVien.Common;

/// <summary>
/// Giá trị hợp lệ của cột users.role (khớp CHECK chk_users_role trong CSDL).
/// Dùng hằng số thay cho chuỗi gõ tay để tránh sai chính tả.
/// </summary>
public static class UserRoles
{
    public const string Student = "STUDENT";
    public const string Admin = "ADMIN";
}

/// <summary>
/// Giá trị hợp lệ của cột users.status (khớp CHECK chk_users_status).
/// </summary>
public static class UserStatuses
{
    /// <summary>Đã đăng ký nhưng CHƯA xác thực email trường - chưa được đăng nhập (BR-03).</summary>
    public const string Pending = "PENDING";

    public const string Active = "ACTIVE";

    /// <summary>Bị quản trị viên khoá (BR-05).</summary>
    public const string Locked = "LOCKED";
}