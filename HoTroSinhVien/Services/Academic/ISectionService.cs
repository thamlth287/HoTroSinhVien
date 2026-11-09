using HoTroSinhVien.Dtos;
using HoTroSinhVien.Dtos.Sections;

namespace HoTroSinhVien.Services.Academic;

/// <summary>D3 - Lớp học phần: mọi người đăng nhập được xem; chỉ Admin thêm/sửa/xoá.</summary>
public interface ISectionService
{
    Task<IReadOnlyList<ClassPeriodResponse>> GetPeriodsAsync(CancellationToken cancellationToken = default);

    Task<PagedResponse<SectionResponse>> GetPageAsync(SectionListQuery query, CancellationToken cancellationToken = default);

    Task<SectionResponse> GetAsync(int id, CancellationToken cancellationToken = default);

    /// <summary>D4 - Nhiều lớp theo danh sách mã (kèm buổi học), giữ thứ tự theo mã môn rồi tên lớp.</summary>
    Task<IReadOnlyList<SectionResponse>> GetManyAsync(IReadOnlyCollection<int> ids, CancellationToken cancellationToken = default);

    Task<SectionResponse> CreateAsync(string actorId, SectionRequest request, CancellationToken cancellationToken = default);

    Task<SectionResponse> UpdateAsync(string actorId, int id, SectionRequest request, CancellationToken cancellationToken = default);

    Task<MessageResponse> DeleteAsync(string actorId, int id, CancellationToken cancellationToken = default);
}
