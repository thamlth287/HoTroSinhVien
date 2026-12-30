using System.Text.Json;
using HoTroSinhVien.Common;
using HoTroSinhVien.Data;
using HoTroSinhVien.Dtos;
using HoTroSinhVien.Dtos.Gpa;
using HoTroSinhVien.Dtos.Simulation;
using HoTroSinhVien.Entities;
using HoTroSinhVien.Exceptions;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace HoTroSinhVien.Services.Grades;

/// <summary>Bảng giả lập GPA của sinh viên đang đăng nhập.</summary>
public interface ISimulationService
{
    Task<SimulationInitResponse> InitializeAsync(string studentId, CancellationToken cancellationToken = default);
    Task<SimulationDashboardResponse> GetDashboardAsync(string studentId, GpaDashboardQuery query, CancellationToken cancellationToken = default);
    Task<SimulationCourseSavedResponse> CreateCourseAsync(string studentId, SaveSimulationCourseRequest request, CancellationToken cancellationToken = default);
    Task<SimulationCourseSavedResponse> UpdateCourseAsync(string studentId, long id, SaveSimulationCourseRequest request, CancellationToken cancellationToken = default);
    Task<MessageResponse> DeleteCourseAsync(string studentId, long id, string rowVersion, CancellationToken cancellationToken = default);
    Task<SimulationTargetResponse> SaveTargetAsync(string studentId, SaveSimulationTargetRequest request, CancellationToken cancellationToken = default);
    Task<SimulationDashboardResponse> PreviewAsync(string studentId, SimulationDraftRequest request, GpaDashboardQuery query, CancellationToken cancellationToken = default);
    Task<SimulationDashboardResponse> SaveDraftAsync(string studentId, SimulationDraftRequest request, CancellationToken cancellationToken = default);
    Task<SimulationDashboardResponse> ResetAsync(string studentId, SimulationResetRequest request, CancellationToken cancellationToken = default);
}

/// <summary>
/// Chuyển từ SimulationService / SimulationEditingService của bản GPA-Nhaphockma (18/11/2026):
/// bảng giả lập = bản sao bảng điểm thật để thử sửa điểm, thêm môn dự kiến, đặt GPA mục tiêu.
/// Khác bản gốc: lấy SV từ JWT (không nhận studentId), chấm điểm dùng chung GpaCalculator,
/// "Khôi phục" chép lại bảng điểm thật HIỆN TẠI (có cả điểm Khảo thí mới nhập).
/// </summary>
public class SimulationService : ISimulationService
{
    private const string NoPlanMessage = "Bạn chưa tạo bảng giả lập. Bấm \"Tạo bảng giả lập\" trước.";

    private readonly AppDbContext _db;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<SimulationService> _logger;

    private readonly CourseAttemptRules.Policy _policy;

    public SimulationService(AppDbContext db, TimeProvider timeProvider, ILogger<SimulationService> logger,
        IConfiguration? config = null)
    {
        _db = db;
        _timeProvider = timeProvider;
        _logger = logger;
        _policy = CourseAttemptRules.Read(config);
    }

    // ===== Tạo, khôi phục =====

    public async Task<SimulationInitResponse> InitializeAsync(string studentId, CancellationToken cancellationToken = default)
    {
        var existing = await _db.SimulationPlans.AsNoTracking()
            .Where(p => p.StudentId == studentId)
            .Select(p => new { p.SimulationPlanId, Count = p.Courses.Count })
            .FirstOrDefaultAsync(cancellationToken);
        if (existing is not null)
        {
            return new SimulationInitResponse("Bạn đã có bảng giả lập.", existing.SimulationPlanId, existing.Count, true);
        }

        var now = _timeProvider.GetVietnamNow();
        var plan = new SimulationPlan
        {
            StudentId = studentId,
            TargetGpa = SimulationRules.DefaultTargetGpa,
            CreatedAt = now,
            UpdatedAt = now
        };
        var copies = await CopyTranscriptAsync(studentId, now, cancellationToken);
        plan.Courses.AddRange(copies);
        plan.InitialSnapshotJson = Snapshot(copies, now);
        _db.SimulationPlans.Add(plan);

        try
        {
            await _db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            throw new ConflictException("Bảng giả lập vừa được tạo ở một tab khác. Tải lại trang.");
        }

        _logger.LogInformation("SV {StudentId} tạo bảng giả lập ({Count} môn)", studentId, copies.Count);
        return new SimulationInitResponse($"Đã tạo bảng giả lập từ {copies.Count} môn trong bảng điểm.",
            plan.SimulationPlanId, copies.Count, false);
    }

    public async Task<SimulationDashboardResponse> ResetAsync(string studentId, SimulationResetRequest request,
        CancellationToken cancellationToken = default)
    {
        if (!request.ConfirmReset)
        {
            throw new BusinessRuleException("Cần xác nhận trước khi khôi phục: mọi chỉnh sửa trong bảng giả lập sẽ mất.");
        }

        await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
        var plan = await PlanAsync(studentId, cancellationToken);
        CheckVersion(plan, plan.RowVersion, request.RowVersion);

        // Xoá trước rồi mới chép lại (giải phóng unique index theo môn nguồn)
        await _db.SimulationCourses.Where(c => c.SimulationPlanId == plan.SimulationPlanId)
            .ExecuteDeleteAsync(cancellationToken);

        var now = _timeProvider.GetVietnamNow();
        var copies = await CopyTranscriptAsync(studentId, now, cancellationToken);
        foreach (var copy in copies)
        {
            copy.SimulationPlanId = plan.SimulationPlanId;
        }

        _db.SimulationCourses.AddRange(copies);
        plan.InitialSnapshotJson = Snapshot(copies, now);
        Touch(plan, now);
        await SaveAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return await GetDashboardAsync(studentId, new GpaDashboardQuery(), cancellationToken);
    }

    /// <summary>Chép mọi môn trong bảng điểm thật (điểm Khảo thí nếu có, không thì điểm tự nhập).</summary>
    private async Task<List<SimulationCourse>> CopyTranscriptAsync(string studentId, DateTime now, CancellationToken cancellationToken)
    {
        var rows = await _db.StudentCourses.AsNoTracking()
            .Where(sc => sc.StudentId == studentId)
            .Select(sc => new
            {
                sc.StudentCourseId,
                sc.SemesterId,
                Code = sc.CourseId != null ? sc.Course!.Code : sc.CustomCode,
                Name = sc.CourseId != null ? sc.Course!.Name : sc.CustomName!,
                Credits = sc.CourseId != null ? sc.Course!.Credits : sc.CustomCredits,
                Counts = sc.CourseId != null ? sc.Course!.CountsTowardGpa : sc.CustomCountsTowardGpa!.Value,
                sc.ComponentScore1,
                sc.ComponentScore2,
                sc.FinalExamScore,
                sc.CourseScore,
                sc.SpecialGradeCode,
                sc.OfficialCourseScore,
                sc.OfficialLetterGrade,
                sc.OfficialResultCode,
                Official = sc.LastImportBatchId != null
            })
            .ToListAsync(cancellationToken);

        return rows.Select(r => new SimulationCourse
        {
            SourceStudentCourseId = r.StudentCourseId,
            SemesterId = r.SemesterId,
            CourseCode = r.Code,
            CourseName = r.Name,
            Credits = r.Credits is { } c ? (byte)c : null,
            ComponentScore1 = r.ComponentScore1,
            ComponentScore2 = r.ComponentScore2,
            FinalExamScore = r.FinalExamScore,
            CourseScore = r.Official ? r.OfficialCourseScore : r.CourseScore,
            LetterGrade = r.Official ? r.OfficialLetterGrade : null,
            ResultCode = r.OfficialResultCode ?? r.SpecialGradeCode,
            IncludeInGpa = r.Counts,
            CreatedAt = now,
            UpdatedAt = now
        }).ToList();
    }

    private static string Snapshot(IEnumerable<SimulationCourse> courses, DateTime copiedAt) =>
        JsonSerializer.Serialize(new
        {
            Version = 1,
            CopiedAt = copiedAt,
            Courses = courses.Select(c => new
            {
                c.SourceStudentCourseId, c.SemesterId, c.CourseCode, c.CourseName, c.Credits,
                c.ComponentScore1, c.ComponentScore2, c.FinalExamScore, c.CourseScore, c.LetterGrade, c.ResultCode, c.IncludeInGpa
            })
        });

    // ===== Xem =====

    public async Task<SimulationDashboardResponse> GetDashboardAsync(string studentId, GpaDashboardQuery query,
        CancellationToken cancellationToken = default)
    {
        var plan = await _db.SimulationPlans.AsNoTracking()
                       .FirstOrDefaultAsync(p => p.StudentId == studentId, cancellationToken)
                   ?? throw new NotFoundException(NoPlanMessage);
        var rows = await _db.SimulationCourses.AsNoTracking()
            .Where(c => c.SimulationPlanId == plan.SimulationPlanId)
            .ToListAsync(cancellationToken);
        return await BuildDashboardAsync(plan, rows, query, cancellationToken);
    }

    private async Task<SimulationDashboardResponse> BuildDashboardAsync(SimulationPlan plan, List<SimulationCourse> rows,
        GpaDashboardQuery query, CancellationToken cancellationToken)
    {
        var conversions = await _db.GradeConversions.AsNoTracking()
            .OrderByDescending(g => g.MinScore)
            .ToListAsync(cancellationToken);
        var semesters = await _db.Semesters.AsNoTracking()
            .ToDictionaryAsync(s => s.SemesterId, s => new { s.Name, s.StartDate }, cancellationToken);
        var locks = await LocksAsync(rows, cancellationToken);

        var all = CourseAttemptRules.Select(rows.Select(r =>
            {
                var semester = semesters[r.SemesterId];
                return new Attempt(r, semester.Name, semester.StartDate);
            }), _policy, r => GpaCalculator.Evaluate(Input(r.Row), conversions).Grade4)
            .Select(x =>
            {
                SemesterRules.TryParseName(x.Attempt.SemesterName, out var year, out var term);
                var outcome = GpaCalculator.Evaluate(Input(x.Attempt.Row), conversions);
                return (x.Attempt, x.Attempts, Year: year, Term: term, Outcome: outcome);
            })
            .OrderBy(x => x.Attempt.SemesterStart).ThenBy(x => x.Attempt.SemesterName).ThenBy(x => x.Attempt.CourseName)
            .ToList();

        bool InGpa((Attempt Attempt, int, string, byte, GpaCalculator.Outcome Outcome) x) =>
            x.Attempt.Row.IncludeInGpa && x.Attempt.Row.Credits > 0 && x.Outcome.CountsInGpa;

        // Mục tiêu tính trên TOÀN KHOÁ (không theo bộ lọc)
        var known = all.Where(InGpa).ToList();
        var knownCredits = known.Sum(x => (int)x.Attempt.Row.Credits!.Value);
        var weighted = known.Sum(x => x.Outcome.Grade4!.Value * x.Attempt.Row.Credits!.Value);
        var pendingCredits = all
            .Where(x => x.Attempt.Row.IncludeInGpa && x.Outcome.Status == GpaCalculator.Statuses.Pending)
            .Sum(x => (int)(x.Attempt.Row.Credits ?? 0));
        var reliable = all.All(x => x.Attempt.Row.Credits.HasValue && x.Outcome.Status != GpaCalculator.Statuses.Unmapped);
        decimal? required = reliable && pendingCredits > 0
            ? (plan.TargetGpa * (knownCredits + pendingCredits) - weighted) / pendingCredits
            : null;

        var response = new SimulationDashboardResponse
        {
            PlanId = plan.SimulationPlanId,
            TargetGpa = plan.TargetGpa,
            RowVersion = Convert.ToBase64String(plan.RowVersion),
            CopiedAt = CopiedAt(plan.InitialSnapshotJson),
            Goal = new SimulationGoal
            {
                TargetGpa = plan.TargetGpa,
                KnownCredits = knownCredits,
                PendingCredits = pendingCredits,
                KnownWeightedPoints = weighted,
                Courses = all.Select(x => new GoalCourse(x.Attempt.Row.SimulationCourseId,
                    x.Attempt.Row.SourceStudentCourseId, x.Attempt.Row.CourseCode, x.Attempt.Row.CourseName,
                    x.Attempt.Row.Credits, x.Outcome.Status, x.Outcome.Grade4, x.Attempt.Row.IncludeInGpa,
                    x.Attempt.SemesterName)).ToList(),
                PendingCourses = all
                    .Where(x =>
                        x.Attempt.Row.IncludeInGpa &&
                        x.Attempt.Row.Credits > 0 &&
                        x.Outcome.Status == GpaCalculator.Statuses.Pending)
                    .Select(x => new SimulationPendingCourse(
                        x.Attempt.Row.SimulationCourseId,
                        x.Attempt.Row.CourseName,
                        x.Attempt.Row.Credits!.Value))
                    .ToList(),
                Reliable = reliable,
                CurrentGpa = knownCredits == 0 ? null : Math.Round(weighted / knownCredits, 2, MidpointRounding.AwayFromZero),
                RequiredAverage = required is { } r ? Math.Max(0m, Math.Ceiling(r * 100) / 100) : null,
                Achievable = required is { } need ? need <= 4m : null,
                AlreadyMet = reliable && knownCredits > 0 && weighted / knownCredits >= plan.TargetGpa,
                GradeScales = conversions.OrderByDescending(g => g.GradePoint)
                    .Select(g => new GradeScaleItem(g.LetterGrade, g.GradePoint, g.IsPassed, g.MinScore)).ToList()
            }
        };
        response.Summary.AttemptPolicy = _policy.ToString();
        response.Summary.AcademicYear = query.AcademicYear;
        response.Summary.TermNo = query.TermNo;

        var gpaCourses = new List<(decimal Grade4, int Credits)>();
        foreach (var x in all)
        {
            if ((!string.IsNullOrWhiteSpace(query.AcademicYear) && x.Year != query.AcademicYear)
                || (query.TermNo is { } term && x.Term != term))
            {
                continue;
            }

            var row = x.Attempt.Row;
            var credits = row.Credits ?? 0;
            response.Summary.RegisteredCredits += credits;
            if (row.Credits is null)
            {
                response.Summary.MissingCreditCourses++;
            }

            if (x.Outcome.IsPassed)
            {
                response.Summary.EarnedCredits += credits;
            }
            else if (x.Outcome.IsDebt)
            {
                response.Summary.DebtCredits += credits;
            }

            if (InGpa(x))
            {
                gpaCourses.Add((x.Outcome.Grade4!.Value, credits));
            }

            response.Courses.Add(new SimulationCourseResult
            {
                SimulationCourseId = row.SimulationCourseId,
                SourceStudentCourseId = row.SourceStudentCourseId,
                CourseCode = row.CourseCode,
                CourseName = row.CourseName,
                Credits = row.Credits,
                SemesterId = row.SemesterId,
                AcademicYear = x.Year,
                TermNo = x.Term,
                TP1 = row.ComponentScore1,
                TP2 = row.ComponentScore2,
                ComponentScore = ComponentScore(row.ComponentScore1, row.ComponentScore2),
                FinalExam = row.FinalExamScore,
                CourseScore = x.Outcome.CourseScore,
                LetterGrade = x.Outcome.LetterGrade,
                Grade4 = x.Outcome.Grade4,
                Status = x.Outcome.Status,
                ResultCode = row.ResultCode,
                IncludeInGpa = row.IncludeInGpa,
                Attempts = x.Attempts,
                RowVersion = row.RowVersion.Length == 0 ? string.Empty : Convert.ToBase64String(row.RowVersion),
                FromTranscript = locks.ContainsKey(row.SimulationCourseId),
                Locked = locks.GetValueOrDefault(row.SimulationCourseId)?.All ?? false,
                LockedTP1 = locks.GetValueOrDefault(row.SimulationCourseId)?.Tp1 ?? false,
                LockedTP2 = locks.GetValueOrDefault(row.SimulationCourseId)?.Tp2 ?? false
            });
        }

        response.Summary.TotalCourses = response.Courses.Count;
        response.Summary.GpaCredits = gpaCourses.Sum(c => c.Credits);
        response.Summary.Gpa4 = GpaCalculator.Average(gpaCourses);
        return response;
    }

    private static DateTime? CopiedAt(string? snapshot)
    {
        if (string.IsNullOrWhiteSpace(snapshot))
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(snapshot);
            return document.RootElement.TryGetProperty("CopiedAt", out var value) && value.TryGetDateTime(out var at) ? at : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    // ===== Sửa từng môn =====

    public async Task<SimulationCourseSavedResponse> CreateCourseAsync(string studentId, SaveSimulationCourseRequest request,
        CancellationToken cancellationToken = default)
    {
        var plan = await PlanAsync(studentId, cancellationToken);
        var count = await _db.SimulationCourses.CountAsync(c => c.SimulationPlanId == plan.SimulationPlanId, cancellationToken);
        if (count >= SimulationRules.MaxCourses)
        {
            throw new BusinessRuleException($"Bảng giả lập tối đa {SimulationRules.MaxCourses} môn.");
        }

        var now = _timeProvider.GetVietnamNow();
        var row = new SimulationCourse { SimulationPlanId = plan.SimulationPlanId, CreatedAt = now };
        await ApplyAsync(row, request, now, cancellationToken);
        await CheckDuplicateAsync(row, cancellationToken);

        _db.SimulationCourses.Add(row);
        Touch(plan, now);
        await SaveAsync(cancellationToken);

        return new SimulationCourseSavedResponse("Đã thêm môn vào bảng giả lập.", row.SimulationCourseId,
            Convert.ToBase64String(row.RowVersion));
    }

    public async Task<SimulationCourseSavedResponse> UpdateCourseAsync(string studentId, long id, SaveSimulationCourseRequest request,
        CancellationToken cancellationToken = default)
    {
        var row = await RowAsync(studentId, id, cancellationToken);
        CheckVersion(row, row.RowVersion, request.RowVersion);
        EnsureEditable(row, request, (await LocksAsync([row], cancellationToken)).GetValueOrDefault(row.SimulationCourseId));

        var now = _timeProvider.GetVietnamNow();
        await ApplyAsync(row, request, now, cancellationToken);
        await CheckDuplicateAsync(row, cancellationToken);
        Touch(row.Plan, now);
        await SaveAsync(cancellationToken);

        return new SimulationCourseSavedResponse("Đã lưu môn trong bảng giả lập.", row.SimulationCourseId,
            Convert.ToBase64String(row.RowVersion));
    }

    public async Task<MessageResponse> DeleteCourseAsync(string studentId, long id, string rowVersion,
        CancellationToken cancellationToken = default)
    {
        var row = await RowAsync(studentId, id, cancellationToken);
        CheckVersion(row, row.RowVersion, rowVersion);
        if ((await LocksAsync([row], cancellationToken)).ContainsKey(row.SimulationCourseId))
        {
            throw new BusinessRuleException(TranscriptDeleteMessage);
        }

        Touch(row.Plan, _timeProvider.GetVietnamNow());
        _db.SimulationCourses.Remove(row);
        await SaveAsync(cancellationToken);

        return new MessageResponse("Đã xoá môn khỏi bảng giả lập.");
    }

    public async Task<SimulationTargetResponse> SaveTargetAsync(string studentId, SaveSimulationTargetRequest request,
        CancellationToken cancellationToken = default)
    {
        var plan = await PlanAsync(studentId, cancellationToken);
        CheckVersion(plan, plan.RowVersion, request.RowVersion);

        plan.TargetGpa = Math.Round(request.TargetGpa, 2, MidpointRounding.AwayFromZero);
        Touch(plan, _timeProvider.GetVietnamNow());
        await SaveAsync(cancellationToken);

        return new SimulationTargetResponse("Đã lưu GPA mục tiêu.", plan.TargetGpa, Convert.ToBase64String(plan.RowVersion));
    }

    // ===== Bản nháp: xem trước rồi mới lưu =====

    public async Task<SimulationDashboardResponse> PreviewAsync(string studentId, SimulationDraftRequest request,
        GpaDashboardQuery query, CancellationToken cancellationToken = default)
    {
        var plan = await PlanAsync(studentId, cancellationToken);
        CheckVersion(plan, plan.RowVersion, request.RowVersion);

        var rows = await DraftRowsAsync(plan, request, cancellationToken);
        return await BuildDashboardAsync(plan, rows, query, cancellationToken);   // không lưu gì
    }

    public async Task<SimulationDashboardResponse> SaveDraftAsync(string studentId, SimulationDraftRequest request,
        CancellationToken cancellationToken = default)
    {
        await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
        var plan = await PlanAsync(studentId, cancellationToken);
        CheckVersion(plan, plan.RowVersion, request.RowVersion);

        // Kiểm tra toàn bộ thay đổi trước khi ghi
        var desired = (await DraftRowsAsync(plan, request, cancellationToken)).ToDictionary(r => r.SimulationCourseId);
        var stored = await _db.SimulationCourses
            .Where(c => c.SimulationPlanId == plan.SimulationPlanId)
            .ToDictionaryAsync(c => c.SimulationCourseId, cancellationToken);

        var now = _timeProvider.GetVietnamNow();
        foreach (var change in request.Changes)
        {
            if (change.Delete)
            {
                _db.SimulationCourses.Remove(stored[change.Id]);
                continue;
            }

            var want = desired[change.Id];
            var row = change.Id < 0
                ? new SimulationCourse { SimulationPlanId = plan.SimulationPlanId, CreatedAt = now }
                : stored[change.Id];
            if (change.Id < 0)
            {
                _db.SimulationCourses.Add(row);
            }

            row.CourseCode = want.CourseCode;
            row.CourseName = want.CourseName;
            row.Credits = want.Credits;
            row.SemesterId = want.SemesterId;
            row.ComponentScore1 = want.ComponentScore1;
            row.ComponentScore2 = want.ComponentScore2;
            row.FinalExamScore = want.FinalExamScore;
            row.CourseScore = want.CourseScore;
            row.LetterGrade = want.LetterGrade;
            row.ResultCode = want.ResultCode;
            row.IncludeInGpa = want.IncludeInGpa;
            row.UpdatedAt = now;
        }

        if (request.Changes.Count > 0)
        {
            Touch(plan, now);
            await SaveAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return await GetDashboardAsync(studentId, new GpaDashboardQuery(), cancellationToken);
    }

    /// <summary>Áp các thay đổi lên bản sao trong bộ nhớ (chưa lưu) và kiểm tra hợp lệ.</summary>
    private async Task<List<SimulationCourse>> DraftRowsAsync(SimulationPlan plan, SimulationDraftRequest request,
        CancellationToken cancellationToken)
    {
        if (request.Changes.Any(c => c.Id == 0) || request.Changes.Select(c => c.Id).Distinct().Count() != request.Changes.Count)
        {
            throw new BusinessRuleException("Danh sách thay đổi bị trùng hoặc thiếu mã môn.");
        }

        var rows = await _db.SimulationCourses.AsNoTracking()
            .Where(c => c.SimulationPlanId == plan.SimulationPlanId)
            .ToListAsync(cancellationToken);
        var locks = await LocksAsync(rows, cancellationToken);
        var now = _timeProvider.GetVietnamNow();

        foreach (var change in request.Changes)
        {
            var row = rows.FirstOrDefault(r => r.SimulationCourseId == change.Id);
            if (change.Id > 0 && row is null)
            {
                throw new NotFoundException("Không tìm thấy môn trong bảng giả lập của bạn.");
            }

            if (change.Delete)
            {
                if (row is null)
                {
                    throw new BusinessRuleException("Không xoá được môn chưa lưu.");
                }

                if (locks.ContainsKey(row.SimulationCourseId))
                {
                    throw new BusinessRuleException($"\"{row.CourseName}\": {TranscriptDeleteMessage}");
                }

                rows.Remove(row);
                continue;
            }

            if (change.Course is null)
            {
                throw new BusinessRuleException("Thiếu thông tin môn học.");
            }

            var errors = new List<System.ComponentModel.DataAnnotations.ValidationResult>();
            if (!System.ComponentModel.DataAnnotations.Validator.TryValidateObject(change.Course,
                    new System.ComponentModel.DataAnnotations.ValidationContext(change.Course), errors, true))
            {
                throw new BusinessRuleException(string.Join(" ", errors.Select(e => e.ErrorMessage)));
            }

            if (row is null)
            {
                row = new SimulationCourse { SimulationCourseId = change.Id, SimulationPlanId = plan.SimulationPlanId, CreatedAt = now };
                rows.Add(row);
            }
            else
            {
                EnsureEditable(row, change.Course, locks.GetValueOrDefault(row.SimulationCourseId));
            }

            await ApplyAsync(row, change.Course, now, cancellationToken);
        }

        if (rows.Count > SimulationRules.MaxCourses)
        {
            throw new BusinessRuleException($"Bảng giả lập tối đa {SimulationRules.MaxCourses} môn.");
        }

        var changed = request.Changes.Where(c => !c.Delete).Select(c => c.Id).ToHashSet();
        var duplicate = rows
            .Where(r => GpaCalculator.NormalizeCode(r.ResultCode) != GpaCalculator.WaitingCode)
            .GroupBy(r => (r.SemesterId, Name: CourseAttemptRules.NameKey(r.CourseName)))
            .FirstOrDefault(g => g.Count() > 1 && g.Any(r => changed.Contains(r.SimulationCourseId)));
        if (duplicate is not null)
        {
            throw new ConflictException($"Môn \"{duplicate.First().CourseName}\" đã có trong học kỳ này.");
        }

        return rows;
    }

    // ===== Hàm dùng chung =====

    private const string TranscriptDeleteMessage =
        "Môn này lấy từ bảng điểm thật nên không xoá được trong bảng giả lập.";

    /// <summary>Khoá của một môn chép từ bảng điểm thật. All: đã có kết quả, khoá cả dòng.</summary>
    private sealed record TranscriptLock(bool All, bool Tp1, bool Tp2);

    /// <summary>
    /// Môn giả lập chép từ bảng điểm thật -> khoá theo điểm THẬT hiện tại (không theo bản chép, để SV vẫn thử được
    /// điểm thi của môn đang học sau khi đã lưu): đã có kết quả thì khoá cả dòng; đang học thì khoá TP1 / TP2 đã có.
    /// Môn thật đã bị xoá khỏi bảng điểm (SourceStudentCourseId = null) coi như môn dự kiến.
    /// </summary>
    private async Task<Dictionary<long, TranscriptLock>> LocksAsync(IReadOnlyCollection<SimulationCourse> rows,
        CancellationToken cancellationToken)
    {
        var sourceIds = rows.Where(r => r.SourceStudentCourseId != null).Select(r => r.SourceStudentCourseId!.Value).Distinct().ToList();
        if (sourceIds.Count == 0)
        {
            return [];
        }

        var sources = await _db.StudentCourses.AsNoTracking()
            .Where(sc => sourceIds.Contains(sc.StudentCourseId))
            .Select(sc => new
            {
                sc.StudentCourseId,
                Done = sc.FinalExamScore != null || sc.CourseScore != null || sc.SpecialGradeCode != null
                       || sc.OfficialCourseScore != null || sc.OfficialLetterGrade != null || sc.OfficialResultCode != null,
                Tp1 = sc.ComponentScore1 != null,
                Tp2 = sc.ComponentScore2 != null
            })
            .ToDictionaryAsync(x => x.StudentCourseId, cancellationToken);

        var locks = new Dictionary<long, TranscriptLock>();
        foreach (var row in rows)
        {
            if (row.SourceStudentCourseId is { } sourceId && sources.TryGetValue(sourceId, out var source))
            {
                locks[row.SimulationCourseId] = new TranscriptLock(source.Done, source.Done || source.Tp1, source.Done || source.Tp2);
            }
        }

        return locks;
    }

    /// <summary>Không cho sửa điểm thật trong bảng giả lập (bảng điểm thật do quản trị viên nhập).</summary>
    private static void EnsureEditable(SimulationCourse row, SaveSimulationCourseRequest request, TranscriptLock? locked)
    {
        if (locked is null)
        {
            return;
        }

        if (locked.All)
        {
            throw new BusinessRuleException($"\"{row.CourseName}\" đã có điểm thật nên không sửa được trong bảng giả lập.");
        }

        var name = string.Join(' ', request.CourseName.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        if (!string.Equals(name, row.CourseName, StringComparison.Ordinal) || request.Credits != row.Credits
            || request.SemesterId != row.SemesterId || request.IncludeInGpa != row.IncludeInGpa)
        {
            throw new BusinessRuleException($"\"{row.CourseName}\" lấy từ bảng điểm thật: không đổi tên, tín chỉ, học kỳ được.");
        }

        if ((locked.Tp1 && request.ComponentScore1 != row.ComponentScore1) || (locked.Tp2 && request.ComponentScore2 != row.ComponentScore2))
        {
            throw new BusinessRuleException($"\"{row.CourseName}\": điểm thành phần đã có là điểm thật, không sửa được. Chỉ thử được điểm còn trống.");
        }
    }

    /// <summary>Kiểm tra và ghi dữ liệu SV nhập vào một môn giả lập; điểm học phần do máy chủ tính.</summary>
    private async Task ApplyAsync(SimulationCourse row, SaveSimulationCourseRequest request, DateTime now,
        CancellationToken cancellationToken)
    {
        var name = string.Join(' ', request.CourseName.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        if (name.Length == 0)
        {
            throw new BusinessRuleException("Vui lòng nhập tên môn.");
        }

        if (!await _db.Semesters.AnyAsync(s => s.SemesterId == request.SemesterId, cancellationToken))
        {
            throw new BusinessRuleException("Học kỳ không tồn tại.");
        }

        var code = GpaCalculator.NormalizeCode(request.ResultCode);
        if (code == GpaCalculator.WaitingCode)
        {
            throw new BusinessRuleException("Bảng giả lập không nhận mã V. Nhập điểm dự kiến của lần thi bù.");
        }

        if (code.Length > 0 && !GpaCalculator.IsDebtCode(code) && !GpaCalculator.IsFailCode(code))
        {
            throw new BusinessRuleException("Mã kết quả chỉ nhận N25, N100…, TKD, TDK, K, DC.");
        }

        row.CourseName = name;
        row.CourseCode = string.IsNullOrWhiteSpace(request.CourseCode) ? row.CourseCode : request.CourseCode.Trim().ToUpperInvariant();
        row.Credits = request.Credits;
        row.SemesterId = request.SemesterId;
        // Môn GDTC / GDQP không tính GPA dù SV chọn
        row.IncludeInGpa = request.IncludeInGpa && !GradeRules.LooksNonGpa(name);
        row.ComponentScore1 = request.ComponentScore1;
        row.ComponentScore2 = request.ComponentScore2;
        row.FinalExamScore = code.Length > 0 ? null : request.FinalExamScore;
        row.ResultCode = code.Length > 0 ? code : null;
        // SV sửa tay -> chấm lại theo điểm thành phần (bỏ điểm chữ Khảo thí của bản chép)
        row.LetterGrade = null;
        row.CourseScore = code.Length > 0 ? null : CourseScore(request.ComponentScore1, request.ComponentScore2, row.FinalExamScore);
        row.UpdatedAt = now;
    }

    private async Task CheckDuplicateAsync(SimulationCourse row, CancellationToken cancellationToken)
    {
        var names = await _db.SimulationCourses.AsNoTracking()
            .Where(c => c.SimulationPlanId == row.SimulationPlanId
                        && c.SimulationCourseId != row.SimulationCourseId
                        && c.SemesterId == row.SemesterId
                        && (c.ResultCode == null || c.ResultCode != GpaCalculator.WaitingCode))
            .Select(c => c.CourseName)
            .ToListAsync(cancellationToken);

        var key = CourseAttemptRules.NameKey(row.CourseName);
        if (names.Any(n => CourseAttemptRules.NameKey(n) == key))
        {
            throw new ConflictException("Môn này đã có trong học kỳ. Hãy sửa dòng đang có.");
        }
    }

    private async Task<SimulationPlan> PlanAsync(string studentId, CancellationToken cancellationToken) =>
        await _db.SimulationPlans.FirstOrDefaultAsync(p => p.StudentId == studentId, cancellationToken)
        ?? throw new NotFoundException(NoPlanMessage);

    /// <summary>Chỉ tìm trong bảng giả lập của chính SV: môn của người khác coi như không tồn tại (404).</summary>
    private async Task<SimulationCourse> RowAsync(string studentId, long id, CancellationToken cancellationToken) =>
        await _db.SimulationCourses.Include(c => c.Plan)
            .FirstOrDefaultAsync(c => c.SimulationCourseId == id && c.Plan.StudentId == studentId, cancellationToken)
        ?? throw new NotFoundException("Không tìm thấy môn trong bảng giả lập của bạn.");

    /// <summary>So phiên bản SV đang xem với bản trong CSDL: khác nhau = đã sửa ở tab khác.</summary>
    private void CheckVersion(object entity, byte[] current, string? version)
    {
        byte[] input;
        try
        {
            // rowVersion gửi trên URL (DELETE ...?rowVersion=) chưa mã hoá thì "+" bị đọc thành dấu cách.
            // Base64 không bao giờ có dấu cách nên đổi lại "+" là an toàn.
            input = Convert.FromBase64String((version ?? string.Empty).Replace(' ', '+'));
        }
        catch (FormatException)
        {
            input = [];
        }

        if (input.Length != 8 || !current.SequenceEqual(input))
        {
            throw new ConflictException("Bảng giả lập đã thay đổi (có thể ở tab khác). Tải lại trang rồi thử lại.");
        }

        // EF kiểm tra lần nữa khi ghi (2 yêu cầu cùng lúc)
        _db.Entry(entity).Property("RowVersion").OriginalValue = input;
    }

    /// <summary>
    /// Đánh dấu bảng giả lập vừa đổi để rowversion của bảng tăng (kể cả khi chỉ đổi môn, hoặc cùng một giây):
    /// tab khác đang giữ phiên bản cũ sẽ bị chặn lưu đè.
    /// </summary>
    private void Touch(SimulationPlan plan, DateTime now)
    {
        plan.UpdatedAt = now;
        _db.Entry(plan).Property(p => p.UpdatedAt).IsModified = true;
    }

    private async Task SaveAsync(CancellationToken cancellationToken)
    {
        try
        {
            await _db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ConflictException("Bảng giả lập đã thay đổi (có thể ở tab khác). Tải lại trang rồi thử lại.");
        }
    }

    private static GpaCalculator.GradeInput Input(SimulationCourse row) => row.LetterGrade is not null
        // Bản chép có điểm chữ Khảo thí: quy đổi theo điểm chữ
        ? new GpaCalculator.GradeInput(null, row.FinalExamScore, null, row.CourseScore, row.LetterGrade, row.ResultCode, true)
        : new GpaCalculator.GradeInput(row.CourseScore, row.FinalExamScore, row.ResultCode);

    private static decimal? ComponentScore(decimal? tp1, decimal? tp2) =>
        tp1 is { } a && tp2 is { } b
            ? Math.Round(a * GradeRules.Component1Weight + b * GradeRules.Component2Weight, 1, MidpointRounding.AwayFromZero)
            : null;

    private static decimal? CourseScore(decimal? tp1, decimal? tp2, decimal? exam) =>
        ComponentScore(tp1, tp2) is { } component && exam is { } e
            ? Math.Round(component * GradeRules.ComponentWeight + e * GradeRules.FinalExamWeight, 1, MidpointRounding.AwayFromZero)
            : null;

    /// <summary>Một môn giả lập kèm thông tin học kỳ để chọn lần học mới nhất.</summary>
    private sealed record Attempt(SimulationCourse Row, string SemesterName, DateOnly SemesterStart) : CourseAttemptRules.IAttempt
    {
        public string CourseName => Row.CourseName;
        public string? CourseCode => Row.CourseCode;
        public DateTime UpdatedAt => Row.UpdatedAt;
        public long Id => Row.SimulationCourseId;
        public string Code => GpaCalculator.NormalizeCode(Row.ResultCode);
    }
}
