using HoTroSinhVien.Dtos.Qldt;

namespace HoTroSinhVien.Services.Qldt;

/// <summary>D4.2 - Kết nối QLĐT bằng tài khoản QLĐT của chính sinh viên (mã SV lấy từ token).</summary>
public interface IQldtService
{
    /// <summary>
    /// Đăng nhập thử QLĐT và đọc hồ sơ để xác nhận đúng tài khoản.
    /// studentId lấy từ token; studentCode là mã SV người dùng gõ, phải trùng studentId.
    /// </summary>
    Task<QldtCheckResponse> CheckAsync(string studentId, string studentCode, string password, CancellationToken cancellationToken = default);

    /// <summary>
    /// D4.3 - Đăng nhập QLĐT, đọc trang Đăng ký học: học kỳ + các môn được đăng ký (+ lớp đã đăng ký),
    /// thay toàn bộ danh sách của sinh viên trong học kỳ đó.
    /// </summary>
    Task<RegistrationCoursesResponse> SyncRegistrationCoursesAsync(string studentId, QldtLoginRequest request, CancellationToken cancellationToken = default);

    /// <summary>D4.3 - Danh sách môn được đăng ký đã đồng bộ (không gọi QLĐT).</summary>
    Task<RegistrationCoursesResponse> GetRegistrationCoursesAsync(string studentId, int semesterId, CancellationToken cancellationToken = default);

    /// <summary>
    /// D5 - Đăng nhập QLĐT, đọc trang Thời khoá biểu của HỌC KỲ HIỆN TẠI,
    /// lưu thành lịch "Đã đăng ký trên QLĐT" của học kỳ đó.
    /// </summary>
    Task<TimetableSyncResponse> SyncTimetableAsync(string studentId, QldtLoginRequest request, CancellationToken cancellationToken = default);
}
