namespace HoTroSinhVien.Common;

/// <summary>
/// Mục đích của mã xác thực 6 số (cột verification_codes.purpose).
/// </summary>
public static class VerificationPurposes
{
    /// <summary>Xác thực email trường khi đăng ký (BR-03).</summary>
    public const string EmailVerification = "EMAIL_VERIFY";

    /// <summary>Đặt lại mật khẩu khi quên (BR-26).</summary>
    public const string PasswordReset = "PASSWORD_RESET";
}