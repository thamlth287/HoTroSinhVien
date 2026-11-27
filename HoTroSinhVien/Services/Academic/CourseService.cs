using HoTroSinhVien.Common;
using HoTroSinhVien.Data;
using HoTroSinhVien.Dtos;
using HoTroSinhVien.Dtos.Courses;
using HoTroSinhVien.Entities;
using HoTroSinhVien.Exceptions;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace HoTroSinhVien.Services.Academic;

/// <summary>Quy tắc: mã học phần không trùng (không phân biệt hoa thường, luôn lưu in hoa).
/// Mã có thể để trống khi chưa biết; khi đó tên không được trùng với môn chưa mã khác.
/// Mã đã có thì chỉ sửa được, không xoá về trống.</summary>
public class CourseService : ICourseService
{
    private readonly AppDbContext _db;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<CourseService> _logger;

    public CourseService(AppDbContext db, TimeProvider timeProvider, ILogger<CourseService> logger)
    {
        _db = db;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public async Task<PagedResponse<CourseResponse>> GetPageAsync(CourseListQuery query, CancellationToken cancellationToken = default)
    {
        var courses = _db.Courses.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            // LIKE có tham số -> không bị SQL injection; collation CI -> không phân biệt hoa thường
            var keyword = query.Search.Trim();
            courses = courses.Where(c => (c.Code != null && c.Code.Contains(keyword)) || c.Name.Contains(keyword));
        }

        if (query.MissingCode is { } missing)
        {
            courses = missing ? courses.Where(c => c.Code == null) : courses.Where(c => c.Code != null);
        }

        if (query.CountsTowardGpa is { } gpa)
        {
            courses = courses.Where(c => c.CountsTowardGpa == gpa);
        }

        var totalCount = await courses.CountAsync(cancellationToken);
        var items = await courses
            .OrderBy(c => c.Code == null)   // môn chưa có mã xếp cuối
            .ThenBy(c => c.Code)
            .ThenBy(c => c.Name)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(c => new CourseResponse(c.CourseId, c.Code, c.Name, c.Credits, c.CountsTowardGpa))
            .ToListAsync(cancellationToken);

        return new PagedResponse<CourseResponse>(items, query.Page, query.PageSize, totalCount);
    }

    public async Task<CourseResponse> GetAsync(int id, CancellationToken cancellationToken = default) =>
        ToResponse(await FindAsync(id, tracking: false, cancellationToken));

    public async Task<CourseResponse> CreateAsync(string actorId, CourseRequest request, CancellationToken cancellationToken = default)
    {
        var course = new Course();
        await ApplyAsync(course, request, cancellationToken);
        _db.Courses.Add(course);
        await SaveAsync(course.Code, cancellationToken);

        _logger.LogInformation("Admin {ActorId} tạo môn học {CourseId} {Code}", actorId, course.CourseId, course.Code ?? "(chưa mã)");
        return ToResponse(course);
    }

    public async Task<CourseResponse> UpdateAsync(string actorId, int id, CourseRequest request, CancellationToken cancellationToken = default)
    {
        var course = await FindAsync(id, tracking: true, cancellationToken);
        await ApplyAsync(course, request, cancellationToken);
        await SaveAsync(course.Code, cancellationToken);

        _logger.LogInformation("Admin {ActorId} sửa môn học {CourseId}", actorId, id);
        return ToResponse(course);
    }

    public async Task<MessageResponse> DeleteAsync(string actorId, int id, CancellationToken cancellationToken = default)
    {
        var course = await FindAsync(id, tracking: true, cancellationToken);
        _db.Courses.Remove(course);

        try
        {
            await _db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 547 })
        {
            // 547 = vi phạm khoá ngoại: môn đã có lớp học phần / điểm / thuộc chương trình đào tạo
            var programs = await _db.ProgramCourses.AsNoTracking()
                .Where(pc => pc.CourseId == id)
                .Select(pc => pc.Program.Name)
                .Distinct()
                .Take(3)
                .ToListAsync(cancellationToken);
            throw new ConflictException(programs.Count > 0
                ? $"Môn {Label(course)} đang thuộc chương trình đào tạo {string.Join(", ", programs)}, không xoá được."
                : $"Môn {Label(course)} đang có dữ liệu sử dụng (lớp học phần, điểm...), không xoá được.");
        }

        _logger.LogInformation("Admin {ActorId} xoá môn học {CourseId} {Code}", actorId, id, course.Code ?? "(chưa mã)");
        return new MessageResponse($"Đã xoá môn {Label(course)}.");
    }

    // Hàm dùng chung

    private async Task ApplyAsync(Course course, CourseRequest request, CancellationToken cancellationToken)
    {
        var code = string.IsNullOrWhiteSpace(request.Code) ? null : CourseRules.NormalizeCode(request.Code);
        var name = CourseRules.NormalizeName(request.Name);
        var id = course.CourseId; // 0 khi tạo mới

        if (code is null && course.Code is not null)
        {
            // Mã đã dùng để ghép lớp học phần, QLĐT, bảng điểm -> không cho xoá về trống
            throw new BusinessRuleException($"Môn đã có mã {course.Code}, không xoá mã được. Nếu mã sai, hãy sửa thành mã đúng.");
        }

        if (code is not null)
        {
            var duplicate = await _db.Courses.AsNoTracking()
                .Where(c => c.CourseId != id && c.Code == code)
                .Select(c => c.Name)
                .FirstOrDefaultAsync(cancellationToken);
            if (duplicate is not null)
            {
                throw new ConflictException($"Mã học phần {code} đã có ({duplicate}).");
            }
        }
        else
        {
            // Môn chưa mã chỉ phân biệt được bằng tên -> không cho hai môn chưa mã trùng tên
            var key = CourseRules.NameKey(name);
            var uncodedNames = await _db.Courses.AsNoTracking()
                .Where(c => c.CourseId != id && c.Code == null)
                .Select(c => c.Name)
                .ToListAsync(cancellationToken);
            if (uncodedNames.Any(n => CourseRules.NameKey(n) == key))
            {
                throw new ConflictException($"Đã có môn \"{name}\" chưa có mã. Hãy sửa môn đó thay vì thêm môn mới.");
            }
        }

        var now = _timeProvider.GetVietnamNow();
        course.Code = code;
        course.Name = name;
        course.Credits = request.Credits is { } credits ? (byte)credits : null;
        course.CountsTowardGpa = request.CountsTowardGpa;
        course.UpdatedAt = now;
        if (id == 0)
        {
            course.CreatedAt = now;
        }
    }

    private async Task SaveAsync(string? code, CancellationToken cancellationToken)
    {
        try
        {
            await _db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            throw new ConflictException($"Mã học phần {code} đã tồn tại."); // 2 Admin tạo cùng lúc
        }
    }

    private async Task<Course> FindAsync(int id, bool tracking, CancellationToken cancellationToken)
    {
        var query = tracking ? _db.Courses : _db.Courses.AsNoTracking();
        return await query.FirstOrDefaultAsync(c => c.CourseId == id, cancellationToken)
               ?? throw new NotFoundException($"Không tìm thấy môn học có mã {id}.");
    }

    /// <summary>"MÃ - Tên", hoặc chỉ tên khi chưa có mã.</summary>
    private static string Label(Course c) => c.Code is null ? c.Name : $"{c.Code} - {c.Name}";

    private static CourseResponse ToResponse(Course c) =>
        new(c.CourseId, c.Code, c.Name, c.Credits, c.CountsTowardGpa);
}
