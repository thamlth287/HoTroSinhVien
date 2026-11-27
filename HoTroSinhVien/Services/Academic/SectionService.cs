using HoTroSinhVien.Common;
using HoTroSinhVien.Data;
using HoTroSinhVien.Dtos;
using HoTroSinhVien.Dtos.Sections;
using HoTroSinhVien.Entities;
using HoTroSinhVien.Exceptions;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace HoTroSinhVien.Services.Academic;

public class SectionService : ISectionService
{
    private readonly AppDbContext _db;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<SectionService> _logger;

    public SectionService(AppDbContext db, TimeProvider timeProvider, ILogger<SectionService> logger)
    {
        _db = db;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public async Task<IReadOnlyList<ClassPeriodResponse>> GetPeriodsAsync(CancellationToken cancellationToken = default) =>
        await _db.ClassPeriods.AsNoTracking()
            .OrderBy(p => p.PeriodNo)
            .Select(p => new ClassPeriodResponse(p.PeriodNo, p.StartTime, p.EndTime))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<string>> GetCohortsAsync(int semesterId, CancellationToken cancellationToken = default)
    {
        var groups = await _db.CourseSections.AsNoTracking()
            .Where(s => s.SemesterId == semesterId && s.CohortGroup != null)
            .Select(s => s.CohortGroup!)
            .Distinct()
            .ToListAsync(cancellationToken);

        // "AT21-CT9-DT8" -> AT21, CT9, DT8; sắp theo ngành rồi số khóa (khóa trên trước)
        return groups
            .SelectMany(g => g.Split('-', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            .Select(c => c.ToUpperInvariant())
            .Distinct()
            .OrderBy(c => new string(c.TakeWhile(char.IsLetter).ToArray()), StringComparer.Ordinal)
            .ThenBy(c => int.TryParse(new string(c.SkipWhile(char.IsLetter).TakeWhile(char.IsDigit).ToArray()), out var n) ? n : int.MaxValue)
            .ThenBy(c => c, StringComparer.Ordinal)
            .ToList();
    }

    public async Task<PagedResponse<SectionResponse>> GetPageAsync(SectionListQuery query, CancellationToken cancellationToken = default)
    {
        var sections = _db.CourseSections.AsNoTracking();

        if (query.SemesterId is { } semesterId)
        {
            sections = sections.Where(s => s.SemesterId == semesterId);
        }

        if (query.CourseId is { } courseId)
        {
            sections = sections.Where(s => s.CourseId == courseId);
        }

        if (query.CourseIds is { Count: > 0 } courseIds)
        {
            sections = sections.Where(s => courseIds.Contains(s.CourseId));
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var keyword = query.Search.Trim();
            sections = sections.Where(s =>
                s.SectionCode.Contains(keyword) || (s.Course.Code != null && s.Course.Code.Contains(keyword)) ||
                s.Course.Name.Contains(keyword) || (s.LecturerName != null && s.LecturerName.Contains(keyword)));
        }

        if (!string.IsNullOrWhiteSpace(query.CohortGroup))
        {
            // "CT8" khớp "CT8-DT7" và "AT20-CT8"; không khớp nhầm "CT80" vì so theo từng phần ngăn bởi dấu
            var cohort = query.CohortGroup.Trim();
            sections = sections.Where(s => s.CohortGroup != null &&
                ("-" + s.CohortGroup + "-").Contains("-" + cohort + "-"));
        }

        var totalCount = await sections.CountAsync(cancellationToken);
        var page = await sections
            .OrderBy(s => s.Course.Code).ThenBy(s => s.SectionCode)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Include(s => s.Course)
            .Include(s => s.Semester)
            .Include(s => s.Sessions)
            .AsSplitQuery()
            .ToListAsync(cancellationToken);

        var periods = await LoadPeriodsAsync(cancellationToken);
        return new PagedResponse<SectionResponse>(
            page.Select(s => ToResponse(s, periods)).ToList(), query.Page, query.PageSize, totalCount);
    }

    public async Task<SectionResponse> GetAsync(int id, CancellationToken cancellationToken = default)
    {
        var section = await LoadFullAsync(id, cancellationToken);
        return ToResponse(section, await LoadPeriodsAsync(cancellationToken));
    }

    public async Task<IReadOnlyList<SectionResponse>> GetManyAsync(IReadOnlyCollection<int> ids, CancellationToken cancellationToken = default)
    {
        if (ids.Count == 0)
        {
            return [];
        }

        var sections = await _db.CourseSections.AsNoTracking()
            .Where(s => ids.Contains(s.SectionId))
            .Include(s => s.Course).Include(s => s.Semester).Include(s => s.Sessions)
            .AsSplitQuery()
            .OrderBy(s => s.Course.Code).ThenBy(s => s.SectionCode)
            .ToListAsync(cancellationToken);

        var periods = await LoadPeriodsAsync(cancellationToken);
        return sections.Select(s => ToResponse(s, periods)).ToList();
    }

    public async Task<SectionResponse> CreateAsync(string actorId, SectionRequest request, CancellationToken cancellationToken = default)
    {
        var section = new CourseSection();
        await ApplyAsync(section, request, cancellationToken);
        _db.CourseSections.Add(section);
        await SaveAsync(section.SectionCode, cancellationToken);

        _logger.LogInformation("Admin {ActorId} tạo lớp học phần {SectionId}", actorId, section.SectionId);
        return await GetAsync(section.SectionId, cancellationToken);
    }

    public async Task<SectionResponse> UpdateAsync(string actorId, int id, SectionRequest request, CancellationToken cancellationToken = default)
    {
        var section = await _db.CourseSections.Include(s => s.Sessions)
                          .FirstOrDefaultAsync(s => s.SectionId == id, cancellationToken)
                      ?? throw new NotFoundException($"Không tìm thấy lớp học phần có mã {id}.");

        await ApplyAsync(section, request, cancellationToken);
        await SaveAsync(section.SectionCode, cancellationToken);

        _logger.LogInformation("Admin {ActorId} sửa lớp học phần {SectionId}", actorId, id);
        return await GetAsync(id, cancellationToken);
    }

    public async Task<MessageResponse> DeleteAsync(string actorId, int id, CancellationToken cancellationToken = default)
    {
        var section = await _db.CourseSections.FirstOrDefaultAsync(s => s.SectionId == id, cancellationToken)
                      ?? throw new NotFoundException($"Không tìm thấy lớp học phần có mã {id}.");
        _db.CourseSections.Remove(section);   // buổi học xoá theo (CASCADE)

        try
        {
            await _db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 547 })
        {
            // 547: lớp đã nằm trong phương án
            throw new ConflictException($"Lớp {section.SectionCode} đang được dùng trong thời khoá biểu, không xoá được. Hãy đổi trạng thái sang Huỷ.");
        }

        _logger.LogInformation("Admin {ActorId} xoá lớp học phần {SectionId}", actorId, id);
        return new MessageResponse($"Đã xoá lớp {section.SectionCode}.");
    }

    // Hàm dùng chung

    private async Task ApplyAsync(CourseSection section, SectionRequest request, CancellationToken cancellationToken)
    {
        var semester = await _db.Semesters.AsNoTracking().FirstOrDefaultAsync(s => s.SemesterId == request.SemesterId, cancellationToken)
                       ?? throw new BusinessRuleException("Học kỳ không tồn tại.");
        if (!await _db.Courses.AnyAsync(c => c.CourseId == request.CourseId, cancellationToken))
        {
            throw new BusinessRuleException("Môn học không có trong danh mục.");
        }

        var code = SectionRules.Normalize(request.SectionCode);
        var id = section.SectionId;
        section.Source = SectionRules.Sources.Admin;   // Admin đã tạo/sửa -> đồng bộ QLĐT không ghi đè nữa
        if (await _db.CourseSections.AnyAsync(s => s.SemesterId == request.SemesterId && s.SectionCode == code && s.SectionId != id, cancellationToken))
        {
            throw new ConflictException($"Học kỳ {semester.Name} đã có lớp {code}.");
        }

        // Buổi học: tuần trong học kỳ + không chồng nhau
        var weeks = SemesterRules.WeeksBetween(semester.StartDate, semester.EndDate);
        var sessions = request.Sessions;
        for (var i = 0; i < sessions.Count; i++)
        {
            if (sessions[i].EndWeek > weeks)
            {
                throw new BusinessRuleException($"Buổi {i + 1}: học kỳ {semester.Name} chỉ có {weeks} tuần.");
            }

            for (var j = 0; j < i; j++)
            {
                if (Overlaps(sessions[i], sessions[j]))
                {
                    throw new BusinessRuleException(
                        $"Buổi {j + 1} và buổi {i + 1} trùng nhau ({SectionRules.DayName(sessions[i].DayOfWeek)}, tiết và tuần giao nhau).");
                }
            }
        }

        var now = _timeProvider.GetVietnamNow();
        section.SemesterId = request.SemesterId;
        section.CourseId = request.CourseId;
        section.SectionCode = code;
        section.LecturerName = Clean(request.LecturerName);
        section.Capacity = request.Capacity;
        section.Status = (request.Status ?? SectionRules.Statuses.Planned).ToUpperInvariant();
        section.CohortGroup = Clean(request.CohortGroup)?.ToUpperInvariant();
        section.Note = Clean(request.Note);
        section.UpdatedAt = now;
        if (id == 0)
        {
            section.CreatedAt = now;
        }

        // Thay toàn bộ danh sách buổi (đơn giản, tránh lệch giữa form và CSDL)
        section.Sessions.Clear();
        section.Sessions.AddRange(sessions.Select(s => new SectionSession
        {
            DayOfWeek = s.DayOfWeek,
            StartPeriod = s.StartPeriod,
            EndPeriod = s.EndPeriod,
            Room = Clean(s.Room),
            SessionType = (s.SessionType ?? SectionRules.SessionTypes.Theory).ToUpperInvariant(),
            StartWeek = s.StartWeek,
            EndWeek = s.EndWeek
        }));
    }

    private static bool Overlaps(SessionRequest a, SessionRequest b) =>
        a.DayOfWeek == b.DayOfWeek
        && a.StartPeriod <= b.EndPeriod && b.StartPeriod <= a.EndPeriod
        && a.StartWeek <= b.EndWeek && b.StartWeek <= a.EndWeek;

    private static string? Clean(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : SectionRules.Normalize(value);

    private async Task SaveAsync(string code, CancellationToken cancellationToken)
    {
        try
        {
            await _db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            throw new ConflictException($"Lớp {code} đã tồn tại trong học kỳ này.");
        }
    }

    private async Task<CourseSection> LoadFullAsync(int id, CancellationToken cancellationToken) =>
        await _db.CourseSections.AsNoTracking()
            .Include(s => s.Course).Include(s => s.Semester).Include(s => s.Sessions)
            .AsSplitQuery()
            .FirstOrDefaultAsync(s => s.SectionId == id, cancellationToken)
        ?? throw new NotFoundException($"Không tìm thấy lớp học phần có mã {id}.");

    private async Task<Dictionary<byte, ClassPeriod>> LoadPeriodsAsync(CancellationToken cancellationToken) =>
        await _db.ClassPeriods.AsNoTracking().ToDictionaryAsync(p => p.PeriodNo, cancellationToken);

    private static SectionResponse ToResponse(CourseSection s, IReadOnlyDictionary<byte, ClassPeriod> periods) =>
        new(s.SectionId, s.SemesterId, s.Semester.Name, s.CourseId, s.Course.Code, s.Course.Name, s.Course.Credits,
            s.SectionCode, s.LecturerName, s.Capacity, s.Status, s.CohortGroup, s.Note, s.Source,
            s.Sessions
                .OrderBy(x => x.StartWeek).ThenBy(x => x.DayOfWeek).ThenBy(x => x.StartPeriod)
                .Select(x => new SessionResponse(
                    x.SessionId, x.DayOfWeek, SectionRules.DayName(x.DayOfWeek), x.StartPeriod, x.EndPeriod,
                    periods[x.StartPeriod].StartTime, periods[x.EndPeriod].EndTime, x.Room, x.SessionType,
                    x.StartWeek, x.EndWeek,
                    SectionRules.DateOf(s.Semester.StartDate, x.StartWeek, x.DayOfWeek),
                    SectionRules.DateOf(s.Semester.StartDate, x.EndWeek, x.DayOfWeek)))
                .ToList());
}
