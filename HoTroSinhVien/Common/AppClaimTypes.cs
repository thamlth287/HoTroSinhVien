namespace HoTroSinhVien.Common;

/// <summary>Tên các claim do hệ thống tự thêm (ngoài các claim chuẩn sub, sid, role…).</summary>
public static class AppClaimTypes
{
    /// <summary>Thêm vào người dùng hiện tại ở MỖI request khi users.must_change_password = 1 (BR-05).</summary>
    public const string MustChangePassword = "must_change_password";
}
