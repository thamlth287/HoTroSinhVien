using HoTroSinhVien.Common;
using HoTroSinhVien.Data;
using HoTroSinhVien.Dtos;
using HoTroSinhVien.Dtos.Semesters;
using HoTroSinhVien.Entities;
using HoTroSinhVien.Exceptions;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace HoTroSinhVien.Services.Academic;

/// <summary>Quy tắc: tên học kỳ không trùng; hai học kỳ không được chồng ngày lên nhau (mỗi ngày học thuộc đúng một học kỳ</summary>
public class SemesterService : ISemesterService
{
    private readonly AppDbContext _db;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<SemesterService> _logger;

    public SemesterService(AppDbContext db, TimeProvider timeProvider, ILogger<SemesterService> logger)
    {
        _db = db;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public async Task<IReadOnlyList<SemesterResponse>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        var semesters = await _db.Semesters.AsNoTracking()
            .OrderByDescending(s => s.StartDate)
            .ToListAsync(cancellationToken);

        var today = Today();
        return semesters.Select(s => ToResponse(s, today)).ToList();
    }

    public async Task<SemesterResponse> GetAsync(int id, CancellationToken cancellationToken = default) =>
        ToResponse(await FindAsync(id, tracking: false, cancellationToken), Today());

    public async Task<SemesterResponse> GetCurrentAsync(CancellationToken cancellationToken = default)
    {
        var today = Today();
        var current = await _db.Semesters.AsNoTracking()
            .FirstOrDefaultAsync(s => s.StartDate <= today && s.EndDate >= today, cancellationToken)
            ?? throw new NotFoundException("Hôm nay không nằm trong học kỳ nào.");
        return ToResponse(current, today);
    }

    public async Task<SemesterResponse> CreateAsync(string actorId, SemesterRequest request, CancellationToken cancellationToken = default)
    {
        var semester = new Semester();
        await ApplyAsync(semester, request, cancellationToken);
        _db.Semesters.Add(semester);
        await SaveAsync(cancellationToken);

        _logger.LogInformation("Admin {ActorId} tạo học kỳ {SemesterId} {Name}", actorId, semester.SemesterId, semester.Name);
        return ToResponse(semester, Today());
    }

    public async Task<SemesterResponse> UpdateAsync(string actorId, int id, SemesterRequest request, CancellationToken cancellationToken = default)
    {
        var semester = await FindAsync(id, tracking: true, cancellationToken);
        await ApplyAsync(semester, request, cancellationToken);
        await SaveAsync(cancellationToken);

        _logger.LogInformation("Admin {ActorId} sửa học kỳ {SemesterId}", actorId, id);
        return ToResponse(semester, Today());
    }

    public async Task<MessageResponse> DeleteAsync(string actorId, int id, CancellationToken cancellationToken = default)
    {
        var semester = await FindAsync(id, tracking: true, cancellationToken);

        await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
        // Bản nháp TRỐNG được tạo sẵn khi sinh viên mở trang Lập lịch học: không phải dữ liệu, không được chặn xoá học kỳ.
        // Bản nháp có lớp / lịch cá nhân vẫn chặn như phương án đã lưu.
        await _db.SchedulePlans
            .Where(p => p.SemesterId == id && p.Source == PlanRules.Sources.Draft
                        && !p.Sections.Any() && !p.CustomCourses.Any())
            .ExecuteDeleteAsync(cancellationToken);
        _db.Semesters.Remove(semester);

        try
        {
            await _db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 547 })
        {
            // 547 = vi phạm khoá ngoại: học kỳ đã có lớp học phần / điểm tham chiếu (các bước sau)
            throw new ConflictException($"Học kỳ {semester.Name} đang có dữ liệu sử dụng (lớp học phần, điểm...), không xoá được.");
        }

        _logger.LogInformation("Admin {ActorId} xoá học kỳ {SemesterId} {Name}", actorId, id, semester.Name);
        return new MessageResponse($"Đã xoá học kỳ {semester.Name}.");
    }

    // Hàm dùng chung

    /// <summary>Gán dữ liệu từ request và kiểm tra trùng tên, chồng ngày với học kỳ KHÁC.</summary>
    private async Task ApplyAsync(Semester semester, SemesterRequest request, CancellationToken cancellationToken)
    {
        var name = request.Name.Trim();
        var start = request.StartDate!.Value;
        var end = request.EndDate!.Value;
        var id = semester.SemesterId; // 0 khi tạo mới

        if (await _db.Semesters.AnyAsync(s => s.SemesterId != id && s.Name == name, cancellationToken))
        {
            throw new ConflictException($"Đã có học kỳ {name} ({SemesterRules.DisplayNameOf(name)}).");
        }

        // Hai khoảng [a1, a2] và [b1, b2] chồng nhau khi a1 <= b2 VÀ b1 <= a2
        var overlap = await _db.Semesters.AsNoTracking()
            .Where(s => s.SemesterId != id && s.StartDate <= end && start <= s.EndDate)
            .Select(s => new { s.Name, s.StartDate, s.EndDate })
            .FirstOrDefaultAsync(cancellationToken);
        if (overlap is not null)
        {
            throw new ConflictException(
                $"Trùng thời gian với học kỳ {overlap.Name} ({overlap.StartDate:dd/MM/yyyy} - {overlap.EndDate:dd/MM/yyyy}).");
        }

        var now = _timeProvider.GetVietnamNow();
        semester.Name = name;
        semester.StartDate = start;
        semester.EndDate = end;
        semester.UpdatedAt = now;
        if (id == 0)
        {
            semester.CreatedAt = now;
        }
    }

    private async Task SaveAsync(CancellationToken cancellationToken)
    {
        try
        {
            await _db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            throw new ConflictException("Tên học kỳ đã tồn tại."); // 2 Admin tạo cùng lúc
        }
    }

    private async Task<Semester> FindAsync(int id, bool tracking, CancellationToken cancellationToken)
    {
        var query = tracking ? _db.Semesters : _db.Semesters.AsNoTracking();
        return await query.FirstOrDefaultAsync(s => s.SemesterId == id, cancellationToken)
               ?? throw new NotFoundException($"Không tìm thấy học kỳ có mã {id}.");
    }

    private DateOnly Today() => DateOnly.FromDateTime(_timeProvider.GetVietnamNow());

    private static SemesterResponse ToResponse(Semester s, DateOnly today)
    {
        var week = SemesterRules.WeekOf(s.StartDate, s.EndDate, today);
        return new SemesterResponse(s.SemesterId, s.Name, SemesterRules.DisplayNameOf(s.Name), s.StartDate, s.EndDate,
            SemesterRules.WeeksBetween(s.StartDate, s.EndDate), week is not null, week);
    }
}
