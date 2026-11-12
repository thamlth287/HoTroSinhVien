namespace HoTroSinhVien.Dtos.Profile;

/// <summary>B1 - Hồ sơ của người đang đăng nhập.</summary>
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

public record StudentInfoResponse(string? ClassName, string? DefaultClassName, string? Cohort, string? Major);
