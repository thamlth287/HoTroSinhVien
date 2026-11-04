using HoTroSinhVien.Entities;

namespace HoTroSinhVien.Services.Auth;

/// <summary>
/// Cấp và kiểm tra mã xác thực 6 số, dùng chung cho xác thực email và đặt lại mật khẩu.
/// </summary>
public interface IVerificationCodeService
{
    /// <summary>
    /// Tạo mã mới (vô hiệu các mã cũ cùng mục đích), lưu bản băm, trả về MÃ GỐC để gửi email.
    /// Quá số lần cho phép trong khoảng thời gian -> TooManyRequestsException (BR-27).
    /// </summary>
    Task<string> IssueAsync(User user, string purpose, string? requestIp, CancellationToken cancellationToken = default);

    /// <summary>
    /// Kiểm tra mã. Đúng -> đánh dấu đã dùng. Sai/hết hạn -> BusinessRuleException (BR-26).
    /// </summary>
    Task VerifyAsync(User user, string purpose, string code, CancellationToken cancellationToken = default);
}