using HoTroSinhVien.Dtos;
using HoTroSinhVien.Dtos.Announcements;

namespace HoTroSinhVien.Services.Notifications;

/// <summary>Quản trị viên gửi, sửa, xoá thông báo chung (module C).</summary>
public interface IAnnouncementService
{
    Task<AudienceOptionsResponse> GetAudiencesAsync(CancellationToken cancellationToken = default);

    Task<PagedResponse<AnnouncementResponse>> ListAsync(int page, int pageSize, CancellationToken cancellationToken = default);

    Task<AnnouncementResponse> CreateAsync(string adminId, CreateAnnouncementRequest request, CancellationToken cancellationToken = default);

    Task<AnnouncementResponse> UpdateAsync(string adminId, int id, UpdateAnnouncementRequest request, CancellationToken cancellationToken = default);

    Task<MessageResponse> DeleteAsync(string adminId, int id, CancellationToken cancellationToken = default);
}
