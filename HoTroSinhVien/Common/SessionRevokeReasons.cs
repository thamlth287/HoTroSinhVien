namespace HoTroSinhVien.Common;

/// <summary>Lý do phiên bị thu hồi (auth_sessions.revoked_reason).</summary>
public static class SessionRevokeReasons
{
    /// <summary>Đã dùng để refresh -> thay bằng phiên mới. Dùng lại token này = dấu hiệu bị đánh cắp.</summary>
    public const string Rotated = "ROTATED";
    public const string Logout = "LOGOUT";
    public const string LogoutAll = "LOGOUT_ALL";
    public const string PasswordChanged = "PASSWORD_CHANGED";
    public const string AccountLocked = "ACCOUNT_LOCKED";
    public const string ReuseDetected = "REUSE_DETECTED";
}