namespace HoTroSinhVien.Common;

/// <summary>BR-02: quy tắc mật khẩu dùng chung (đăng ký, đổi mật khẩu, đặt lại mật khẩu).</summary>
public static class PasswordRules
{
    public const int MinLength = 8;
    public const int MaxLength = 100;

    /// <summary>Có ít nhất 1 chữ cái và 1 chữ số.</summary>
    public const string Pattern = @"^(?=.*[A-Za-z])(?=.*\d).+$";

    public const string LengthMessage = "Mật khẩu dài từ 8 đến 100 ký tự.";
    public const string PatternMessage = "Mật khẩu phải có cả chữ và số.";
}