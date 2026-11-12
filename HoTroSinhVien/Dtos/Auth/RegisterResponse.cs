namespace HoTroSinhVien.Dtos.Auth;

/// <summary>Dữ liệu trả về sau khi đăng ký.</summary>
public record RegisterResponse(
    string StudentCode,
    string FullName,
    string Email,
    string Role,
    string Status,
    DateTime CreatedAt,
    string Message);
