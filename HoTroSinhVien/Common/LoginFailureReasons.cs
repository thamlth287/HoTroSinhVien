namespace HoTroSinhVien.Common;

/// <summary>Mã lý do đăng nhập thất bại, ghi vào login_histories.failure_reason (H4).</summary>
public static class LoginFailureReasons
{
    public const string UserNotFound = "USER_NOT_FOUND";
    public const string WrongPassword = "WRONG_PASSWORD";
    public const string NotVerified = "NOT_VERIFIED";
    public const string AccountLocked = "ACCOUNT_LOCKED";
    public const string TemporarilyLocked = "TEMP_LOCKED";
}