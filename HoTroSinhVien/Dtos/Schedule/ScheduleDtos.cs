using HoTroSinhVien.Dtos.Plans;

namespace HoTroSinhVien.Dtos.Schedule;

/// <summary>Học kỳ chứa tuần đang xem (rút gọn).</summary>
public record ScheduleSemesterRef(int Id, string Name, string DisplayName, DateOnly StartDate, DateOnly EndDate, int Weeks);

/// <summary>Thời khoá biểu lấy từ QLĐT của học kỳ (bảng student_timetables). SyncedAt = lần lấy gần nhất.</summary>
public record ScheduleTimetableRef(int Id, DateTime SyncedAt, int SectionCount);

/// <summary>Các loại mục trên Lịch học.</summary>
public static class ScheduleItemKinds
{
    public const string Section = "SECTION";    // lớp trên trường (từ thời khoá biểu QLĐT)
    public const string Personal = "PERSONAL";  // lịch cá nhân
}

/// <summary>
/// Một buổi trong ngày. Kind = SECTION | PERSONAL.
/// StartTime/EndTime lấy theo khung giờ tiết (class_periods).
/// </summary>
public record ScheduleItemResponse(
    string Kind,
    int? SectionId,
    int? PersonalEventId,
    string Title,
    string? CourseCode,
    string? SectionCode,
    string? SessionType,
    byte StartPeriod,
    byte EndPeriod,
    TimeOnly? StartTime,
    TimeOnly? EndTime,
    string? Room,
    string? LecturerName);

/// <summary>Một ngày trong tuần. DayOfWeek theo cách gọi của trường: 2 = Thứ Hai ... 8 = Chủ nhật.</summary>
public record ScheduleDayResponse(
    DateOnly Date,
    int DayOfWeek,
    string DayName,
    bool IsToday,
    IReadOnlyList<ScheduleItemResponse> Items);

/// <summary>
/// Lịch học của một tuần (thứ Hai -> Chủ nhật) chứa ngày được hỏi: lớp trong thời khoá biểu QLĐT + lịch cá nhân.
/// Semester = null khi tuần ngoài học kỳ; Timetable = null khi chưa lấy thời khoá biểu; Message giải thích.
/// </summary>
public record ScheduleWeekResponse(
    DateOnly Date,
    DateOnly Today,
    DateOnly WeekStart,
    DateOnly WeekEnd,
    ScheduleSemesterRef? Semester,
    int? WeekNo,
    ScheduleTimetableRef? Timetable,
    string? Message,
    int TotalItems,
    IReadOnlyList<ScheduleDayResponse> Days);

/// <summary>
/// Lịch cá nhân của SV trong một học kỳ (D5.1) + chỗ trùng giờ với lớp trên trường / giữa các lịch cá nhân.
/// Events dùng cùng dạng với môn cá nhân của phương án để giao diện dùng chung form; Conflicts: Kind = SECTION | PERSONAL.
/// </summary>
public record PersonalEventsResponse(
    int SemesterId,
    string SemesterName,
    string SemesterDisplayName,
    DateOnly SemesterStartDate,
    int Weeks,
    int? CurrentWeek,
    IReadOnlyList<CustomCourseResponse> Events,
    IReadOnlyList<PlanConflictResponse> Conflicts);
