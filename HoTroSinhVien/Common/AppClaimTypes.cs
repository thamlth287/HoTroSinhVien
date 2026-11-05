namespace HoTroSinhVien.Common;

/// <summary>Tên các claim do hệ thống tự thêm (ngoài các claim chuẩn sub, sid, role...).</summary>
public static class AppClaimTypes
{
    /// <summary>
    /// Thêm vào người dùng hiện tại ở MỖI request khi users.must_change_password = 1 (BR-05).
    /// Đọc từ CSDL, không nằm trong token -> đổi mật khẩu xong là hết bị chặn ngay.
    /// </summary>
    public const string MustChangePassword = "must_change_password";
}