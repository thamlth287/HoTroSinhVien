namespace HoTroSinhVien.Entities;

/// <summary>Mã xác thực 6 số gửi qua email trường (bảng verification_codes).</summary>
public class VerificationCode
{
    public long VerificationCodeId { get; set; }

    /// <summary>Mã người dùng (users.user_id = mã SV / tên Admin).</summary>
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
