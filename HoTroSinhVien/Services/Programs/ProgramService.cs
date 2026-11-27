using HoTroSinhVien.Common;
using HoTroSinhVien.Data;
using HoTroSinhVien.Dtos;
using HoTroSinhVien.Dtos.Programs;
using HoTroSinhVien.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace HoTroSinhVien.Services.Programs;

public interface IProgramService
{
    Task<List<ProgramListItem>> GetListAsync(CancellationToken cancellationToken = default);

    Task<ProgramDetailResponse> GetAsync(int id, CancellationToken cancellationToken = default);

    Task<MessageResponse> DeleteAsync(string actorId, int id, CancellationToken cancellationToken = default);

    Task<ElectiveGroupItem> UpdateGroupAsync(string actorId, int groupId, UpdateElectiveGroupRequest request, CancellationToken cancellationToken = default);
}

/// <summary>Xem, xoá chương trình đào tạo; sửa nhóm tự chọn. Thêm/bớt môn: sửa file kế hoạch rồi nhập lại.</summary>
public class ProgramService : IProgramService
{
    private readonly AppDbContext _db;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<ProgramService> _logger;

    public ProgramService(AppDbContext db, TimeProvider timeProvider, ILogger<ProgramService> logger)
    {
        _db = db;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public Task<List<ProgramListItem>> GetListAsync(CancellationToken cancellationToken = default) =>
        _db.TrainingPrograms.AsNoTracking()
            .OrderBy(p => p.Name)
            .Select(p => new ProgramListItem(p.ProgramId, p.Name, p.Note, p.Courses.Count, p.ElectiveGroups.Count, p.UpdatedAt))
            .ToListAsync(cancellationToken);

    public async Task<ProgramDetailResponse> GetAsync(int id, CancellationToken cancellationToken = default)
    {
        var program = await _db.TrainingPrograms.AsNoTracking()
                          .Include(p => p.ElectiveGroups)
                          .Include(p => p.Courses).ThenInclude(pc => pc.Course)
                          .AsSplitQuery()
                          .FirstOrDefaultAsync(p => p.ProgramId == id, cancellationToken)
                      ?? throw new NotFoundException($"Không tìm thấy chương trình đào tạo có mã {id}.");

        static ProgramCourseItem Item(Entities.ProgramCourse pc) =>
            new(pc.CourseId, pc.Course.Code, pc.Course.Name, pc.Course.Credits, pc.Track);

        var semesters = program.Courses.Select(c => c.SemesterNo)
            .Concat(program.ElectiveGroups.Select(g => g.SemesterNo))
            .Distinct().Order()
            .Select(no =>
            {
                var required = program.Courses.Where(c => c.SemesterNo == no && c.GroupId == null).OrderBy(c => c.SortOrder).ToList();
                var groups = program.ElectiveGroups.Where(g => g.SemesterNo == no).OrderBy(g => g.GroupId)
                    .Select(g => new ElectiveGroupItem(g.GroupId, g.Title, g.GroupCode, g.CreditsRequired, g.Note,
                        program.Courses.Where(c => c.GroupId == g.GroupId).OrderBy(c => c.SortOrder).Select(Item).ToList()))
                    .ToList();
                var credits = required.Where(c => c.Track is null or ProgramRules.Tracks.Thesis).Sum(c => c.Course.Credits ?? 0)
                              + groups.Sum(g => g.CreditsRequired);
                return new ProgramSemesterItem(no, credits, required.Select(Item).ToList(), groups);
            })
            .ToList();

        return new ProgramDetailResponse(program.ProgramId, program.Name, program.Note,
            semesters.Sum(s => s.Credits), program.UpdatedAt, semesters);
    }

    public async Task<MessageResponse> DeleteAsync(string actorId, int id, CancellationToken cancellationToken = default)
    {
        var name = await _db.TrainingPrograms.Where(p => p.ProgramId == id).Select(p => p.Name).FirstOrDefaultAsync(cancellationToken)
                   ?? throw new NotFoundException($"Không tìm thấy chương trình đào tạo có mã {id}.");

        await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
        await _db.StudentProfiles.Where(p => p.ProgramId == id)
            .ExecuteUpdateAsync(u => u.SetProperty(p => p.ProgramId, (int?)null), cancellationToken);
        await _db.ProgramCourses.Where(pc => pc.ProgramId == id).ExecuteDeleteAsync(cancellationToken);
        await _db.ElectiveGroups.Where(g => g.ProgramId == id).ExecuteDeleteAsync(cancellationToken);
        await _db.TrainingPrograms.Where(p => p.ProgramId == id).ExecuteDeleteAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        _logger.LogInformation("Admin {ActorId} xoá chương trình đào tạo {ProgramId} {Name}", actorId, id, name);
        return new MessageResponse($"Đã xoá chương trình {name}. Môn học trong danh mục vẫn giữ nguyên.");
    }

    public async Task<ElectiveGroupItem> UpdateGroupAsync(string actorId, int groupId, UpdateElectiveGroupRequest request, CancellationToken cancellationToken = default)
    {
        var group = await _db.ElectiveGroups
                        .Include(g => g.Courses).ThenInclude(pc => pc.Course)
                        .Include(g => g.Program)
                        .FirstOrDefaultAsync(g => g.GroupId == groupId, cancellationToken)
                    ?? throw new NotFoundException($"Không tìm thấy nhóm tự chọn có mã {groupId}.");

        group.Title = CourseRules.NormalizeName(request.Title);
        group.CreditsRequired = (byte)request.CreditsRequired;
        group.Note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim();
        group.Program.UpdatedAt = _timeProvider.GetVietnamNow();
        await _db.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Admin {ActorId} sửa nhóm tự chọn {GroupId}", actorId, groupId);
        return new ElectiveGroupItem(group.GroupId, group.Title, group.GroupCode, group.CreditsRequired, group.Note,
            group.Courses.OrderBy(c => c.SortOrder)
                .Select(pc => new ProgramCourseItem(pc.CourseId, pc.Course.Code, pc.Course.Name, pc.Course.Credits, pc.Track)).ToList());
    }
}
