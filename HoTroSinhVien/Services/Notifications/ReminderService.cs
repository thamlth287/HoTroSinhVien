using HoTroSinhVien.Common;
using HoTroSinhVien.Data;
using HoTroSinhVien.Dtos.Notifications;
using HoTroSinhVien.Dtos.Schedule;
using HoTroSinhVien.Entities;
using HoTroSinhVien.Exceptions;
using HoTroSinhVien.Options;
using HoTroSinhVien.Services.Email;
using HoTroSinhVien.Services.Schedule;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace HoTroSinhVien.Services.Notifications;

/// <summary>
/// Quy tắc nhắc lịch (D6):
/// - Nguồn buổi học: Lịch học (D5) = thời khoá biểu QLĐT + lịch cá nhân; lớp bị huỷ không nhắc.
/// - Một buổi được nhắc khi: bây giờ &gt;= giờ bắt đầu - số phút nhắc trước VÀ buổi chưa bắt đầu.
///   App tắt một lúc rồi bật lại vẫn nhắc các buổi chưa diễn ra; buổi đã qua thì bỏ.
/// - Mỗi SV - mỗi mục - mỗi giờ bắt đầu chỉ một thông báo (index ux_notifications_reminder_once).
/// - Kênh WEB: chỉ vào hộp thông báo. EMAIL/BOTH: gửi email tới email trường của SV, lỗi thì thử lại
///   tối đa 5 lần ở các lượt quét sau, đã qua giờ học thì thôi.
/// - Không ghi nội dung email hay địa chỉ email vào log, chỉ ghi mã thông báo.
/// </summary>
public class ReminderService : IReminderService
{
    private readonly AppDbContext _db;
    private readonly IScheduleService _scheduleService;
    private readonly IEmailService _emailService;
    private readonly IMemoryCache _cache;
    private readonly ReminderOptions _options;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<ReminderService> _logger;

    public ReminderService(AppDbContext db, IScheduleService scheduleService, IEmailService emailService, IMemoryCache cache,
        IOptions<ReminderOptions> options, TimeProvider timeProvider, ILogger<ReminderService> logger)
    {
        _db = db;
        _scheduleService = scheduleService;
        _emailService = emailService;
        _cache = cache;
        _options = options.Value;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    // ===================== UC09 - Cấu hình =====================

    public async Task<ReminderSettingsResponse> GetSettingsAsync(string studentId, CancellationToken cancellationToken = default)
    {
        var email = await EmailOfAsync(studentId, cancellationToken);
        var s = await _db.ReminderSettings.AsNoTracking().FirstOrDefaultAsync(r => r.StudentId == studentId, cancellationToken);
        // Chưa cấu hình lần nào -> mặc định (tắt, 30 phút, chỉ web) theo thiết kế v3
        return s is null
            ? new ReminderSettingsResponse(false, ReminderRules.DefaultMinutesBefore, ReminderRules.Channels.Web, email, null)
            : new ReminderSettingsResponse(s.IsEnabled, s.MinutesBefore, s.Channel, email, s.UpdatedAt);
    }

    public async Task<ReminderSettingsResponse> UpdateSettingsAsync(string studentId, UpdateReminderSettingsRequest request, CancellationToken cancellationToken = default)
    {
        var s = await _db.ReminderSettings.FirstOrDefaultAsync(r => r.StudentId == studentId, cancellationToken);
        if (s is null)
        {
            s = new ReminderSetting { StudentId = studentId };
            _db.ReminderSettings.Add(s);
        }

        s.IsEnabled = request.IsEnabled;
        s.MinutesBefore = (short)request.MinutesBefore;
        s.Channel = request.Channel;
        s.UpdatedAt = _timeProvider.GetVietnamNow();
        await _db.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("SV {StudentId} cập nhật nhắc lịch: bật={Enabled}, {Minutes} phút, kênh {Channel}",
            studentId, s.IsEnabled, s.MinutesBefore, s.Channel);
        return await GetSettingsAsync(studentId, cancellationToken);
    }

    public async Task<ReminderTestResponse> SendTestAsync(string studentId, CancellationToken cancellationToken = default)
    {
        EnsureTestLimit(studentId);
        var settings = await GetSettingsAsync(studentId, cancellationToken);
        var now = _timeProvider.GetVietnamNow();
        var sendsEmail = ReminderRules.Channels.SendsEmail(settings.Channel);

        var n = new Notification
        {
            UserId = studentId,
            NotificationType = ReminderRules.Types.System,
            Title = "Thông báo thử",
            Content = $"Đây là thông báo thử lúc {now:HH:mm dd/MM/yyyy}. Nhắc lịch của bạn đang "
                      + (settings.IsEnabled ? $"BẬT, nhắc trước {settings.MinutesBefore} phút." : "TẮT."),
            Channel = settings.Channel,
            DeliveryStatus = sendsEmail ? ReminderRules.DeliveryStatuses.Pending : ReminderRules.DeliveryStatuses.NotRequired,
            ScheduledAt = now,
            CreatedAt = now
        };
        _db.Notifications.Add(n);
        await _db.SaveChangesAsync(cancellationToken);

        string message;
        if (!sendsEmail)
        {
            message = "Đã tạo thông báo thử trên web.";
        }
        else
        {
            var ok = await TrySendEmailAsync(n, settings.Email, cancellationToken);
            await _db.SaveChangesAsync(cancellationToken);
            message = ok
                ? $"Đã gửi thông báo thử tới {settings.Email}. Kiểm tra hộp thư (cả mục Spam)."
                : "Không gửi được email thử. Hệ thống sẽ thử lại sau; thông báo vẫn có trên web.";
        }

        return new ReminderTestResponse(message, NotificationService.ToResponse(n));
    }

    // ===================== UC17 - Dịch vụ nền =====================

    public async Task<(int Created, int EmailsSent)> RunOnceAsync(CancellationToken cancellationToken = default)
    {
        var now = _timeProvider.GetVietnamNow();
        var created = await CreateDueRemindersAsync(now, cancellationToken);
        var sent = await DispatchEmailsAsync(now, cancellationToken);
        await CleanupAsync(now, cancellationToken);
        return (created, sent);
    }

    private async Task<int> CreateDueRemindersAsync(DateTime now, CancellationToken cancellationToken)
    {
        var students = await _db.ReminderSettings.AsNoTracking()
            .Where(r => r.IsEnabled && r.Student.Role == UserRoles.Student && r.Student.Status == UserStatuses.Active)
            .Select(r => new { r.StudentId, r.MinutesBefore, r.Channel })
            .ToListAsync(cancellationToken);

        var today = DateOnly.FromDateTime(now);
        var created = 0;
        foreach (var st in students)
        {
            try
            {
                created += await CreateForStudentAsync(st.StudentId, st.MinutesBefore, st.Channel, now, today, cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // Lỗi của một SV không làm dừng cả lượt quét
                _db.ChangeTracker.Clear();
                _logger.LogError(ex, "Lỗi tạo nhắc lịch cho SV {StudentId}", st.StudentId);
            }
        }
        return created;
    }

    private async Task<int> CreateForStudentAsync(string studentId, short minutesBefore, string channel,
        DateTime now, DateOnly today, CancellationToken cancellationToken)
    {
        var horizon = now.AddMinutes(minutesBefore);

        // Các buổi từ hôm nay tới ngày chứa "horizon" (nhắc trước tối đa 1 ngày -> tối đa 2 ngày)
        var due = new List<(ScheduleDayResponse Day, ScheduleItemResponse Item, DateTime StartsAt)>();
        var weeks = new Dictionary<DateOnly, ScheduleWeekResponse>();
        for (var date = today; date <= DateOnly.FromDateTime(horizon); date = date.AddDays(1))
        {
            var monday = date.AddDays(-(((int)date.DayOfWeek + 6) % 7));
            if (!weeks.TryGetValue(monday, out var week))
            {
                week = await _scheduleService.GetWeekAsync(studentId, date, cancellationToken);
                weeks[monday] = week;
            }

            var day = week.Days.First(d => d.Date == date);
            foreach (var item in day.Items.Where(i => i.StartTime is not null))
            {
                var startsAt = date.ToDateTime(item.StartTime!.Value);
                if (startsAt > now && startsAt <= horizon)
                {
                    due.Add((day, item, startsAt));
                }
            }
        }

        if (due.Count == 0)
        {
            return 0;
        }

        // Bỏ những buổi đã nhắc rồi
        var from = due.Min(d => d.StartsAt);
        var to = due.Max(d => d.StartsAt);
        var existing = (await _db.Notifications.AsNoTracking()
                .Where(n => n.UserId == studentId && n.ItemId != null && n.StartsAt >= from && n.StartsAt <= to)
                .Select(n => new { n.ItemKind, n.ItemId, n.StartsAt })
                .ToListAsync(cancellationToken))
            .Select(x => (x.ItemKind, x.ItemId, x.StartsAt))
            .ToHashSet();

        var sendsEmail = ReminderRules.Channels.SendsEmail(channel);
        var added = 0;
        foreach (var (day, item, startsAt) in due)
        {
            var kind = item.Kind == ScheduleItemKinds.Personal ? ReminderRules.ItemKinds.Personal : ReminderRules.ItemKinds.Section;
            var id = item.SectionId ?? item.PersonalEventId;
            if (id is null || !existing.Add((kind, id, startsAt)))
            {
                continue;
            }

            var (title, content) = Describe(day, item);
            _db.Notifications.Add(new Notification
            {
                UserId = studentId,
                NotificationType = ReminderRules.Types.ScheduleReminder,
                Title = title,
                Content = content,
                ItemKind = kind,
                ItemId = id,
                StartsAt = startsAt,
                Channel = channel,
                DeliveryStatus = sendsEmail ? ReminderRules.DeliveryStatuses.Pending : ReminderRules.DeliveryStatuses.NotRequired,
                ScheduledAt = now,
                CreatedAt = now
            });
            added++;
        }

        try
        {
            await _db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.InnerException is Microsoft.Data.SqlClient.SqlException { Number: 2601 or 2627 })
        {
            // Hai bản app quét cùng lúc: bản kia đã tạo rồi -> bỏ qua lượt này
            _db.ChangeTracker.Clear();
            return 0;
        }

        if (added > 0)
        {
            _logger.LogInformation("Tạo {Count} nhắc lịch cho SV {StudentId}", added, studentId);
        }
        return added;
    }

    /// <summary>"Sắp học: Lập trình hợp ngữ" + "Thứ 3 11/08 · Tiết 10–12 (15:00–17:30) · Phòng 601-TA1 · Lớp ...".</summary>
    private static (string Title, string Content) Describe(ScheduleDayResponse day, ScheduleItemResponse item)
    {
        var personal = item.Kind == ScheduleItemKinds.Personal;
        var title = Cut((personal ? "Sắp tới: " : "Sắp học: ") + item.Title, ReminderRules.TitleMaxLength);
        var parts = new List<string>
        {
            $"{day.DayName} {day.Date:dd/MM}",
            (item.StartPeriod == item.EndPeriod ? $"Tiết {item.StartPeriod}" : $"Tiết {item.StartPeriod}–{item.EndPeriod}")
            + (item.StartTime is { } s && item.EndTime is { } e ? $" ({s:HH\\:mm}–{e:HH\\:mm})" : "")
        };
        if (!string.IsNullOrWhiteSpace(item.Room))
        {
            parts.Add(personal ? item.Room : $"Phòng {item.Room}");
        }
        if (!string.IsNullOrWhiteSpace(item.SectionCode))
        {
            parts.Add($"Lớp {item.SectionCode}");
        }
        if (!string.IsNullOrWhiteSpace(item.LecturerName))
        {
            parts.Add($"GV {item.LecturerName}");
        }
        return (title, Cut(string.Join(" · ", parts), ReminderRules.ContentMaxLength));
    }

    private async Task<int> DispatchEmailsAsync(DateTime now, CancellationToken cancellationToken)
    {
        var batch = await _db.Notifications
            .Where(n => (n.DeliveryStatus == ReminderRules.DeliveryStatuses.Pending
                         || (n.DeliveryStatus == ReminderRules.DeliveryStatuses.Failed && n.RetryCount < ReminderRules.MaxRetries))
                        && n.ScheduledAt <= now)
            .OrderBy(n => n.ScheduledAt).ThenBy(n => n.NotificationId)
            .Take(_options.MaxEmailsPerScan)
            .Select(n => new { Notification = n, n.User.Email })
            .ToListAsync(cancellationToken);

        var sent = 0;
        foreach (var x in batch)
        {
            var n = x.Notification;
            if (n.StartsAt is { } startsAt && startsAt <= now)
            {
                // Đã tới giờ học: nhắc muộn không còn ích -> thôi gửi
                n.DeliveryStatus = ReminderRules.DeliveryStatuses.Failed;
                n.RetryCount = ReminderRules.MaxRetries;
                n.ErrorMessage = "Đã tới giờ học trước khi gửi được email nên không gửi nữa.";
                continue;
            }

            if (await TrySendEmailAsync(n, x.Email, cancellationToken))
            {
                sent++;
            }
        }
        await _db.SaveChangesAsync(cancellationToken);
        return sent;
    }

    /// <summary>Gửi email cho một thông báo và cập nhật trạng thái (chưa SaveChanges).</summary>
    private async Task<bool> TrySendEmailAsync(Notification n, string? email, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(email))
        {
            n.DeliveryStatus = ReminderRules.DeliveryStatuses.Failed;
            n.RetryCount = ReminderRules.MaxRetries;
            n.ErrorMessage = "Tài khoản chưa có email.";
            return false;
        }

        var (subject, body) = EmailTemplates.Notification(n.Title, n.Content);
        try
        {
            await _emailService.SendAsync(email, subject, body, cancellationToken);
            n.DeliveryStatus = ReminderRules.DeliveryStatuses.Sent;
            n.SentAt = _timeProvider.GetVietnamNow();
            n.ErrorMessage = null;
            return true;
        }
        catch (ExternalServiceException)
        {
            // SmtpEmailService đã ghi log chi tiết (không có mật khẩu)
            n.DeliveryStatus = ReminderRules.DeliveryStatuses.Failed;
            n.RetryCount = (byte)Math.Min(n.RetryCount + 1, ReminderRules.MaxRetries);
            n.ErrorMessage = $"Gửi email thất bại (lần {n.RetryCount}).";
            _logger.LogWarning("Gửi email thông báo {NotificationId} thất bại lần {Retry}", n.NotificationId, n.RetryCount);
            return false;
        }
    }

    private async Task CleanupAsync(DateTime now, CancellationToken cancellationToken)
    {
        var before = now.AddDays(-_options.RetentionDays);
        var deleted = await _db.Notifications
            .Where(n => n.IsRead && n.CreatedAt < before)
            .ExecuteDeleteAsync(cancellationToken);
        if (deleted > 0)
        {
            _logger.LogInformation("Xoá {Count} thông báo đã đọc cũ hơn {Days} ngày", deleted, _options.RetentionDays);
        }
    }

    private async Task<string> EmailOfAsync(string studentId, CancellationToken cancellationToken) =>
        await _db.Users.Where(u => u.UserId == studentId).Select(u => u.Email).FirstOrDefaultAsync(cancellationToken) ?? "";

    private void EnsureTestLimit(string studentId)
    {
        var window = _cache.GetOrCreate($"reminder-test:{studentId}", entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(10);
            return new Counter();
        })!;
        if (Interlocked.Increment(ref window.Count) > _options.MaxTestsPer10Minutes)
        {
            throw new TooManyRequestsException($"Bạn đã gửi thử {_options.MaxTestsPer10Minutes} lần trong 10 phút. Vui lòng thử lại sau.");
        }
    }

    private static string Cut(string value, int max) => value.Length <= max ? value : value[..(max - 1)] + "…";

    private sealed class Counter
    {
        public int Count;
    }
}
