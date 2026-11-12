using HoTroSinhVien.Common;
using HoTroSinhVien.Data;
using HoTroSinhVien.Dtos;
using HoTroSinhVien.Dtos.Feedbacks;
using HoTroSinhVien.Entities;
using HoTroSinhVien.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace HoTroSinhVien.Services.Feedbacks;

/// <summary>Sinh viên chỉ thấy góp ý của mình. Khi quản trị viên đổi trạng thái hoặc trả lời,
/// sinh viên nhận một thông báo trong hộp thông báo (loại FEEDBACK).</summary>
public class FeedbackService : IFeedbackService
{
    private const int MaxPageSize = 50;

    private readonly AppDbContext _db;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<FeedbackService> _logger;

    public FeedbackService(AppDbContext db, TimeProvider timeProvider, ILogger<FeedbackService> logger)
    {
        _db = db;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    // Phía sinh viên

    public async Task<PagedResponse<FeedbackResponse>> ListMineAsync(string studentId, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        (page, pageSize) = Paging(page, pageSize);
        var query = _db.Feedbacks.AsNoTracking().Where(f => f.StudentId == studentId);
        var total = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(f => f.CreatedAt).ThenByDescending(f => f.FeedbackId)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .ToListAsync(cancellationToken);
        return new PagedResponse<FeedbackResponse>(items.Select(ToResponse).ToList(), page, pageSize, total);
    }

    public async Task<FeedbackResponse> CreateAsync(string studentId, CreateFeedbackRequest request, CancellationToken cancellationToken = default)
    {
        var title = request.Title.Trim();
        var content = request.Content.Trim().ReplaceLineEndings("\n");
        if (title.Length < FeedbackRules.TitleMinLength)
        {
            throw new BusinessRuleException("Tiêu đề dài từ 5 đến 150 ký tự.");
        }
        if (content.Length < FeedbackRules.ContentMinLength)
        {
            throw new BusinessRuleException("Nội dung dài từ 10 đến 2000 ký tự.");
        }

        var now = _timeProvider.GetVietnamNow();
        var since = now.AddHours(-24);
        var recent = await _db.Feedbacks.CountAsync(f => f.StudentId == studentId && f.CreatedAt > since, cancellationToken);
        if (recent >= FeedbackRules.MaxPerDay)
        {
            throw new TooManyRequestsException($"Mỗi ngày gửi tối đa {FeedbackRules.MaxPerDay} góp ý. Bạn thử lại sau nhé.");
        }

        var feedback = new Feedback
        {
            StudentId = studentId,
            Category = request.Category,
            Title = title,
            Content = content,
            Status = FeedbackRules.Statuses.New,
            CreatedAt = now,
        };
        _db.Feedbacks.Add(feedback);
        await _db.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Sinh viên {StudentId} gửi góp ý {FeedbackId} ({Category})", studentId, feedback.FeedbackId, feedback.Category);
        return ToResponse(feedback);
    }

    public async Task<MessageResponse> DeleteMineAsync(string studentId, int id, CancellationToken cancellationToken = default)
    {
        // Góp ý của người khác cũng báo "không tìm thấy"
        var feedback = await _db.Feedbacks.FirstOrDefaultAsync(f => f.FeedbackId == id && f.StudentId == studentId, cancellationToken)
                       ?? throw new NotFoundException("Không tìm thấy góp ý.");
        if (feedback.Status != FeedbackRules.Statuses.New)
        {
            throw new BusinessRuleException("Góp ý đã được quản trị viên xem, không rút lại được.");
        }
        _db.Feedbacks.Remove(feedback);
        await _db.SaveChangesAsync(cancellationToken);
        return new MessageResponse("Đã rút lại góp ý.");
    }

    // Phía quản trị viên

    public async Task<AdminFeedbackListResponse> AdminListAsync(FeedbackListQuery q, CancellationToken cancellationToken = default)
    {
        var (page, pageSize) = Paging(q.Page, q.PageSize);

        var query = _db.Feedbacks.AsNoTracking();
        if (q.Category is not null)
        {
            query = query.Where(f => f.Category == q.Category);
        }
        var keyword = q.Q?.Trim();
        if (!string.IsNullOrEmpty(keyword))
        {
            query = query.Where(f => f.Title.Contains(keyword) || f.Content.Contains(keyword) || f.StudentId.StartsWith(keyword));
        }

        // Đếm theo trạng thái trước khi lọc trạng thái, để các nút lọc luôn hiện đủ số
        var counts = await query.GroupBy(f => f.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Status, x => x.Count, cancellationToken);
        var statusCounts = FeedbackRules.Statuses.All.ToDictionary(s => s, s => counts.GetValueOrDefault(s));

        if (q.Status is not null)
        {
            query = query.Where(f => f.Status == q.Status);
        }
        var total = await query.CountAsync(cancellationToken);
        var rows = await query
            .OrderByDescending(f => f.CreatedAt).ThenByDescending(f => f.FeedbackId)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(f => new { Feedback = f, StudentName = f.Student.FullName, HandlerName = f.Handler != null ? f.Handler.FullName : null })
            .ToListAsync(cancellationToken);

        return new AdminFeedbackListResponse(
            rows.Select(r => ToAdminResponse(r.Feedback, r.StudentName, r.HandlerName)).ToList(),
            page, pageSize, total, statusCounts);
    }

    public async Task<AdminFeedbackResponse> AdminUpdateAsync(string adminId, int id, UpdateFeedbackRequest request, CancellationToken cancellationToken = default)
    {
        var feedback = await _db.Feedbacks.Include(f => f.Student)
                           .FirstOrDefaultAsync(f => f.FeedbackId == id, cancellationToken)
                       ?? throw new NotFoundException("Không tìm thấy góp ý.");

        var reply = string.IsNullOrWhiteSpace(request.Reply) ? null : request.Reply.Trim().ReplaceLineEndings("\n");
        if (FeedbackRules.Statuses.NeedsReply(request.Status) && reply is null)
        {
            throw new BusinessRuleException("Đã xử lý hoặc không xử lý thì cần trả lời để sinh viên biết kết quả.");
        }

        var changed = feedback.Status != request.Status || feedback.AdminReply != reply;
        if (changed)
        {
            var now = _timeProvider.GetVietnamNow();
            feedback.Status = request.Status;
            feedback.AdminReply = reply;
            feedback.HandledBy = adminId;
            feedback.HandledAt = now;
            _db.Notifications.Add(BuildNotification(feedback, now));
            await _db.SaveChangesAsync(cancellationToken);   // góp ý và thông báo lưu cùng lúc

            _logger.LogInformation("Admin {AdminId} cập nhật góp ý {FeedbackId} -> {Status}", adminId, id, feedback.Status);
        }

        var handlerName = feedback.HandledBy is null
            ? null
            : await _db.Users.Where(u => u.UserId == feedback.HandledBy).Select(u => u.FullName).FirstOrDefaultAsync(cancellationToken);
        return ToAdminResponse(feedback, feedback.Student.FullName, handlerName);
    }

    // Thông báo cho sinh viên: tiêu đề nêu góp ý nào và trạng thái mới, nội dung là câu trả lời
    private static Notification BuildNotification(Feedback f, DateTime now)
    {
        var title = Cut($"Góp ý \"{f.Title}\": {FeedbackRules.Statuses.Text(f.Status).ToLowerInvariant()}", ReminderRules.TitleMaxLength);
        var content = f.AdminReply ?? "Quản trị viên đã nhận góp ý của bạn và đang xử lý.";
        return new Notification
        {
            UserId = f.StudentId,
            NotificationType = ReminderRules.Types.Feedback,
            Title = title,
            Content = Cut(content, ReminderRules.ContentMaxLength),
            Channel = ReminderRules.Channels.Web,
            DeliveryStatus = ReminderRules.DeliveryStatuses.NotRequired,
            ScheduledAt = now,
            CreatedAt = now,
        };
    }

    private static string Cut(string text, int max) => text.Length <= max ? text : text[..(max - 1)] + "…";

    private static (int Page, int PageSize) Paging(int page, int pageSize) =>
        (Math.Max(page, 1), Math.Clamp(pageSize, 1, MaxPageSize));

    private static FeedbackResponse ToResponse(Feedback f) =>
        new(f.FeedbackId, f.Category, FeedbackRules.Categories.Text(f.Category), f.Title, f.Content,
            f.Status, FeedbackRules.Statuses.Text(f.Status), f.AdminReply, f.HandledAt, f.CreatedAt);

    private static AdminFeedbackResponse ToAdminResponse(Feedback f, string studentName, string? handlerName) =>
        new(f.FeedbackId, f.StudentId, studentName, f.Category, FeedbackRules.Categories.Text(f.Category), f.Title, f.Content,
            f.Status, FeedbackRules.Statuses.Text(f.Status), f.AdminReply, handlerName, f.HandledAt, f.CreatedAt);
}
