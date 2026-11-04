namespace HoTroSinhVien.Dtos.Auth;

/// <summary>
/// Dữ liệu trả về sau khi đăng ký. KHÔNG có mật khẩu hay mật khẩu băm.
/// Status = PENDING: tài khoản chờ xác thực email (BR-03).
/// </summary>
public record RegisterResponse(
    string StudentCode,
    string FullName,
    string Email,
    string Role,
    string Status,
    DateTime CreatedAt,
    string Message);