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
    public const string Active = "ACTIVE";
    public const string Locked = "LOCKED";
}