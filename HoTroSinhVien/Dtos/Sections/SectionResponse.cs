namespace HoTroSinhVien.Dtos.Sections;

public record SectionResponse(
    int Id,
    int SemesterId,
    string SemesterName,
    int CourseId,
    string? CourseCode,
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
