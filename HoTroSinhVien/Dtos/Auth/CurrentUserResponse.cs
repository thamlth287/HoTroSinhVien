namespace HoTroSinhVien.Dtos.Auth;

/// <summary>Thông tin tài khoản đang đăng nhập (A3). KHÔNG có mật khẩu băm.</summary>
public record CurrentUserResponse(
    string UserId,
    string FullName,
    string Email,
    string Role,
    string Status,
    bool MustChangePassword,
    DateTime? LastLoginAt);