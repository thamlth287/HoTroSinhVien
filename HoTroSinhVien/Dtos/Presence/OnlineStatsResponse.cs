namespace HoTroSinhVien.Dtos.Presence;

/// <summary>Thống kê người đang mở trang (H6) - chỉ Admin xem.</summary>
public record OnlineStatsResponse(
    int OnlineBrowsers,
    int OnlineGuests,
    int OnlineUsers,
    int WindowSeconds,
    DateTime CalculatedAt,
    IReadOnlyList<OnlineUserItem> Users);

public record OnlineUserItem(string UserId, string FullName, string Role, int Browsers, DateTime LastSeenAt);
