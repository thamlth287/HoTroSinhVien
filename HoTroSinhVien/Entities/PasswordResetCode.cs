namespace HoTroSinhVien.Entities;

/// <summary>
/// Mã đặt lại mật khẩu gửi qua email (bảng password_reset_codes) - BR-26, BR-27.
/// KHÔNG lưu mã gốc, chỉ lưu HMAC-SHA256 của mã.
/// </summary>
public class PasswordResetCode
{
    public long PasswordResetCodeId { get; set; }

    public long UserId { get; set; }

    /// <summary>HMAC-SHA256 (64 ký tự hex) của mã 6 số.</summary>
    public string CodeHash { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; }

    /// <summary>CreatedAt + 15 phút.</summary>
    public DateTime ExpiresAt { get; set; }

    /// <summary>Số lần nhập sai; đủ 5 lần thì mã bị huỷ.</summary>
    public byte FailedAttempts { get; set; }

    /// <summary>Khác null = đã dùng hoặc đã bị vô hiệu.</summary>
    public DateTime? UsedAt { get; set; }

    public string? RequestIp { get; set; }

    public User User { get; set; } = null!;
}