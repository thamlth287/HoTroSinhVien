namespace HoTroSinhVien.Dtos.Admin.Stats;

/// <summary>H7 - Thống kê một chức năng (một mẫu route + phương thức).</summary>
/// <param name="DistinctUsers">Số tài khoản khác nhau đã dùng (không tính khách).</param>
/// <param name="ClientErrors">Số lần trả 4xx (người dùng nhập sai, không có quyền...).</param>
/// <param name="ServerErrors">Số lần trả 5xx (lỗi hệ thống - cần sửa).</param>
public record EndpointStatItem(
    string HttpMethod,
    string RouteTemplate,
    int Calls,
    int DistinctUsers,
    double AvgDurationMs,
    int MaxDurationMs,
    int ClientErrors,
    int ServerErrors);