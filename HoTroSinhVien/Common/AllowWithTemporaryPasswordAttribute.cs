namespace HoTroSinhVien.Common;

/// <summary>Đánh dấu endpoint vẫn dùng được khi người dùng đang dùng mật khẩu tạm (BR-05), VD</summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class AllowWithTemporaryPasswordAttribute : Attribute;
