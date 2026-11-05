namespace HoTroSinhVien.Dtos.Presence;

/// <summary>Thống kê người đang mở trang (H6) - chỉ Admin xem.</summary>
/// <param name="OnlineBrowsers">Tổng số trình duyệt đang mở trang (cả khách và đã đăng nhập).</param>
/// <param name="OnlineGuests">Số trình duyệt chưa đăng nhập.</param>
/// <param name="OnlineUsers">Số TÀI KHOẢN khác nhau đang đăng nhập (1 người mở 2 máy vẫn tính 1).</param>
/// <param name="WindowSeconds">Cửa sổ tính "đang mở trang" (giây).</param>
/// <param name="Users">Danh sách tài khoản đang mở trang (tối đa 100, mới nhất trước).</param>
public record OnlineStatsResponse(
    int OnlineBrowsers,
    int OnlineGuests,
    int OnlineUsers,
    int WindowSeconds,
    DateTime CalculatedAt,
    IReadOnlyList<OnlineUserItem> Users);

/// <param name="Browsers">Số trình duyệt/thiết bị của người này đang mở trang.</param>
public record OnlineUserItem(string UserId, string FullName, string Role, int Browsers, DateTime LastSeenAt);