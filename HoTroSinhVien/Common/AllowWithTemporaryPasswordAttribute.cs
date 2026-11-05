namespace HoTroSinhVien.Common;

/// <summary>
/// Đánh dấu endpoint vẫn dùng được khi người dùng đang dùng mật khẩu tạm (BR-05),
/// VD: xem thông tin tài khoản, đổi mật khẩu, đăng xuất.
/// Endpoint KHÔNG có attribute này sẽ bị chặn 403 cho tới khi đổi mật khẩu.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class AllowWithTemporaryPasswordAttribute : Attribute;