using System.Text.RegularExpressions;
using HoTroSinhVien.Common;
using HoTroSinhVien.Data;
using HoTroSinhVien.Dtos;
using HoTroSinhVien.Dtos.Announcements;
using HoTroSinhVien.Entities;
using HoTroSinhVien.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace HoTroSinhVien.Services.Notifications;

/// <summary>Gửi thông báo chung: tạo một dòng announcements và một dòng notifications cho mỗi sinh viên nhận.
/// Sinh viên đọc trong hộp thông báo sẵn có (trang Thông báo, số chưa đọc trên đầu trang).</summary>
public partial class AnnouncementService : IAnnouncementService
{
    private const int MaxPageSize = 50;

    private readonly AppDbContext _db;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<AnnouncementService> _logger;

    public AnnouncementService(AppDbContext db, TimeProvider timeProvider, ILogger<AnnouncementService> logger)
    {
        _db = db;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    [GeneratedRegex("^(AT|CT|DT)[0-9]{1,2}$")]
    private static partial Regex CohortRegex();

    public async Task<AudienceOptionsResponse> GetAudiencesAsync(CancellationToken cancellationToken = default)
    {
        var students = Recipients();
        var all = await students.CountAsync(cancellationToken);

        var majorCounts = await students
            .GroupBy(u => u.UserId.Substring(0, 2))
            .Select(g => new { Code = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Code, x => x.Count, cancellationToken);
        var majors = AnnouncementRules.Majors
            .Select(m => new AudienceOption(m.Key, $"{m.Value} ({m.Key})", majorCounts.GetValueOrDefault(m.Key)))
            .ToList();

        var cohorts = await students
            .Where(u => u.StudentProfile != null && u.StudentProfile.Cohort != null)
            .GroupBy(u => u.StudentProfile!.Cohort!)
            .Select(g => new { Code = g.Key, Count = g.Count() })
            .OrderBy(x => x.Code)
            .ToListAsync(cancellationToken);

        return new AudienceOptionsResponse(all, majors,
            cohorts.Select(c => new AudienceOption(c.Code, $"Khóa {c.Code}", c.Count)).ToList());
    }

    public async Task<PagedResponse<AnnouncementResponse>> ListAsync(int page, int pageSize, CancellationToken cancellationToken = default)
    {
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, MaxPageSize);

        var total = await _db.Announcements.CountAsync(cancellationToken);
        var items = await _db.Announcements.AsNoTracking()
            .OrderByDescending(a => a.CreatedAt).ThenByDescending(a => a.AnnouncementId)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(a => new
            {
                Announcement = a,
                CreatorName = a.Creator.FullName,
                ReadCount = a.Notifications.Count(n => n.IsRead),
            })
            .ToListAsync(cancellationToken);

        return new PagedResponse<AnnouncementResponse>(
            items.Select(x => ToResponse(x.Announcement, x.CreatorName, x.ReadCount)).ToList(),
            page, pageSize, total);
    }

    public async Task<AnnouncementResponse> CreateAsync(string adminId, CreateAnnouncementRequest request, CancellationToken cancellationToken = default)
    {
        var (title, content) = Clean(request.Title, request.Content);
        var audience = request.Audience;
        var target = NormalizeTarget(audience, request.TargetValue);

        var studentIds = await Filter(Recipients(), audience, target)
            .Select(u => u.UserId)
            .ToListAsync(cancellationToken);
        if (studentIds.Count == 0)
        {
            throw new BusinessRuleException("Không có sinh viên nào thuộc đối tượng này, chưa gửi thông báo.");
        }

        var now = _timeProvider.GetVietnamNow();
        var announcement = new Announcement
        {
            Title = title,
            Content = content,
            Audience = audience,
            TargetValue = target,
            RecipientCount = studentIds.Count,
            CreatedBy = adminId,
            CreatedAt = now,
        };
        // Chỉ hiện trên web, không gửi email nên không qua dịch vụ nền
        foreach (var studentId in studentIds)
        {
            announcement.Notifications.Add(new Notification
            {
                UserId = studentId,
                NotificationType = ReminderRules.Types.Announcement,
                Title = title,
                Content = content,
                Channel = ReminderRules.Channels.Web,
                DeliveryStatus = ReminderRules.DeliveryStatuses.NotRequired,
                ScheduledAt = now,
                CreatedAt = now,
            });
        }

        _db.Announcements.Add(announcement);
        await _db.SaveChangesAsync(cancellationToken);   // một lần lưu: hoặc đủ cả, hoặc không có gì

        _logger.LogInformation("Admin {AdminId} gửi thông báo chung {AnnouncementId} tới {Count} sinh viên ({Audience} {Target})",
            adminId, announcement.AnnouncementId, studentIds.Count, audience, target);
        var creatorName = await _db.Users.Where(u => u.UserId == adminId).Select(u => u.FullName).FirstAsync(cancellationToken);
        return ToResponse(announcement, creatorName, 0);
    }

    public async Task<AnnouncementResponse> UpdateAsync(string adminId, int id, UpdateAnnouncementRequest request, CancellationToken cancellationToken = default)
    {
        var announcement = await _db.Announcements.Include(a => a.Creator)
                               .FirstOrDefaultAsync(a => a.AnnouncementId == id, cancellationToken)
                           ?? throw new NotFoundException("Không tìm thấy thông báo.");
        var (title, content) = Clean(request.Title, request.Content);

        announcement.Title = title;
        announcement.Content = content;
        announcement.UpdatedAt = _timeProvider.GetVietnamNow();

        await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
        await _db.SaveChangesAsync(cancellationToken);
        // Sửa luôn bản trong hộp thông báo của sinh viên; trạng thái đã đọc giữ nguyên
        await _db.Notifications
            .Where(n => n.AnnouncementId == id)
            .ExecuteUpdateAsync(s => s.SetProperty(n => n.Title, title).SetProperty(n => n.Content, content), cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        _logger.LogInformation("Admin {AdminId} sửa thông báo chung {AnnouncementId}", adminId, id);
        var readCount = await _db.Notifications.CountAsync(n => n.AnnouncementId == id && n.IsRead, cancellationToken);
        return ToResponse(announcement, announcement.Creator.FullName, readCount);
    }

    public async Task<MessageResponse> DeleteAsync(string adminId, int id, CancellationToken cancellationToken = default)
    {
        // notifications xoá theo (ON DELETE CASCADE)
        var deleted = await _db.Announcements.Where(a => a.AnnouncementId == id).ExecuteDeleteAsync(cancellationToken);
        if (deleted == 0)
        {
            throw new NotFoundException("Không tìm thấy thông báo.");
        }
        _logger.LogInformation("Admin {AdminId} xoá thông báo chung {AnnouncementId}", adminId, id);
        return new MessageResponse("Đã xoá thông báo, sinh viên không còn thấy thông báo này.");
    }

    // Sinh viên đã xác thực email (đang hoạt động hoặc bị khoá; mở khoá vẫn đọc được)
    private IQueryable<User> Recipients() =>
        _db.Users.AsNoTracking().Where(u => u.Role == UserRoles.Student && u.Status != UserStatuses.Pending);

    private static IQueryable<User> Filter(IQueryable<User> students, string audience, string? target) => audience switch
    {
        AnnouncementRules.Audiences.Major => students.Where(u => u.UserId.StartsWith(target!)),
        AnnouncementRules.Audiences.Cohort => students.Where(u => u.StudentProfile != null && u.StudentProfile.Cohort == target),
        _ => students,
    };

    private static string? NormalizeTarget(string audience, string? value)
    {
        var target = value?.Trim().ToUpperInvariant();
        switch (audience)
        {
            case AnnouncementRules.Audiences.All:
                return null;
            case AnnouncementRules.Audiences.Major:
                if (target is null || !AnnouncementRules.Majors.ContainsKey(target))
                {
                    throw new BusinessRuleException("Chọn ngành: AT, CT hoặc DT.");
                }
                return target;
            default:
                if (target is null || !CohortRegex().IsMatch(target))
                {
                    throw new BusinessRuleException("Chọn khóa, VD: CT8, AT20.");
                }
                return target;
        }
    }

    // Bỏ khoảng trắng thừa; chuỗi toàn dấu cách không được tính là có nội dung
    private static (string Title, string Content) Clean(string title, string content)
    {
        var t = title.Trim();
        var c = content.Trim().ReplaceLineEndings("\n");
        if (t.Length < 5)
        {
            throw new BusinessRuleException("Tiêu đề dài từ 5 đến 200 ký tự.");
        }
        if (c.Length < 10)
        {
            throw new BusinessRuleException("Nội dung dài từ 10 đến 1000 ký tự.");
        }
        return (t, c);
    }

    private static AnnouncementResponse ToResponse(Announcement a, string creatorName, int readCount) =>
        new(a.AnnouncementId, a.Title, a.Content, a.Audience, a.TargetValue,
            AnnouncementRules.Describe(a.Audience, a.TargetValue),
            a.RecipientCount, readCount, creatorName, a.CreatedAt, a.UpdatedAt);
}
