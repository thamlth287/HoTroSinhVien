using HoTroSinhVien.Dtos.Sections;

namespace HoTroSinhVien.Dtos.Plans;

/// <summary>Một dòng trong danh sách phương án của học kỳ.</summary>
public record PlanSummaryResponse(
    int Id,
    int SemesterId,
    string Name,
    string? Note,
    bool IsPrimary,
    int SectionCount,
    int CustomCourseCount,
    int TotalCredits,
    int ConflictCount,
    DateTime UpdatedAt,
    string Source,
    DateTime? SyncedAt);

/// <summary>Chi tiết phương án: lớp đã chọn, môn cá nhân, các chỗ trùng lịch.</summary>
public record PlanDetailResponse(
    int Id,
    int SemesterId,
    string SemesterName,
    string SemesterDisplayName,
    DateOnly SemesterStartDate,
    int Weeks,
    int? CurrentWeek,
    string Name,
    string? Note,
    bool IsPrimary,
    int TotalCredits,
    IReadOnlyList<SectionResponse> Sections,
    IReadOnlyList<CustomCourseResponse> CustomCourses,
    IReadOnlyList<PlanConflictResponse> Conflicts,
    DateTime UpdatedAt,
    string Source,
    DateTime? SyncedAt);

/// <summary>Môn cá nhân.</summary>
public record CustomCourseResponse(
    int Id,
    string Name,
    string? Note,
    IReadOnlyList<CustomSessionResponse> Sessions);

/// <summary>Buổi của môn cá nhân - cùng tên trường với SessionResponse để giao diện dùng chung.</summary>
public record CustomSessionResponse(
    int Id,
    byte DayOfWeek,
    string DayName,
    byte StartPeriod,
    byte EndPeriod,
    TimeOnly StartTime,
    TimeOnly EndTime,
    string? Room,
    byte StartWeek,
    byte EndWeek,
    DateOnly FirstDate,
    DateOnly LastDate);

/// <summary>Một mục trong phương án: lớp của trường hoặc môn cá nhân.</summary>
public record PlanItemRef(string Kind, int Id, string Name);

/// <summary>Hai buổi của 2 mục khác nhau học cùng thứ, tiết giao nhau, tuần giao nhau.</summary>
public record PlanConflictResponse(
    PlanItemRef First,
    PlanItemRef Second,
    byte DayOfWeek,
    string DayName,
    byte FromPeriod,
    byte ToPeriod,
    byte FromWeek,
    byte ToWeek);
