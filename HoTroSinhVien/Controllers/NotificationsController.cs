using HoTroSinhVien.Common;
using HoTroSinhVien.Dtos.Notifications;
using HoTroSinhVien.Services.Notifications;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HoTroSinhVien.Controllers;

/// <summary>Hộp thông báo trên web.</summary>
[ApiController]
[Route("api/notifications")]
[Authorize]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
[Tags("Thông báo")]
public class NotificationsController : ControllerBase
{
    private readonly INotificationService _notificationService;

    public NotificationsController(INotificationService notificationService)
    {
        _notificationService = notificationService;
    }

    /// <summary>Danh sách thông báo, mới nhất trước (pageSize tối đa 50).</summary>
    [HttpGet]
    [ProducesResponseType<NotificationListResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<NotificationListResponse>> List(
        [FromQuery] bool unreadOnly = false, [FromQuery] int page = 1, [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
        => Ok(await _notificationService.ListAsync(User.GetUserId(), unreadOnly, page, pageSize, cancellationToken));

    /// <summary>Số thông báo chưa đọc (cho nút Thông báo trên đầu trang).</summary>
    [HttpGet("unread-count")]
    [ProducesResponseType<UnreadCountResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<UnreadCountResponse>> UnreadCount(CancellationToken cancellationToken)
        => Ok(await _notificationService.UnreadCountAsync(User.GetUserId(), cancellationToken));

    /// <summary>Đánh dấu một thông báo là đã đọc.</summary>
    [HttpPost("{id:long}/read")]
    [ProducesResponseType<NotificationResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<NotificationResponse>> MarkRead(long id, CancellationToken cancellationToken)
        => Ok(await _notificationService.MarkReadAsync(User.GetUserId(), id, cancellationToken));

    /// <summary>Đánh dấu mọi thông báo là đã đọc.</summary>
    [HttpPost("read-all")]
    [ProducesResponseType<UnreadCountResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<UnreadCountResponse>> MarkAllRead(CancellationToken cancellationToken)
        => Ok(await _notificationService.MarkAllReadAsync(User.GetUserId(), cancellationToken));
}
