using HoTroSinhVien.Common;
using HoTroSinhVien.Data;
using HoTroSinhVien.Entities;
using HoTroSinhVien.Dtos.Gpa;
using HoTroSinhVien.Dtos.Progress;
using HoTroSinhVien.Exceptions;
using HoTroSinhVien.Services.Grades;
using HoTroSinhVien.Services.Grades.Import;
using Microsoft.EntityFrameworkCore;

namespace HoTroSinhVien.Services.Programs;

public interface IProgramProgressService
{
    Task<List<StudentProgramOption>> GetProgramsAsync(string studentId, CancellationToken cancellationToken = default);
    Task<ProgressResponse> SelectProgramAsync(string studentId, int? programId, CancellationToken cancellationToken = default);
    Task<ProgressResponse> GetProgressAsync(string studentId, string? track, CancellationToken cancellationToken = default);
}

/// <summary>Sinh viên chọn chương trình đào tạo và xem tiến độ (bổ sung cho trang Điểm &amp; GPA, không thay thế).</summary>
public class ProgramProgressService : IProgramProgressService
{
    private readonly AppDbContext _db;
    private readonly IGpaService _gpa;
    private readonly ILogger<ProgramProgressService> _logger;

    public ProgramProgressService(AppDbContext db, IGpaService gpa, ILogger<ProgramProgressService> logger)
    {
        _db = db;
        _gpa = gpa;
        _logger = logger;
    }

    public async Task<List<StudentProgramOption>> GetProgramsAsync(string studentId, CancellationToken cancellationToken = default)
    {
        var major = CourseMajorMatcher.MajorOfStudent(studentId);
        var programs = await _db.TrainingPrograms.AsNoTracking()
            .OrderBy(p => p.Name)
            .Select(p => new { p.ProgramId, p.Name, p.Note })
            .ToListAsync(cancellationToken);

        return programs
            .Select(p => new StudentProgramOption(p.ProgramId, p.Name, p.Note,
                major is not null && CourseMajorMatcher.MajorOfProgram(p.Name, p.Note) == major))
            .OrderByDescending(p => p.Suggested).ThenBy(p => p.Name)
            .ToList();
    }

    public async Task<ProgressResponse> SelectProgramAsync(string studentId, int? programId, CancellationToken cancellationToken = default)
    {
        if (programId is { } id && !await _db.TrainingPrograms.AnyAsync(p => p.ProgramId == id, cancellationToken))
        {
            throw new NotFoundException("Chương trình đào tạo không còn tồn tại.");
        }

        var profile = await _db.StudentProfiles.FirstOrDefaultAsync(p => p.UserId == studentId, cancellationToken);
        if (profile is null)
        {
            // Giống trang Thông tin cá nhân: chưa có hồ sơ thì tạo, lớp/ngành/khóa suy ra từ mã SV
            var info = StudentAccountRules.TryParse(studentId);
            profile = new StudentProfile
            {
                UserId = studentId, ClassName = info?.ClassName, Major = info?.MajorName, Cohort = info?.Cohort
            };
            _db.StudentProfiles.Add(profile);
        }

        profile.ProgramId = programId;
        await _db.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("{UserId} chọn chương trình {ProgramId}", studentId, programId);
        return await GetProgressAsync(studentId, null, cancellationToken);
    }

    public async Task<ProgressResponse> GetProgressAsync(string studentId, string? track, CancellationToken cancellationToken = default)
    {
        var programId = await _db.StudentProfiles.AsNoTracking()
            .Where(p => p.UserId == studentId)
            .Select(p => p.ProgramId)
            .FirstOrDefaultAsync(cancellationToken);

        if (programId is null)
        {
            return new ProgressResponse(null, null, null, false, null, [], []);
        }

        var program = await _db.TrainingPrograms.AsNoTracking()
            .Where(p => p.ProgramId == programId)
            .Select(p => new { p.ProgramId, p.Name })
            .FirstAsync(cancellationToken);

        var plan = await _db.ProgramCourses.AsNoTracking()
            .Where(pc => pc.ProgramId == programId)
            .Select(pc => new ProgramProgressCalculator.PlanCourse(pc.CourseId, pc.Course.Code, pc.Course.Name, pc.Course.Credits,
                pc.SemesterNo, pc.Requirement, pc.GroupId, pc.Track, pc.SortOrder, pc.Course.CountsTowardGpa))
            .ToListAsync(cancellationToken);

        var groups = await _db.ElectiveGroups.AsNoTracking()
            .Where(g => g.ProgramId == programId)
            .Select(g => new ProgramProgressCalculator.PlanGroup(g.GroupId, g.SemesterNo, g.Title, g.GroupCode, g.CreditsRequired))
            .ToListAsync(cancellationToken);

        // Cùng nguồn với trang Điểm & GPA: lần học mới nhất, ưu tiên điểm Khảo thí
        var grades = (await _gpa.GetDashboardAsync(studentId, new GpaDashboardQuery(), cancellationToken)).Courses;

        return ProgramProgressCalculator.Compute(program.ProgramId, program.Name, plan, groups, grades, track);
    }
}
