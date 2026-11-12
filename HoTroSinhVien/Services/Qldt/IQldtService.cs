using HoTroSinhVien.Dtos.Qldt;

namespace HoTroSinhVien.Services.Qldt;

/// <summary>Kết nối QLĐT bằng tài khoản QLĐT của chính sinh viên (mã SV lấy từ token).</summary>
public interface IQldtService
{
    /// <summary>Đăng nhập thử QLĐT và đọc hồ sơ để xác nhận đúng tài khoản.</summary>
    Task<QldtCheckResponse> CheckAsync(string studentId, string studentCode, string password, CancellationToken cancellationToken = default);

    /// <summary>Đăng nhập QLĐT, đọc trang Đăng ký học</summary>
    Task<RegistrationCoursesResponse> SyncRegistrationCoursesAsync(string studentId, QldtLoginRequest request, CancellationToken cancellationToken = default);

    /// <summary>Danh sách môn được đăng ký đã đồng bộ (không gọi QLĐT).</summary>
    Task<RegistrationCoursesResponse> GetRegistrationCoursesAsync(string studentId, int semesterId, CancellationToken cancellationToken = default);

    Task<TimetableSyncResponse> SyncTimetableAsync(string studentId, QldtLoginRequest request, CancellationToken cancellationToken = default);
}
