using HoTroSinhVien.Dtos.Plans;
using HoTroSinhVien.Dtos.Schedule;

namespace HoTroSinhVien.Services.Schedule;

/// <summary>Lịch học của chính sinh viên: thời khoá biểu QLĐT + lịch cá nhân.</summary>
public interface IScheduleService
{
    /// <summary>Lịch tuần chứa ngày date (null = hôm nay theo giờ Việt Nam).</summary>
    Task<ScheduleWeekResponse> GetWeekAsync(string studentId, DateOnly? date, CancellationToken cancellationToken = default);

    /// <summary>Lịch cá nhân của một học kỳ (null = học kỳ hiện tại).</summary>
    Task<PersonalEventsResponse> GetPersonalAsync(string studentId, int? semesterId, CancellationToken cancellationToken = default);

    Task<PersonalEventsResponse> AddPersonalAsync(string studentId, int? semesterId, CustomCourseRequest request, CancellationToken cancellationToken = default);

    Task<PersonalEventsResponse> UpdatePersonalAsync(string studentId, int eventId, CustomCourseRequest request, CancellationToken cancellationToken = default);

    Task<PersonalEventsResponse> DeletePersonalAsync(string studentId, int eventId, CancellationToken cancellationToken = default);
}
