using HoTroSinhVien.Dtos;
using HoTroSinhVien.Dtos.Sections;

namespace HoTroSinhVien.Services.Academic;

/// <summary>Lớp học phần: mọi người đăng nhập được xem; chỉ Admin thêm/sửa/xoá.</summary>
public interface ISectionService
{
    Task<IReadOnlyList<ClassPeriodResponse>> GetPeriodsAsync(CancellationToken cancellationToken = default);

    Task<PagedResponse<SectionResponse>> GetPageAsync(SectionListQuery query, CancellationToken cancellationToken = default);

    Task<SectionResponse> GetAsync(int id, CancellationToken cancellationToken = default);

    /// <summary>Các khóa (AT20, CT8, DT7…) có lớp học phần trong học kỳ, để chọn xem TKB khóa khác (học lại).</summary>
    Task<IReadOnlyList<string>> GetCohortsAsync(int semesterId, CancellationToken cancellationToken = default);

    /// <summary>Nhiều lớp theo danh sách mã (kèm buổi học), giữ thứ tự theo mã môn rồi tên lớp.</summary>
    Task<IReadOnlyList<SectionResponse>> GetManyAsync(IReadOnlyCollection<int> ids, CancellationToken cancellationToken = default);

    Task<SectionResponse> CreateAsync(string actorId, SectionRequest request, CancellationToken cancellationToken = default);

    Task<SectionResponse> UpdateAsync(string actorId, int id, SectionRequest request, CancellationToken cancellationToken = default);

    Task<MessageResponse> DeleteAsync(string actorId, int id, CancellationToken cancellationToken = default);
}
