namespace HoTroSinhVien.Entities;

/// <summary>
/// Mã xác thực 6 số gửi qua email trường (bảng verification_codes).
/// Dùng chung cho 2 mục đích: xác thực email khi đăng ký và đặt lại mật khẩu (BR-03, BR-26, BR-27).
/// KHÔNG lưu mã gốc, chỉ lưu HMAC-SHA256 của mã.
/// </summary>
public class VerificationCode
{
    public long VerificationCodeId { get; set; }

    public string UserId { get; set; } = string.Empty;

    /// <summary>EMAIL_VERIFY hoặc PASSWORD_RESET (xem Common/VerificationPurposes).</summary>
    public string Purpose { get; set; } = string.Empty;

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