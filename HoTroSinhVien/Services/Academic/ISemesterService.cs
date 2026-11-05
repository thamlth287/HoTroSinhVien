using HoTroSinhVien.Dtos;
using HoTroSinhVien.Dtos.Semesters;

namespace HoTroSinhVien.Services.Academic;

/// <summary>D1 - Học kỳ: mọi người đăng nhập được xem; chỉ Admin thêm/sửa/xoá.</summary>
public interface ISemesterService
{
    /// <summary>Tất cả học kỳ, mới nhất trước.</summary>
    Task<IReadOnlyList<SemesterResponse>> GetAllAsync(CancellationToken cancellationToken = default);

    Task<SemesterResponse> GetAsync(int id, CancellationToken cancellationToken = default);

    /// <summary>Học kỳ chứa ngày hôm nay; không có -> 404.</summary>
    Task<SemesterResponse> GetCurrentAsync(CancellationToken cancellationToken = default);

    Task<SemesterResponse> CreateAsync(string actorId, SemesterRequest request, CancellationToken cancellationToken = default);

    Task<SemesterResponse> UpdateAsync(string actorId, int id, SemesterRequest request, CancellationToken cancellationToken = default);

    Task<MessageResponse> DeleteAsync(string actorId, int id, CancellationToken cancellationToken = default);
}