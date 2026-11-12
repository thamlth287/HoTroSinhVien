namespace HoTroSinhVien.Dtos.Admin.Stats;

/// <summary>H1 - Tổng quan cho trang chủ Admin.</summary>
public record StatsOverviewResponse(
    DateOnly From,
    DateOnly To,
    AccountCounts Accounts,
    int NewStudentRegistrations,
    LoginSummary Logins,
    RequestSummary Requests,
    int OnlineUsersNow,
    int OnlineBrowsersNow);

/// <summary>Số tài khoản hiện có (không phụ thuộc khoảng ngày).</summary>
public record AccountCounts(int Students, int ActiveStudents, int PendingStudents, int LockedStudents, int Admins);

public record LoginSummary(int Success, int Failed, int DistinctUsers);

public record RequestSummary(
    int Total,
    int ClientErrors,
    int ServerErrors,
    double ServerErrorRatePercent,
    double AvgDurationMs,
    int MaxDurationMs);
