namespace HoTroSinhVien.Entities;

/// <summary>
/// Nhật ký đăng nhập (bảng login_histories) - chức năng H4.
/// Ghi cả lần thất bại; UserId = null khi tên đăng nhập không tồn tại.
/// </summary>
public class LoginHistory
{
    public long LoginHistoryId { get; set; }

    public string? UserId { get; set; } = string.Empty;

    /// <summary>Tên đăng nhập người dùng đã gõ (không bao giờ ghi mật khẩu).</summary>
    public string UsernameAttempted { get; set; } = string.Empty;

    public bool IsSuccess { get; set; }

    /// <summary>Mã lý do thất bại: USER_NOT_FOUND, WRONG_PASSWORD, LOCKED... (null nếu thành công).</summary>
    public string? FailureReason { get; set; }

    public string? IpAddress { get; set; }

    public string? UserAgent { get; set; }

    public DateTime AttemptedAt { get; set; }
}