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

/// <param name="ClassName">Lớp hành chính hiện tại, VD CT8D (sinh viên tự sửa được).</param>
/// <param name="DefaultClassName">Lớp suy ra từ mã SV, VD CT8B - dùng khi sinh viên để trống ô lớp.</param>
/// <param name="Cohort">Khóa, VD CT8 (suy ra từ mã SV, không sửa được).</param>
/// <param name="Major">Ngành (suy ra từ mã SV, không sửa được).</param>
public record StudentInfoResponse(string? ClassName, string? DefaultClassName, string? Cohort, string? Major);