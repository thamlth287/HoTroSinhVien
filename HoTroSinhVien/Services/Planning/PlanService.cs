using HoTroSinhVien.Common;
using HoTroSinhVien.Data;
using HoTroSinhVien.Dtos;
using HoTroSinhVien.Dtos.Plans;
using HoTroSinhVien.Entities;
using HoTroSinhVien.Exceptions;
using HoTroSinhVien.Services.Academic;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace HoTroSinhVien.Services.Planning;

/// <summary>
/// Quy tắc:
/// - Phương án thuộc một học kỳ; tối đa 10 phương án/học kỳ, tên không trùng.
/// - Phương án đầu tiên của học kỳ tự là phương án chính; luôn tối đa 1 phương án chính.
/// - Lớp thêm vào phải cùng học kỳ, chưa bị huỷ, mỗi môn chỉ 1 lớp, tối đa 15 lớp.
/// - Môn cá nhân (D4b): tối đa 10 môn/phương án, tuần trong học kỳ, các buổi của cùng môn không chồng nhau.
/// - Trùng lịch (giữa lớp và lớp, lớp và môn cá nhân...) chỉ CẢNH BÁO (trả về trong Conflicts), vẫn cho lưu.
/// </summary>
public class PlanService : IPlanService
{
    private readonly AppDbContext _db;
    private readonly ISectionService _sectionService;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<PlanService> _logger;

    public PlanService(AppDbContext db, ISectionService sectionService, TimeProvider timeProvider, ILogger<PlanService> logger)
    {
        _db = db;
        _sectionService = sectionService;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    // ===================== Xem =====================

    public async Task<IReadOnlyList<PlanSummaryResponse>> GetListAsync(string studentId, int semesterId, CancellationToken cancellationToken = default)
    {
        var semester = await _db.Semesters.AsNoTracking().FirstOrDefaultAsync(s => s.SemesterId == semesterId, cancellationToken);
        if (semester is null)
        {
            return [];
        }

        var plans = await _db.SchedulePlans.AsNoTracking()
            .Where(p => p.StudentId == studentId && p.SemesterId == semesterId)
            .Include(p => p.Sections)
            .Include(p => p.CustomCourses).ThenInclude(c => c.Sessions)
            .AsSplitQuery()
            .ToListAsync(cancellationToken);

        // Tải mọi lớp của các phương án 1 lần rồi tính trong bộ nhớ (tối đa 10 x 15 lớp)
        var allIds = plans.SelectMany(p => p.Sections).Select(s => s.SectionId).Distinct().ToList();
        var sections = (await _sectionService.GetManyAsync(allIds, cancellationToken)).ToDictionary(s => s.Id);
        var periods = await LoadPeriodsAsync(cancellationToken);

        return plans
            .OrderByDescending(p => p.IsPrimary).ThenBy(p => p.CreatedAt).ThenBy(p => p.PlanId)
            .Select(p =>
            {
                var chosen = p.Sections.Where(ps => sections.ContainsKey(ps.SectionId)).Select(ps => sections[ps.SectionId]).ToList();
                var customs = ToCustomResponses(p.CustomCourses, semester.StartDate, periods);
                return new PlanSummaryResponse(
                    p.PlanId, p.SemesterId, p.Name, p.Note, p.IsPrimary, chosen.Count, customs.Count,
                    PlanConflictFinder.TotalCredits(chosen), PlanConflictFinder.Find(chosen, customs).Count, p.UpdatedAt,
                    p.Source, p.SyncedAt);
            })
            .ToList();
    }

    public async Task<PlanDetailResponse> GetAsync(string studentId, int planId, CancellationToken cancellationToken = default)
    {
        var plan = await _db.SchedulePlans.AsNoTracking()
                       .Include(p => p.Semester)
                       .Include(p => p.Sections)
                       .Include(p => p.CustomCourses).ThenInclude(c => c.Sessions)
                       .AsSplitQuery()
                       .FirstOrDefaultAsync(p => p.PlanId == planId && p.StudentId == studentId, cancellationToken)
                   ?? throw PlanNotFound(planId);

        var sections = await _sectionService.GetManyAsync(plan.Sections.Select(s => s.SectionId).ToList(), cancellationToken);
        var semester = plan.Semester;
        var customs = ToCustomResponses(plan.CustomCourses, semester.StartDate, await LoadPeriodsAsync(cancellationToken));
        var today = DateOnly.FromDateTime(_timeProvider.GetVietnamNow());

        return new PlanDetailResponse(
            plan.PlanId, plan.SemesterId, semester.Name, SemesterRules.DisplayNameOf(semester.Name), semester.StartDate,
            SemesterRules.WeeksBetween(semester.StartDate, semester.EndDate),
            SemesterRules.WeekOf(semester.StartDate, semester.EndDate, today),
            plan.Name, plan.Note, plan.IsPrimary,
            PlanConflictFinder.TotalCredits(sections), sections, customs,
            PlanConflictFinder.Find(sections, customs), plan.UpdatedAt, plan.Source, plan.SyncedAt);
    }

    // ===================== Phương án =====================

    public async Task<PlanDetailResponse> CreateAsync(string studentId, CreatePlanRequest request, CancellationToken cancellationToken = default)
    {
        var semesterId = request.SemesterId!.Value;
        if (!await _db.Semesters.AnyAsync(s => s.SemesterId == semesterId, cancellationToken))
        {
            throw new BusinessRuleException("Học kỳ không tồn tại.");
        }

        var name = PlanRules.Normalize(request.Name);
        await EnsureCanAddPlanAsync(studentId, semesterId, name, cancellationToken);

        var now = _timeProvider.GetVietnamNow();
        var plan = new SchedulePlan
        {
            StudentId = studentId,
            SemesterId = semesterId,
            Name = name,
            Note = Clean(request.Note),
            // Phương án đầu tiên của học kỳ tự thành phương án chính
            IsPrimary = !await _db.SchedulePlans.AnyAsync(p => p.StudentId == studentId && p.SemesterId == semesterId, cancellationToken),
            CreatedAt = now,
            UpdatedAt = now
        };
        _db.SchedulePlans.Add(plan);
        await SaveAsync(name, cancellationToken);

        _logger.LogInformation("Sinh viên {StudentId} tạo phương án {PlanId}", studentId, plan.PlanId);
        return await GetAsync(studentId, plan.PlanId, cancellationToken);
    }

    public async Task<PlanDetailResponse> UpdateAsync(string studentId, int planId, UpdatePlanRequest request, CancellationToken cancellationToken = default)
    {
        var plan = await FindOwnedAsync(studentId, planId, cancellationToken);
        var name = PlanRules.Normalize(request.Name);
        if (await _db.SchedulePlans.AnyAsync(p => p.StudentId == studentId && p.SemesterId == plan.SemesterId
                                                  && p.Name == name && p.PlanId != planId, cancellationToken))
        {
            throw new ConflictException($"Bạn đã có phương án tên \"{name}\" trong học kỳ này.");
        }

        plan.Name = name;
        plan.Note = Clean(request.Note);
        plan.UpdatedAt = _timeProvider.GetVietnamNow();
        await SaveAsync(name, cancellationToken);
        return await GetAsync(studentId, planId, cancellationToken);
    }

    public async Task<PlanDetailResponse> CopyAsync(string studentId, int planId, CopyPlanRequest request, CancellationToken cancellationToken = default)
    {
        var source = await _db.SchedulePlans.AsNoTracking()
                         .Include(p => p.Sections)
                         .Include(p => p.CustomCourses).ThenInclude(c => c.Sessions)
                         .AsSplitQuery()
                         .FirstOrDefaultAsync(p => p.PlanId == planId && p.StudentId == studentId, cancellationToken)
                     ?? throw PlanNotFound(planId);

        var name = PlanRules.Normalize(request.Name);
        await EnsureCanAddPlanAsync(studentId, source.SemesterId, name, cancellationToken);

        var now = _timeProvider.GetVietnamNow();
        var copy = new SchedulePlan
        {
            StudentId = studentId,
            SemesterId = source.SemesterId,
            Name = name,
            Note = source.Note,
            IsPrimary = false,
            CreatedAt = now,
            UpdatedAt = now,
            Sections = source.Sections.Select(s => new PlanSection { SectionId = s.SectionId, AddedAt = now }).ToList(),
            CustomCourses = source.CustomCourses.Select(c => new PlanCustomCourse
            {
                Name = c.Name,
                Note = c.Note,
                CreatedAt = now,
                Sessions = c.Sessions.Select(x => new PlanCustomSession
                {
                    DayOfWeek = x.DayOfWeek, StartPeriod = x.StartPeriod, EndPeriod = x.EndPeriod,
                    Room = x.Room, StartWeek = x.StartWeek, EndWeek = x.EndWeek
                }).ToList()
            }).ToList()
        };
        _db.SchedulePlans.Add(copy);
        await SaveAsync(name, cancellationToken);

        _logger.LogInformation("Sinh viên {StudentId} sao chép phương án {PlanId} thành {CopyId}", studentId, planId, copy.PlanId);
        return await GetAsync(studentId, copy.PlanId, cancellationToken);
    }

    public async Task<MessageResponse> DeleteAsync(string studentId, int planId, CancellationToken cancellationToken = default)
    {
        var plan = await FindOwnedAsync(studentId, planId, cancellationToken);
        if (plan.Source == PlanRules.Sources.Qldt)
        {
            throw new BusinessRuleException("Lịch đã đăng ký trên QLĐT không xoá được. Đồng bộ lại QLĐT để cập nhật.");
        }

        await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
        _db.SchedulePlans.Remove(plan);   // các lớp đã chọn xoá theo (CASCADE)
        await _db.SaveChangesAsync(cancellationToken);

        // Xoá phương án chính -> phương án tạo sớm nhất còn lại thành phương án chính
        if (plan.IsPrimary)
        {
            var next = await _db.SchedulePlans
                .Where(p => p.StudentId == studentId && p.SemesterId == plan.SemesterId)
                .OrderBy(p => p.CreatedAt).ThenBy(p => p.PlanId)
                .FirstOrDefaultAsync(cancellationToken);
            if (next is not null)
            {
                next.IsPrimary = true;
                await _db.SaveChangesAsync(cancellationToken);
            }
        }

        await transaction.CommitAsync(cancellationToken);
        _logger.LogInformation("Sinh viên {StudentId} xoá phương án {PlanId}", studentId, planId);
        return new MessageResponse($"Đã xoá phương án \"{plan.Name}\".");
    }

    public async Task<PlanDetailResponse> SetPrimaryAsync(string studentId, int planId, CancellationToken cancellationToken = default)
    {
        var plan = await FindOwnedAsync(studentId, planId, cancellationToken);
        if (!plan.IsPrimary)
        {
            // Hai bước trong 1 giao dịch: bỏ phương án chính cũ TRƯỚC, rồi mới đặt phương án mới.
            // Làm 1 lần SaveChanges thì thứ tự UPDATE không chắc chắn -> có thể vi phạm ux_schedule_plans_primary.
            await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
            var now = _timeProvider.GetVietnamNow();

            var current = await _db.SchedulePlans
                .Where(p => p.StudentId == studentId && p.SemesterId == plan.SemesterId && p.IsPrimary)
                .ToListAsync(cancellationToken);
            foreach (var old in current)
            {
                old.IsPrimary = false;
                old.UpdatedAt = now;
            }
            await _db.SaveChangesAsync(cancellationToken);

            plan.IsPrimary = true;
            plan.UpdatedAt = now;
            await _db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }

        return await GetAsync(studentId, planId, cancellationToken);
    }

    // ===================== Lớp trong phương án =====================

    public async Task<PlanDetailResponse> AddSectionAsync(string studentId, int planId, AddPlanSectionRequest request, CancellationToken cancellationToken = default)
    {
        var plan = await _db.SchedulePlans.Include(p => p.Sections).ThenInclude(ps => ps.Section)
                       .FirstOrDefaultAsync(p => p.PlanId == planId && p.StudentId == studentId, cancellationToken)
                   ?? throw PlanNotFound(planId);

        EnsureEditableSections(plan);
        var sectionId = request.SectionId!.Value;
        var section = await _db.CourseSections.AsNoTracking().Include(s => s.Course)
                          .FirstOrDefaultAsync(s => s.SectionId == sectionId, cancellationToken)
                      ?? throw new NotFoundException($"Không tìm thấy lớp học phần có mã {sectionId}.");

        if (section.SemesterId != plan.SemesterId)
        {
            throw new BusinessRuleException("Lớp học phần này thuộc học kỳ khác với phương án.");
        }
        if (section.Status == SectionRules.Statuses.Cancelled)
        {
            throw new BusinessRuleException($"Lớp {section.SectionCode} đã bị huỷ, không chọn được.");
        }
        if (plan.Sections.Any(ps => ps.SectionId == sectionId))
        {
            throw new ConflictException($"Phương án đã có lớp {section.SectionCode}.");
        }

        // Mỗi môn chỉ 1 lớp trong 1 phương án
        var sameCourse = plan.Sections.FirstOrDefault(ps => ps.Section.CourseId == section.CourseId);
        if (sameCourse is not null)
        {
            if (!request.ReplaceSameCourse)
            {
                throw new ConflictException(
                    $"Phương án đã có lớp {sameCourse.Section.SectionCode} của môn {section.Course.Name}. Chọn \"Đổi sang lớp này\" nếu muốn thay.");
            }
            plan.Sections.Remove(sameCourse);
        }
        else if (plan.Sections.Count >= PlanRules.MaxSectionsPerPlan)
        {
            throw new BusinessRuleException($"Mỗi phương án tối đa {PlanRules.MaxSectionsPerPlan} lớp học phần.");
        }

        var now = _timeProvider.GetVietnamNow();
        plan.Sections.Add(new PlanSection { SectionId = sectionId, AddedAt = now });
        plan.UpdatedAt = now;

        try
        {
            await _db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            // 2 yêu cầu thêm cùng lúc
            throw new ConflictException($"Phương án đã có lớp {section.SectionCode}.");
        }

        return await GetAsync(studentId, planId, cancellationToken);
    }

    public async Task<PlanDetailResponse> RemoveSectionAsync(string studentId, int planId, int sectionId, CancellationToken cancellationToken = default)
    {
        var plan = await _db.SchedulePlans.Include(p => p.Sections)
                       .FirstOrDefaultAsync(p => p.PlanId == planId && p.StudentId == studentId, cancellationToken)
                   ?? throw PlanNotFound(planId);

        EnsureEditableSections(plan);
        var item = plan.Sections.FirstOrDefault(ps => ps.SectionId == sectionId)
                   ?? throw new NotFoundException("Lớp này không có trong phương án.");
        plan.Sections.Remove(item);
        plan.UpdatedAt = _timeProvider.GetVietnamNow();
        await _db.SaveChangesAsync(cancellationToken);

        return await GetAsync(studentId, planId, cancellationToken);
    }

    // ===================== Môn cá nhân (D4b) =====================

    public async Task<PlanDetailResponse> AddCustomCourseAsync(string studentId, int planId, CustomCourseRequest request, CancellationToken cancellationToken = default)
    {
        var plan = await _db.SchedulePlans.Include(p => p.Semester).Include(p => p.CustomCourses)
                       .FirstOrDefaultAsync(p => p.PlanId == planId && p.StudentId == studentId, cancellationToken)
                   ?? throw PlanNotFound(planId);

        if (plan.CustomCourses.Count >= PlanRules.MaxCustomCoursesPerPlan)
        {
            throw new BusinessRuleException($"Mỗi phương án tối đa {PlanRules.MaxCustomCoursesPerPlan} môn cá nhân.");
        }

        var course = new PlanCustomCourse { CreatedAt = _timeProvider.GetVietnamNow() };
        ApplyCustom(plan, course, request);
        plan.CustomCourses.Add(course);
        plan.UpdatedAt = _timeProvider.GetVietnamNow();
        await _db.SaveChangesAsync(cancellationToken);

        return await GetAsync(studentId, planId, cancellationToken);
    }

    public async Task<PlanDetailResponse> UpdateCustomCourseAsync(string studentId, int planId, int customCourseId, CustomCourseRequest request, CancellationToken cancellationToken = default)
    {
        var plan = await _db.SchedulePlans.Include(p => p.Semester)
                       .Include(p => p.CustomCourses).ThenInclude(c => c.Sessions)
                       .AsSplitQuery()
                       .FirstOrDefaultAsync(p => p.PlanId == planId && p.StudentId == studentId, cancellationToken)
                   ?? throw PlanNotFound(planId);

        var course = plan.CustomCourses.FirstOrDefault(c => c.CustomCourseId == customCourseId)
                     ?? throw new NotFoundException("Môn cá nhân này không có trong phương án.");
        ApplyCustom(plan, course, request);
        plan.UpdatedAt = _timeProvider.GetVietnamNow();
        await _db.SaveChangesAsync(cancellationToken);

        return await GetAsync(studentId, planId, cancellationToken);
    }

    public async Task<PlanDetailResponse> DeleteCustomCourseAsync(string studentId, int planId, int customCourseId, CancellationToken cancellationToken = default)
    {
        var plan = await _db.SchedulePlans.Include(p => p.CustomCourses)
                       .FirstOrDefaultAsync(p => p.PlanId == planId && p.StudentId == studentId, cancellationToken)
                   ?? throw PlanNotFound(planId);

        var course = plan.CustomCourses.FirstOrDefault(c => c.CustomCourseId == customCourseId)
                     ?? throw new NotFoundException("Môn cá nhân này không có trong phương án.");
        _db.PlanCustomCourses.Remove(course);   // các buổi xoá theo (CASCADE)
        plan.UpdatedAt = _timeProvider.GetVietnamNow();
        await _db.SaveChangesAsync(cancellationToken);

        return await GetAsync(studentId, planId, cancellationToken);
    }

    /// <summary>Kiểm tra rồi gán dữ liệu môn cá nhân; thay toàn bộ danh sách buổi.</summary>
    private static void ApplyCustom(SchedulePlan plan, PlanCustomCourse course, CustomCourseRequest request)
    {
        var name = PlanRules.Normalize(request.Name);
        if (plan.CustomCourses.Any(c => c != course && string.Equals(c.Name, name, StringComparison.CurrentCultureIgnoreCase)))
        {
            throw new ConflictException($"Phương án đã có môn cá nhân \"{name}\".");
        }

        var weeks = SemesterRules.WeeksBetween(plan.Semester.StartDate, plan.Semester.EndDate);
        var sessions = request.Sessions;
        for (var i = 0; i < sessions.Count; i++)
        {
            if (sessions[i].EndWeek > weeks)
            {
                throw new BusinessRuleException($"Buổi {i + 1}: học kỳ {plan.Semester.Name} chỉ có {weeks} tuần.");
            }

            for (var j = 0; j < i; j++)
            {
                var a = sessions[i];
                var b = sessions[j];
                if (a.DayOfWeek == b.DayOfWeek && a.StartPeriod <= b.EndPeriod && b.StartPeriod <= a.EndPeriod
                    && a.StartWeek <= b.EndWeek && b.StartWeek <= a.EndWeek)
                {
                    throw new BusinessRuleException(
                        $"Buổi {j + 1} và buổi {i + 1} trùng nhau ({SectionRules.DayName(a.DayOfWeek)}, tiết và tuần giao nhau).");
                }
            }
        }

        course.Name = name;
        course.Note = Clean(request.Note);
        course.Sessions.Clear();
        course.Sessions.AddRange(sessions.Select(x => new PlanCustomSession
        {
            DayOfWeek = x.DayOfWeek,
            StartPeriod = x.StartPeriod,
            EndPeriod = x.EndPeriod,
            Room = Clean(x.Room),
            StartWeek = x.StartWeek,
            EndWeek = x.EndWeek
        }));
    }

    private async Task<Dictionary<byte, ClassPeriod>> LoadPeriodsAsync(CancellationToken cancellationToken) =>
        await _db.ClassPeriods.AsNoTracking().ToDictionaryAsync(p => p.PeriodNo, cancellationToken);

    private static List<CustomCourseResponse> ToCustomResponses(
        IEnumerable<PlanCustomCourse> courses, DateOnly semesterStart, IReadOnlyDictionary<byte, ClassPeriod> periods) =>
        courses
            .OrderBy(c => c.CreatedAt).ThenBy(c => c.CustomCourseId)
            .Select(c => new CustomCourseResponse(c.CustomCourseId, c.Name, c.Note,
                c.Sessions
                    .OrderBy(x => x.StartWeek).ThenBy(x => x.DayOfWeek).ThenBy(x => x.StartPeriod)
                    .Select(x => new CustomSessionResponse(
                        x.CustomSessionId, x.DayOfWeek, SectionRules.DayName(x.DayOfWeek), x.StartPeriod, x.EndPeriod,
                        periods[x.StartPeriod].StartTime, periods[x.EndPeriod].EndTime, x.Room, x.StartWeek, x.EndWeek,
                        SectionRules.DateOf(semesterStart, x.StartWeek, x.DayOfWeek),
                        SectionRules.DateOf(semesterStart, x.EndWeek, x.DayOfWeek)))
                    .ToList()))
            .ToList();

    // ===================== Hàm dùng chung =====================

    /// <summary>Phương án QLĐT phản ánh lớp đã đăng ký thật: chỉ đồng bộ mới đổi lớp (môn cá nhân vẫn thêm được).</summary>
    private static void EnsureEditableSections(SchedulePlan plan)
    {
        if (plan.Source == PlanRules.Sources.Qldt)
        {
            throw new BusinessRuleException(
                "Lịch đã đăng ký trên QLĐT chỉ thay đổi khi đồng bộ lại. Muốn đổi lớp, hãy đổi trên QLĐT (trong đợt đăng ký) rồi đồng bộ.");
        }
    }

    private async Task EnsureCanAddPlanAsync(string studentId, int semesterId, string name, CancellationToken cancellationToken)
    {
        // Đã đăng ký thật trên QLĐT -> hết giai đoạn thử, học kỳ chỉ còn lịch đã đăng ký (người dùng chốt 09/11/2026)
        if (await _db.SchedulePlans.AnyAsync(p => p.StudentId == studentId && p.SemesterId == semesterId
                                                  && p.Source == PlanRules.Sources.Qldt, cancellationToken))
        {
            throw new BusinessRuleException(
                $"Bạn đã đăng ký lớp trên QLĐT cho học kỳ này nên không tạo phương án thử nữa. Lịch của bạn là \"{PlanRules.QldtPlanName}\".");
        }

        var names = await _db.SchedulePlans
            .Where(p => p.StudentId == studentId && p.SemesterId == semesterId)
            .Select(p => p.Name)
            .ToListAsync(cancellationToken);

        if (names.Count >= PlanRules.MaxPlansPerSemester)
        {
            throw new BusinessRuleException($"Mỗi học kỳ tối đa {PlanRules.MaxPlansPerSemester} phương án. Hãy xoá bớt phương án cũ.");
        }
        if (names.Contains(name, StringComparer.CurrentCultureIgnoreCase))
        {
            throw new ConflictException($"Bạn đã có phương án tên \"{name}\" trong học kỳ này.");
        }
    }

    /// <summary>Phương án của người khác cũng báo "không tìm thấy" - không để lộ là phương án đó có tồn tại.</summary>
    private async Task<SchedulePlan> FindOwnedAsync(string studentId, int planId, CancellationToken cancellationToken) =>
        await _db.SchedulePlans.FirstOrDefaultAsync(p => p.PlanId == planId && p.StudentId == studentId, cancellationToken)
        ?? throw PlanNotFound(planId);

    private static NotFoundException PlanNotFound(int planId) => new($"Không tìm thấy phương án có mã {planId}.");

    private static string? Clean(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : PlanRules.Normalize(value);

    private async Task SaveAsync(string name, CancellationToken cancellationToken)
    {
        try
        {
            await _db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            throw new ConflictException($"Bạn đã có phương án tên \"{name}\" trong học kỳ này.");
        }
    }
}
