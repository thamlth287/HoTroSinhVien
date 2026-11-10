using HoTroSinhVien.Dtos.Sections;

namespace HoTroSinhVien.Dtos.Plans;

/// <summary>Một dòng trong danh sách phương án của học kỳ.</summary>
/// <param name="SectionCount">Số lớp học phần của trường.</param>
/// <param name="CustomCourseCount">Số môn cá nhân.</param>
/// <param name="TotalCredits">Tổng tín chỉ các lớp của trường (môn chưa rõ tín chỉ và môn cá nhân không tính).</param>
/// <param name="ConflictCount">Số chỗ trùng lịch (kể cả với môn cá nhân).</param>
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
/// <param name="SemesterStartDate">Ngày bắt đầu học kỳ (thứ Hai tuần 1) - để giao diện tính ngày của từng tuần.</param>
/// <param name="Weeks">Số tuần của học kỳ.</param>
/// <param name="CurrentWeek">Tuần hiện tại nếu học kỳ đang diễn ra, ngược lại null.</param>
/// <param name="Conflicts">Trùng lịch chỉ là CẢNH BÁO, phương án vẫn được lưu.</param>
/// <param name="Source">MANUAL | QLDT (tạo từ lớp đã đăng ký trên QLĐT, không thêm/bỏ lớp được).</param>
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

/// <summary>Môn cá nhân (D4b).</summary>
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
/// <param name="Kind">SECTION (lớp học phần) | CUSTOM (môn cá nhân).</param>
/// <param name="Name">Tên lớp học phần hoặc tên môn cá nhân.</param>
public record PlanItemRef(string Kind, int Id, string Name);

/// <summary>Hai buổi của 2 mục khác nhau học cùng thứ, tiết giao nhau, tuần giao nhau.</summary>
/// <param name="FromPeriod">Tiết bắt đầu đoạn bị trùng.</param>
/// <param name="ToPeriod">Tiết kết thúc đoạn bị trùng.</param>
/// <param name="FromWeek">Tuần bắt đầu đoạn bị trùng.</param>
/// <param name="ToWeek">Tuần kết thúc đoạn bị trùng.</param>
public record PlanConflictResponse(
    PlanItemRef First,
    PlanItemRef Second,
    byte DayOfWeek,
    string DayName,
    byte FromPeriod,
    byte ToPeriod,
    byte FromWeek,
    byte ToWeek);
