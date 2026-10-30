using HoTroSinhVien.Common;

namespace HoTroSinhVien.Entities;

/// <summary>
/// Tài khoản đăng nhập (bảng users). Dùng chung cho sinh viên và quản trị viên.
/// </summary>
public class User
{
    public long UserId { get; set; }

    /// <summary>SV: mã sinh viên (VD CT080101). Admin: tên tự đặt.</summary>
    public string Username { get; set; } = string.Empty;

    public string Email { get; set; } = string.Empty;

    /// <summary>Mật khẩu ĐÃ BĂM - không bao giờ lưu mật khẩu gốc (BR-02).</summary>
    public string PasswordHash { get; set; } = string.Empty;

    /// <summary>true khi Admin cấp mật khẩu tạm -> bắt buộc đổi (BR-05).</summary>
    public bool MustChangePassword { get; set; }

    public string Role { get; set; } = UserRoles.Student;

    public string FullName { get; set; } = string.Empty;

    /// <summary>MALE | FEMALE | OTHER | null.</summary>
    public string? Gender { get; set; }

    public DateOnly? DateOfBirth { get; set; }

    public string? Phone { get; set; }

    public string? AvatarUrl { get; set; }

    public string Status { get; set; } = UserStatuses.Active;

    /// <summary>Số lần sai mật khẩu liên tiếp (BR-04).</summary>
    public byte FailedLoginCount { get; set; }

    /// <summary>Khóa đăng nhập tạm đến thời điểm này (BR-04).</summary>
    public DateTime? LockedUntil { get; set; }

    public DateTime? LastLoginAt { get; set; }

    public DateTime? PasswordChangedAt { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }

    // ===== Navigation property (quan hệ) =====

    /// <summary>Hồ sơ sinh viên (1-1). Null với tài khoản Admin.</summary>
    public StudentProfile? StudentProfile { get; set; }

    /// <summary>Các phiên đăng nhập (1-n).</summary>
    public ICollection<AuthSession> AuthSessions { get; set; } = new List<AuthSession>();

    /// <summary>Các mã đặt lại mật khẩu đã cấp (1-n).</summary>
    public ICollection<PasswordResetCode> PasswordResetCodes { get; set; } = new List<PasswordResetCode>();
}