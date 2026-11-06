using HoTroSinhVien.Dtos;
using HoTroSinhVien.Dtos.Courses;

namespace HoTroSinhVien.Services.Academic;

/// <summary>D2 - Môn học: mọi người đăng nhập được xem; chỉ Admin thêm/sửa/xoá.</summary>
public interface ICourseService
{
    Task<PagedResponse<CourseResponse>> GetPageAsync(CourseListQuery query, CancellationToken cancellationToken = default);

    Task<CourseResponse> GetAsync(int id, CancellationToken cancellationToken = default);

    Task<CourseResponse> CreateAsync(string actorId, CourseRequest request, CancellationToken cancellationToken = default);

    Task<CourseResponse> UpdateAsync(string actorId, int id, CourseRequest request, CancellationToken cancellationToken = default);

    Task<MessageResponse> DeleteAsync(string actorId, int id, CancellationToken cancellationToken = default);
}