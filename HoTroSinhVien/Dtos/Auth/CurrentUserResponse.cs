using HoTroSinhVien.Entities;

namespace HoTroSinhVien.Dtos.Auth;

/// <summary>Thông tin tài khoản đang đăng nhập (A3). KHÔNG có mật khẩu băm.</summary>
public record CurrentUserResponse(
    string UserId,
    string FullName,
    string Email,
    string Role,
    string Status,
    bool MustChangePassword,
    DateTime? LastLoginAt)
{
    /// <summary>Chuyển entity User -> DTO, chỉ lấy các trường được phép trả cho client.</summary>
    public static CurrentUserResponse From(User user) => new(
        user.UserId,
        user.FullName,
        user.Email,
        user.Role,
        user.Status,
        user.MustChangePassword,
        user.LastLoginAt);
}