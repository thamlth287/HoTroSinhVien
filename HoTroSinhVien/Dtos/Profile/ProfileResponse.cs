namespace HoTroSinhVien.Dtos.Profile;

/// <summary>B1 - Hồ sơ của người đang đăng nhập. KHÔNG có mật khẩu băm hay dữ liệu bảo mật.</summary>
/// <param name="Student">Thông tin học tập; null với tài khoản Admin.</param>
public record ProfileResponse(
    string UserId,
    string FullName,
    string Email,
    string Role,
    string? Gender,
    DateOnly? DateOfBirth,
    string? Phone,
    StudentInfoResponse? Student,
    DateTime UpdatedAt);

/// <param name="ClassName">Lớp hành chính, VD CT8D.</param>
/// <param name="Cohort">Khóa, VD CT8.</param>
public record StudentInfoResponse(string? ClassName, string? Cohort, string? Major);