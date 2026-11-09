namespace HoTroSinhVien.Dtos.Sections;

/// <param name="SectionCode">Tên lớp học phần.</param>
/// <param name="Status">PLANNED | CANCELLED.</param>
/// <param name="Source">ADMIN (Admin nhập) | QLDT (lấy từ QLĐT khi sinh viên đồng bộ).</param>
public record SectionResponse(
    int Id,
    int SemesterId,
    string SemesterName,
    int CourseId,
    string CourseCode,
    string CourseName,
    int? Credits,
    string SectionCode,
    string? LecturerName,
    short? Capacity,
    string Status,
    string? CohortGroup,
    string? Note,
    string Source,
    IReadOnlyList<SessionResponse> Sessions);

/// <param name="DayName">"Thứ 2" ... "Chủ nhật".</param>
/// <param name="StartTime">Giờ bắt đầu tiết đầu, VD 07:00.</param>
/// <param name="EndTime">Giờ kết thúc tiết cuối.</param>
/// <param name="FirstDate">Ngày học đầu tiên (thứ đó của tuần bắt đầu).</param>
/// <param name="LastDate">Ngày học cuối cùng (thứ đó của tuần kết thúc).</param>
public record SessionResponse(
    int Id,
    byte DayOfWeek,
    string DayName,
    byte StartPeriod,
    byte EndPeriod,
    TimeOnly StartTime,
    TimeOnly EndTime,
    string? Room,
    string SessionType,
    byte StartWeek,
    byte EndWeek,
    DateOnly FirstDate,
    DateOnly LastDate);

public record ClassPeriodResponse(byte PeriodNo, TimeOnly StartTime, TimeOnly EndTime);
