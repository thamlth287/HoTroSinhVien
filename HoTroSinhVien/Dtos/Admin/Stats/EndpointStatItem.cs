namespace HoTroSinhVien.Dtos.Admin.Stats;

/// <summary>H7 - Thống kê một chức năng (một mẫu route + phương thức).</summary>
public record EndpointStatItem(
    string HttpMethod,
    string RouteTemplate,
    int Calls,
    int DistinctUsers,
    double AvgDurationMs,
    int MaxDurationMs,
    int ClientErrors,
    int ServerErrors);
