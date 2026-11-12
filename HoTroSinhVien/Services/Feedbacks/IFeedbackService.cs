using HoTroSinhVien.Dtos;
using HoTroSinhVien.Dtos.Feedbacks;

namespace HoTroSinhVien.Services.Feedbacks;

/// <summary>Góp ý của sinh viên và xử lý của quản trị viên (module G).</summary>
public interface IFeedbackService
{
    Task<PagedResponse<FeedbackResponse>> ListMineAsync(string studentId, int page, int pageSize, CancellationToken cancellationToken = default);

    Task<FeedbackResponse> CreateAsync(string studentId, CreateFeedbackRequest request, CancellationToken cancellationToken = default);

    Task<MessageResponse> DeleteMineAsync(string studentId, int id, CancellationToken cancellationToken = default);

    Task<AdminFeedbackListResponse> AdminListAsync(FeedbackListQuery query, CancellationToken cancellationToken = default);

    Task<AdminFeedbackResponse> AdminUpdateAsync(string adminId, int id, UpdateFeedbackRequest request, CancellationToken cancellationToken = default);
}
