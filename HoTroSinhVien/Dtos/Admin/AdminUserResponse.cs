using HoTroSinhVien.Entities;

namespace HoTroSinhVien.Dtos.Admin;

/// <summary>Thông tin tài khoản Admin được xem. KHÔNG có mật khẩu băm.</summary>
public record AdminUserResponse(
    string UserId,
    string FullName,
    string Email,
    string Role,
    string Status,
    bool MustChangePassword,
    DateTime? LockedUntil,
    DateTime? LastLoginAt,
    DateTime CreatedAt)
{
    public static AdminUserResponse From(User user) => new(
        user.UserId,
        user.FullName,
        user.Email,
        user.Role,
        user.Status,
        user.MustChangePassword,
        user.LockedUntil,
        user.LastLoginAt,
        user.CreatedAt);
}