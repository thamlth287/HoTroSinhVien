namespace HoTroSinhVien.Dtos.Auth;

/// <summary>Kết quả đăng nhập thành công.</summary>
public record LoginResponse(
    string AccessToken,
    DateTimeOffset AccessTokenExpiresAt,
    string RefreshToken,
    DateTimeOffset RefreshTokenExpiresAt,
    CurrentUserResponse User);
