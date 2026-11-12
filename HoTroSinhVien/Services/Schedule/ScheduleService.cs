using HoTroSinhVien.Common;
using HoTroSinhVien.Data;
using HoTroSinhVien.Dtos.Plans;
using HoTroSinhVien.Dtos.Schedule;
using HoTroSinhVien.Entities;
using HoTroSinhVien.Exceptions;
using HoTroSinhVien.Services.Academic;
using HoTroSinhVien.Services.Planning;
using Microsoft.EntityFrameworkCore;

namespace HoTroSinhVien.Services.Schedule;

/// <summary>
/// Quy tắc:
/// - Lịch học = thời khoá biểu HỌC KỲ ĐANG HỌC lấy từ QLĐT (student_timetables) + lịch cá nhân (personal_events).
/// - TÁCH RIÊNG với Lập lịch học (D4, schedule_plans): không đọc/ghi phương án nào; phương án cũng không hiện ở đây.
/// - Tuần tính từ thứ Hai đến Chủ nhật chứa ngày được hỏi; học kỳ là học kỳ chứa ngày đó.
/// - Chỉ đọc/ghi dữ liệu của chính sinh viên (mã lấy từ token); lịch cá nhân của người khác -> 404.
/// - Buổi chỉ hiện ở các tuần trong [tuần bắt đầu, tuần kết thúc] của buổi; lớp đã huỷ không hiện.
/// - Lịch cá nhân: tối đa 10 mục / học kỳ, tên không trùng; trùng giờ với lớp trên trường chỉ CẢNH BÁO.
/// </summary>
public class ScheduleService : IScheduleService
{
    /// <summary>Chỉ cho xem trong khoảng hợp lý, tránh truy vấn ngày vô nghĩa (năm 0001...).</summary>
    private static readonly DateOnly MinDate = new(2000, 1, 1);
    private static readonly DateOnly MaxDate = new(2100, 12, 31);

    private readonly AppDbContext _db;
    private readonly ISectionService _sectionService;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<ScheduleService> _logger;

    public ScheduleService(AppDbContext db, ISectionService sectionService, TimeProvider timeProvider, ILogger<ScheduleService> logger)
    {
        _db = db;
        _sectionService = sectionService;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    private DateOnly Today() => DateOnly.FromDateTime(_timeProvider.GetVietnamNow());

    // ===================== Lịch tuần =====================

    public async Task<ScheduleWeekResponse> GetWeekAsync(string studentId, DateOnly? date, CancellationToken cancellationToken = default)
    {
        var today = Today();
        var target = date ?? today;
        if (target < MinDate || target > MaxDate)
        {
            throw new BusinessRuleException("Ngày cần xem phải trong khoảng năm 2000 đến 2100.");
        }

        // Thứ Hai của tuần chứa target (DayOfWeek.Sunday = 0)
        var weekStart = target.AddDays(-(((int)target.DayOfWeek + 6) % 7));

        var semester = await _db.Semesters.AsNoTracking()
            .FirstOrDefaultAsync(s => s.StartDate <= target && s.EndDate >= target, cancellationToken);
        if (semester is null)
        {
            return Build(target, today, weekStart, null, null, null, "Tuần này không thuộc học kỳ nào.", NoItems);
        }

        var semesterRef = new ScheduleSemesterRef(
            semester.SemesterId, semester.Name, SemesterRules.DisplayNameOf(semester.Name),
            semester.StartDate, semester.EndDate, SemesterRules.WeeksBetween(semester.StartDate, semester.EndDate));
        var weekNo = SemesterRules.WeekOf(semester.StartDate, semester.EndDate, target);

        var timetable = await _db.StudentTimetables.AsNoTracking()
            .Where(t => t.StudentId == studentId && t.SemesterId == semester.SemesterId)
            .Include(t => t.Sections).ThenInclude(x => x.Section).ThenInclude(s => s.Course)
            .Include(t => t.Sections).ThenInclude(x => x.Section).ThenInclude(s => s.Sessions)
            .AsSplitQuery()
            .FirstOrDefaultAsync(cancellationToken);
        var personal = await _db.PersonalEvents.AsNoTracking()
            .Where(e => e.StudentId == studentId && e.SemesterId == semester.SemesterId)
            .Include(e => e.Sessions)
            .ToListAsync(cancellationToken);

        var periods = await _db.ClassPeriods.AsNoTracking().ToDictionaryAsync(p => p.PeriodNo, cancellationToken);
        var timetableRef = timetable is null ? null : new ScheduleTimetableRef(timetable.TimetableId, timetable.SyncedAt, timetable.Sections.Count);
        var message = timetable is null
            ? "Chưa có thời khoá biểu học kỳ này. Bấm \"Cập nhật từ QLĐT\" để lấy thời khoá biểu của bạn."
            : null;

        IReadOnlyList<ScheduleItemResponse> ItemsOf(DateOnly day)
        {
            var week = SemesterRules.WeekOf(semester.StartDate, semester.EndDate, day);
            if (week is null)
            {
                return [];
            }

            var dayNo = DayNo(day);
            var items = new List<ScheduleItemResponse>();

            foreach (var section in timetable?.Sections.Select(x => x.Section) ?? [])
            {
                if (section.Status == SectionRules.Statuses.Cancelled)
                {
                    continue;
                }

                items.AddRange(section.Sessions
                    .Where(s => s.DayOfWeek == dayNo && s.StartWeek <= week && s.EndWeek >= week)
                    .Select(s => new ScheduleItemResponse(
                        ScheduleItemKinds.Section, section.SectionId, null,
                        section.Course.Name, section.Course.Code, section.SectionCode, s.SessionType,
                        s.StartPeriod, s.EndPeriod, StartOf(periods, s.StartPeriod), EndOf(periods, s.EndPeriod),
                        s.Room, section.LecturerName)));
            }

            foreach (var ev in personal)
            {
                items.AddRange(ev.Sessions
                    .Where(s => s.DayOfWeek == dayNo && s.StartWeek <= week && s.EndWeek >= week)
                    .Select(s => new ScheduleItemResponse(
                        ScheduleItemKinds.Personal, null, ev.EventId,
                        ev.Name, null, null, null,
                        s.StartPeriod, s.EndPeriod, StartOf(periods, s.StartPeriod), EndOf(periods, s.EndPeriod),
                        s.Room, null)));
            }

            return items.OrderBy(i => i.StartPeriod).ThenBy(i => i.EndPeriod).ThenBy(i => i.Title).ToList();
        }

        return Build(target, today, weekStart, semesterRef, weekNo, timetableRef, message, ItemsOf);
    }

    private static readonly Func<DateOnly, IReadOnlyList<ScheduleItemResponse>> NoItems = _ => [];

    private static ScheduleWeekResponse Build(
        DateOnly target, DateOnly today, DateOnly weekStart,
        ScheduleSemesterRef? semester, int? weekNo, ScheduleTimetableRef? timetable, string? message,
        Func<DateOnly, IReadOnlyList<ScheduleItemResponse>> itemsOf)
    {
        var days = Enumerable.Range(0, 7)
            .Select(offset =>
            {
                var day = weekStart.AddDays(offset);
                var dayNo = DayNo(day);
                return new ScheduleDayResponse(day, dayNo, SectionRules.DayName(dayNo), day == today, itemsOf(day));
            })
            .ToList();

        var total = days.Sum(d => d.Items.Count);
        if (message is null && total == 0)
        {
            message = "Tuần này bạn không có buổi học nào.";
        }

        return new ScheduleWeekResponse(target, today, weekStart, weekStart.AddDays(6), semester, weekNo, timetable, message, total, days);
    }

    // ===================== Lịch cá nhân (D5.1) =====================

    public async Task<PersonalEventsResponse> GetPersonalAsync(string studentId, int? semesterId, CancellationToken cancellationToken = default) =>
        await BuildPersonalAsync(studentId, await ResolveSemesterAsync(semesterId, cancellationToken), cancellationToken);

    public async Task<PersonalEventsResponse> AddPersonalAsync(
        string studentId, int? semesterId, CustomCourseRequest request, CancellationToken cancellationToken = default)
    {
        var semester = await ResolveSemesterAsync(semesterId, cancellationToken);
        var existing = await _db.PersonalEvents
            .Where(e => e.StudentId == studentId && e.SemesterId == semester.SemesterId)
            .Select(e => new { e.EventId, e.Name })
            .ToListAsync(cancellationToken);
        if (existing.Count >= PlanRules.MaxCustomCoursesPerPlan)
        {
            throw new BusinessRuleException($"Mỗi học kỳ tối đa {PlanRules.MaxCustomCoursesPerPlan} lịch cá nhân.");
        }

        var now = _timeProvider.GetVietnamNow();
        var ev = new PersonalEvent { StudentId = studentId, SemesterId = semester.SemesterId, CreatedAt = now };
        Apply(ev, request, semester, existing.Select(e => e.Name));
        ev.UpdatedAt = now;
        _db.PersonalEvents.Add(ev);
        await SaveAsync(ev.Name, cancellationToken);

        _logger.LogInformation("SV {StudentId} thêm lịch cá nhân {EventId} học kỳ {SemesterId}", studentId, ev.EventId, semester.SemesterId);
        return await BuildPersonalAsync(studentId, semester, cancellationToken);
    }

    public async Task<PersonalEventsResponse> UpdatePersonalAsync(
        string studentId, int eventId, CustomCourseRequest request, CancellationToken cancellationToken = default)
    {
        var ev = await _db.PersonalEvents.Include(e => e.Semester).Include(e => e.Sessions)
                     .FirstOrDefaultAsync(e => e.EventId == eventId && e.StudentId == studentId, cancellationToken)
                 ?? throw NotFound();
        var others = await _db.PersonalEvents
            .Where(e => e.StudentId == studentId && e.SemesterId == ev.SemesterId && e.EventId != eventId)
            .Select(e => e.Name)
            .ToListAsync(cancellationToken);

        Apply(ev, request, ev.Semester, others);
        ev.UpdatedAt = _timeProvider.GetVietnamNow();
        await SaveAsync(ev.Name, cancellationToken);
        return await BuildPersonalAsync(studentId, ev.Semester, cancellationToken);
    }

    public async Task<PersonalEventsResponse> DeletePersonalAsync(string studentId, int eventId, CancellationToken cancellationToken = default)
    {
        var ev = await _db.PersonalEvents.Include(e => e.Semester)
                     .FirstOrDefaultAsync(e => e.EventId == eventId && e.StudentId == studentId, cancellationToken)
                 ?? throw NotFound();
        _db.PersonalEvents.Remove(ev);   // các buổi xoá theo (CASCADE)
        await _db.SaveChangesAsync(cancellationToken);
        return await BuildPersonalAsync(studentId, ev.Semester, cancellationToken);
    }

    /// <summary>Kiểm tra rồi gán dữ liệu; thay toàn bộ danh sách buổi.</summary>
    private static void Apply(PersonalEvent ev, CustomCourseRequest request, Semester semester, IEnumerable<string> otherNames)
    {
        var name = PlanRules.Normalize(request.Name);
        if (otherNames.Contains(name, StringComparer.CurrentCultureIgnoreCase))
        {
            throw new ConflictException($"Học kỳ này bạn đã có lịch cá nhân tên \"{name}\".");
        }

        CustomSessionRules.Validate(request.Sessions, SemesterRules.WeeksBetween(semester.StartDate, semester.EndDate), semester.Name);

        ev.Name = name;
        ev.Note = CustomSessionRules.Clean(request.Note);
        ev.Sessions.Clear();
        ev.Sessions.AddRange(request.Sessions.Select(x => new PersonalEventSession
        {
            DayOfWeek = x.DayOfWeek,
            StartPeriod = x.StartPeriod,
            EndPeriod = x.EndPeriod,
            Room = CustomSessionRules.Clean(x.Room),
            StartWeek = x.StartWeek,
            EndWeek = x.EndWeek
        }));
    }

    private async Task<PersonalEventsResponse> BuildPersonalAsync(string studentId, Semester semester, CancellationToken cancellationToken)
    {
        var events = await _db.PersonalEvents.AsNoTracking()
            .Where(e => e.StudentId == studentId && e.SemesterId == semester.SemesterId)
            .Include(e => e.Sessions)
            .OrderBy(e => e.CreatedAt).ThenBy(e => e.EventId)
            .ToListAsync(cancellationToken);
        var periods = await _db.ClassPeriods.AsNoTracking().ToDictionaryAsync(p => p.PeriodNo, cancellationToken);

        var responses = events.Select(e => new CustomCourseResponse(e.EventId, e.Name, e.Note,
                e.Sessions
                    .OrderBy(x => x.StartWeek).ThenBy(x => x.DayOfWeek).ThenBy(x => x.StartPeriod)
                    .Select(x => new CustomSessionResponse(
                        x.SessionId, x.DayOfWeek, SectionRules.DayName(x.DayOfWeek), x.StartPeriod, x.EndPeriod,
                        periods[x.StartPeriod].StartTime, periods[x.EndPeriod].EndTime, x.Room, x.StartWeek, x.EndWeek,
                        SectionRules.DateOf(semester.StartDate, x.StartWeek, x.DayOfWeek),
                        SectionRules.DateOf(semester.StartDate, x.EndWeek, x.DayOfWeek)))
                    .ToList()))
            .ToList();

        // Trùng giờ: chỉ những chỗ có ít nhất một lịch cá nhân (lớp-lớp do QLĐT xếp, không báo ở đây)
        var sectionIds = await _db.StudentTimetableSections
            .Where(x => x.Timetable.StudentId == studentId && x.Timetable.SemesterId == semester.SemesterId
                        && x.Section.Status != SectionRules.Statuses.Cancelled)
            .Select(x => x.SectionId)
            .ToListAsync(cancellationToken);
        var sections = await _sectionService.GetManyAsync(sectionIds, cancellationToken);
        static PlanItemRef Relabel(PlanItemRef r) =>
            r.Kind == PlanRules.ItemKinds.Custom ? r with { Kind = ScheduleItemKinds.Personal } : r;
        var conflicts = PlanConflictFinder.Find(sections, responses)
            .Where(c => c.First.Kind == PlanRules.ItemKinds.Custom || c.Second.Kind == PlanRules.ItemKinds.Custom)
            .Select(c => c with { First = Relabel(c.First), Second = Relabel(c.Second) })
            .ToList();

        return new PersonalEventsResponse(
            semester.SemesterId, semester.Name, SemesterRules.DisplayNameOf(semester.Name), semester.StartDate,
            SemesterRules.WeeksBetween(semester.StartDate, semester.EndDate),
            SemesterRules.WeekOf(semester.StartDate, semester.EndDate, Today()),
            responses, conflicts);
    }

    /// <summary>Học kỳ được chọn; không chọn = học kỳ chứa hôm nay.</summary>
    private async Task<Semester> ResolveSemesterAsync(int? semesterId, CancellationToken cancellationToken)
    {
        if (semesterId is { } id)
        {
            return await _db.Semesters.FirstOrDefaultAsync(s => s.SemesterId == id, cancellationToken)
                   ?? throw new NotFoundException("Không tìm thấy học kỳ.");
        }

        var today = Today();
        return await _db.Semesters.FirstOrDefaultAsync(s => s.StartDate <= today && s.EndDate >= today, cancellationToken)
               ?? throw new BusinessRuleException("Hôm nay không thuộc học kỳ nào. Hãy chọn học kỳ.");
    }

    private async Task SaveAsync(string name, CancellationToken cancellationToken)
    {
        try
        {
            await _db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.InnerException is Microsoft.Data.SqlClient.SqlException { Number: 2601 or 2627 })
        {
            // Hai yêu cầu cùng lúc tạo cùng tên
            throw new ConflictException($"Học kỳ này bạn đã có lịch cá nhân tên \"{name}\".");
        }
    }

    /// <summary>Lịch cá nhân của người khác cũng báo "không tìm thấy" - không để lộ là nó có tồn tại.</summary>
    private static NotFoundException NotFound() => new("Không tìm thấy lịch cá nhân.");

    /// <summary>System.DayOfWeek -> cách gọi của trường (Thứ Hai = 2 ... Chủ nhật = 8).</summary>
    private static int DayNo(DateOnly day) => day.DayOfWeek == DayOfWeek.Sunday ? 8 : (int)day.DayOfWeek + 1;

    private static TimeOnly? StartOf(IReadOnlyDictionary<byte, ClassPeriod> periods, byte period) =>
        periods.TryGetValue(period, out var p) ? p.StartTime : null;

    private static TimeOnly? EndOf(IReadOnlyDictionary<byte, ClassPeriod> periods, byte period) =>
        periods.TryGetValue(period, out var p) ? p.EndTime : null;
}
