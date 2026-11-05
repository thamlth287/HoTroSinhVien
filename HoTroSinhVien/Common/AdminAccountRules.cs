namespace HoTroSinhVien.Common;

/// <summary>Quy tắc cho tài khoản Admin.</summary>
public static class AdminAccountRules
{
    /// <summary>Tên đăng nhập Admin: chữ thường, số, dấu chấm/gạch dưới; 3-50 ký tự; bắt đầu bằng chữ.</summary>
    public const string AdminIdPattern = @"^[a-z][a-z0-9._]{2,49}$";

    public const string AdminIdMessage =
        "Tên đăng nhập Admin gồm 3-50 ký tự: chữ thường, số, dấu chấm hoặc gạch dưới, bắt đầu bằng chữ.";
}