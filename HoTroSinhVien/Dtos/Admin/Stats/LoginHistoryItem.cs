namespace HoTroSinhVien.Dtos.Admin.Stats;

/// <summary>H4 - Một dòng nhật ký đăng nhập (không bao giờ có mật khẩu).</summary>
public record LoginHistoryItem(
    long Id,
    string? UserId,
    string UsernameAttempted,
    bool IsSuccess,
    string? FailureReason,
    string? IpAddress,
    string? UserAgent,
    DateTime AttemptedAt);