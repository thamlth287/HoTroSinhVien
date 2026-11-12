namespace HoTroSinhVien.Dtos.Semesters;

public record SemesterResponse(
    int Id,
    string Name,
    string DisplayName,
    DateOnly StartDate,
    DateOnly EndDate,
    int Weeks,
    bool IsCurrent,
    int? CurrentWeek);
