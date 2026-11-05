namespace HoTroSinhVien.Dtos.Semesters;

/// <param name="Name">Tên theo cách đặt của trường, VD 2025_2026_1.</param>
/// <param name="DisplayName">Tên dễ đọc, VD "Học kỳ 1 năm học 2025-2026".</param>
/// <param name="Weeks">Số tuần học.</param>
/// <param name="IsCurrent">Hôm nay (giờ VN) nằm trong học kỳ.</param>
/// <param name="CurrentWeek">Tuần hiện tại nếu đang trong học kỳ, ngược lại null.</param>
public record SemesterResponse(
    int Id,
    string Name,
    string DisplayName,
    DateOnly StartDate,
    DateOnly EndDate,
    int Weeks,
    bool IsCurrent,
    int? CurrentWeek);