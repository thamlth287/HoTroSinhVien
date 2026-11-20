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

    // Xem

    public async Task<IReadOnlyList<PlanSummaryResponse>> GetListAsync(string studentId, int semesterId, CancellationToken cancellationToken = default)
    {
        var semester = await _db.Semesters.AsNoTracking().FirstOrDefaultAsync(s => s.SemesterId == semesterId, cancellationToken);
        if (semester is null)
        {
            return [];
        }

        var plans = await _db.SchedulePlans.AsNoTracking()
            .Where(p => p.StudentId == studentId && p.SemesterId == semesterId && p.Source != PlanRules.Sources.Draft)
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
            PlanRules.DisplayName(plan.Source, plan.Name), plan.Note, plan.IsPrimary,
            PlanConflictFinder.TotalCredits(sections), sections, customs,
            PlanConflictFinder.Find(sections, customs), plan.UpdatedAt, plan.Source, plan.SyncedAt);
    }

    // Phương án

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
            IsPrimary = !await HasSavedPlanAsync(studentId, semesterId, cancellationToken),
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
        if (plan.Source == PlanRules.Sources.Draft)
        {
            throw new BusinessRuleException("Bản nháp chưa có tên. Bấm \"Lưu thành phương án\" để đặt tên.");
        }
        if (plan.Source == PlanRules.Sources.Qldt && name != plan.Name)
        {
            throw new BusinessRuleException("Lịch đã đăng ký trên QLĐT do hệ thống đặt tên, không đổi tên được (vẫn sửa được ghi chú).");
        }
        if (plan.Source != PlanRules.Sources.Qldt && PlanRules.IsReservedName(name))
        {
            throw ReservedName(name);
        }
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
            CustomCourses = CopyCustomCourses(source.CustomCourses, now)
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
                .Where(p => p.StudentId == studentId && p.SemesterId == plan.SemesterId && p.Source != PlanRules.Sources.Draft)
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
        return new MessageResponse(plan.Source == PlanRules.Sources.Draft
            ? "Đã xoá bản nháp."
            : $"Đã xoá phương án \"{plan.Name}\".");
    }

    public async Task<PlanDetailResponse> SetPrimaryAsync(string studentId, int planId, CancellationToken cancellationToken = default)
    {
        var plan = await FindOwnedAsync(studentId, planId, cancellationToken);
        if (plan.Source == PlanRules.Sources.Draft)
        {
            throw new BusinessRuleException("Bản nháp chưa lưu không làm phương án chính được. Lưu thành phương án trước.");
        }
        if (!plan.IsPrimary)
        {
            // Hai bước trong 1 giao dịch: bỏ phương án chính cũ TRƯỚC, rồi mới đặt phương án mới.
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

    // Bản nháp

    /// <summary>
    /// Bản nháp của học kỳ (chưa có thì tạo trống). Sinh viên xếp lớp, lịch cá nhân vào đây trước,
    /// đặt tên khi lưu (người dùng chốt 20/11/2026). Mọi thao tác trên bản nháp lưu ngay vào CSDL
    /// nên đóng trang hay mở trên máy khác vẫn còn.
    /// </summary>
    public async Task<PlanDetailResponse> GetOrCreateDraftAsync(string studentId, DraftRequest request, CancellationToken cancellationToken = default)
    {
        var semesterId = request.SemesterId!.Value;
        var draftId = await FindDraftIdAsync(studentId, semesterId, cancellationToken);
        if (draftId is null)
        {
            if (!await _db.Semesters.AnyAsync(s => s.SemesterId == semesterId, cancellationToken))
            {
                throw new BusinessRuleException("Học kỳ không tồn tại.");
            }

            var now = _timeProvider.GetVietnamNow();
            var draft = new SchedulePlan
            {
                StudentId = studentId,
                SemesterId = semesterId,
                Name = PlanRules.DraftStoredName,
                Source = PlanRules.Sources.Draft,
                IsPrimary = false,
                CreatedAt = now,
                UpdatedAt = now
            };
            _db.SchedulePlans.Add(draft);
            try
            {
                await _db.SaveChangesAsync(cancellationToken);
                draftId = draft.PlanId;
            }
            catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
            {
                // 2 tab cùng mở trang: tab kia vừa tạo bản nháp (index tên duy nhất chặn bản thứ 2)
                _db.ChangeTracker.Clear();
                draftId = await FindDraftIdAsync(studentId, semesterId, cancellationToken)
                          ?? throw new ConflictException("Không tạo được bản nháp. Tải lại trang rồi thử lại.");
            }
        }

        return await GetAsync(studentId, draftId.Value, cancellationToken);
    }

    /// <summary>Đặt tên cho bản nháp -> thành phương án đã lưu. Lần sau mở trang sẽ có bản nháp trống mới.</summary>
    public async Task<PlanDetailResponse> SaveDraftAsync(string studentId, int planId, SaveDraftRequest request, CancellationToken cancellationToken = default)
    {
        var plan = await _db.SchedulePlans.Include(p => p.Sections).Include(p => p.CustomCourses)
                       .FirstOrDefaultAsync(p => p.PlanId == planId && p.StudentId == studentId, cancellationToken)
                   ?? throw PlanNotFound(planId);
        if (plan.Source != PlanRules.Sources.Draft)
        {
            throw new BusinessRuleException("Phương án này đã được lưu. Muốn đổi tên, bấm \"Đổi tên\".");
        }
        if (plan.Sections.Count == 0 && plan.CustomCourses.Count == 0)
        {
            throw new BusinessRuleException("Bản nháp đang trống. Thêm ít nhất một lớp hoặc lịch cá nhân rồi mới lưu.");
        }

        var name = PlanRules.Normalize(request.Name);
        await EnsureCanAddPlanAsync(studentId, plan.SemesterId, name, cancellationToken);

        var now = _timeProvider.GetVietnamNow();
        plan.Name = name;
        plan.Note = Clean(request.Note);
        plan.Source = PlanRules.Sources.Manual;
        plan.IsPrimary = !await HasSavedPlanAsync(studentId, plan.SemesterId, cancellationToken);
        plan.CreatedAt = now;      // thứ tự phương án tính từ lúc lưu, không phải lúc bắt đầu nháp
        plan.UpdatedAt = now;
        await SaveAsync(name, cancellationToken);

        _logger.LogInformation("Sinh viên {StudentId} lưu bản nháp {PlanId} thành phương án", studentId, planId);
        return await GetAsync(studentId, planId, cancellationToken);
    }

    /// <summary>Chép lớp và lịch cá nhân của một phương án vào bản nháp (thay nội dung bản nháp) để sửa rồi lưu thành phương án mới.</summary>
    public async Task<PlanDetailResponse> CopyToDraftAsync(string studentId, int planId, CancellationToken cancellationToken = default)
    {
        var source = await _db.SchedulePlans.AsNoTracking()
                         .Include(p => p.Sections)
                         .Include(p => p.CustomCourses).ThenInclude(c => c.Sessions)
                         .AsSplitQuery()
                         .FirstOrDefaultAsync(p => p.PlanId == planId && p.StudentId == studentId, cancellationToken)
                     ?? throw PlanNotFound(planId);
        if (source.Source == PlanRules.Sources.Draft)
        {
            throw new BusinessRuleException("Đây đã là bản nháp.");
        }

        var draftId = (await GetOrCreateDraftAsync(studentId, new DraftRequest { SemesterId = source.SemesterId }, cancellationToken)).Id;
        var draft = await _db.SchedulePlans
            .Include(p => p.Sections)
            .Include(p => p.CustomCourses)
            .AsSplitQuery()
            .FirstAsync(p => p.PlanId == draftId, cancellationToken);

        var now = _timeProvider.GetVietnamNow();
        await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
        // Xoá nội dung cũ trước (lớp có thể trùng khoá với lớp sắp chép vào)
        _db.PlanSections.RemoveRange(draft.Sections);
        _db.PlanCustomCourses.RemoveRange(draft.CustomCourses);
        await _db.SaveChangesAsync(cancellationToken);

        draft.Note = source.Note;
        draft.UpdatedAt = now;
        draft.Sections = source.Sections.Select(s => new PlanSection { SectionId = s.SectionId, AddedAt = now }).ToList();
        draft.CustomCourses = CopyCustomCourses(source.CustomCourses, now);
        await _db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return await GetAsync(studentId, draftId, cancellationToken);
    }

    private async Task<int?> FindDraftIdAsync(string studentId, int semesterId, CancellationToken cancellationToken) =>
        await _db.SchedulePlans
            .Where(p => p.StudentId == studentId && p.SemesterId == semesterId && p.Source == PlanRules.Sources.Draft)
            .Select(p => (int?)p.PlanId)
            .FirstOrDefaultAsync(cancellationToken);

    /// <summary>Đã có phương án lưu (tự lập hoặc QLĐT) trong học kỳ chưa - bản nháp không tính.</summary>
    private Task<bool> HasSavedPlanAsync(string studentId, int semesterId, CancellationToken cancellationToken) =>
        _db.SchedulePlans.AnyAsync(p => p.StudentId == studentId && p.SemesterId == semesterId
                                        && p.Source != PlanRules.Sources.Draft, cancellationToken);

    private static List<PlanCustomCourse> CopyCustomCourses(IEnumerable<PlanCustomCourse> courses, DateTime now) =>
        courses.Select(c => new PlanCustomCourse
        {
            Name = c.Name,
            Note = c.Note,
            CreatedAt = now,
            Sessions = c.Sessions.Select(x => new PlanCustomSession
            {
                DayOfWeek = x.DayOfWeek, StartPeriod = x.StartPeriod, EndPeriod = x.EndPeriod,
                Room = x.Room, StartWeek = x.StartWeek, EndWeek = x.EndWeek
            }).ToList()
        }).ToList();

    // Lớp trong phương án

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

    // Môn cá nhân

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
        CustomSessionRules.Validate(sessions, weeks, plan.Semester.Name);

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

    // Hàm dùng chung

    /// <summary>
    /// Phương án QLĐT phản ánh lớp đã đăng ký thật: chỉ đồng bộ mới đổi lớp (môn cá nhân vẫn thêm được).
    /// Muốn thử đổi lớp: sao chép thành phương án thử.
    /// </summary>
    private static void EnsureEditableSections(SchedulePlan plan)
    {
        if (plan.Source == PlanRules.Sources.Qldt)
        {
            throw new BusinessRuleException(
                "Lịch đã đăng ký trên QLĐT chỉ thay đổi khi đồng bộ lại. Muốn thử đổi lớp, bấm \"Sao chép\" để tạo phương án thử từ lịch này.");
        }
    }

    /// <summary>
    /// Phương án thử luôn tạo được (kể cả khi đã có lịch đăng ký trên QLĐT): sinh viên xếp thử các lớp
    /// đang mở đăng ký và lịch cá nhân, lưu lại phương án thay vì chụp màn hình (người dùng chốt 19/11/2026).
    /// </summary>
    private async Task EnsureCanAddPlanAsync(string studentId, int semesterId, string name, CancellationToken cancellationToken)
    {
        if (PlanRules.IsReservedName(name))
        {
            throw ReservedName(name);
        }

        var names = await _db.SchedulePlans
            .Where(p => p.StudentId == studentId && p.SemesterId == semesterId && p.Source != PlanRules.Sources.Draft)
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

    private static BusinessRuleException ReservedName(string name) =>
        new($"Tên \"{name}\" do hệ thống dùng (bản nháp, lịch QLĐT). Hãy đặt tên khác.");

    private static string? Clean(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : PlanRules.Normalize(value);

    private async Task SaveAsync(string name, CancellationToken cancellationToken)
    {
        try
        {
            await _db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 } sql)
        {
            // 2 yêu cầu tạo phương án đầu tiên cùng lúc: cả 2 muốn làm phương án chính
            if (sql.Message.Contains("ux_schedule_plans_primary", StringComparison.OrdinalIgnoreCase))
            {
                throw new ConflictException("Bạn vừa tạo một phương án khác cùng lúc. Tải lại trang rồi thử lại.");
            }
            throw new ConflictException($"Bạn đã có phương án tên \"{name}\" trong học kỳ này.");
        }
    }
}
