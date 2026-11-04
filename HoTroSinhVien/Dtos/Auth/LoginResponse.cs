namespace HoTroSinhVien.Dtos.Auth;

/// <summary>
/// Kết quả đăng nhập thành công.
/// AccessToken: gửi kèm mọi request cần đăng nhập, header "Authorization: Bearer &lt;token&gt;".
/// RefreshToken: dùng để xin access token mới khi hết hạn (bước sau).
/// </summary>
public record LoginResponse(
    string AccessToken,
    DateTimeOffset AccessTokenExpiresAt,
    string RefreshToken,
    DateTimeOffset RefreshTokenExpiresAt,
    CurrentUserResponse User);