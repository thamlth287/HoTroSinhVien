using HoTroSinhVien.Dtos;
using HoTroSinhVien.Dtos.Plans;

namespace HoTroSinhVien.Services.Planning;

/// <summary>
/// D4 (UC07) - Lập lịch học ảo: sinh viên tạo các phương án thời khoá biểu, chọn lớp học phần,
/// xem chỗ trùng lịch và chọn một phương án chính. Mọi hàm đều nhận studentId lấy từ token
/// và chỉ thao tác trên phương án của chính sinh viên đó (của người khác -> 404).
/// </summary>
public interface IPlanService
{
    Task<IReadOnlyList<PlanSummaryResponse>> GetListAsync(string studentId, int semesterId, CancellationToken cancellationToken = default);

    Task<PlanDetailResponse> GetAsync(string studentId, int planId, CancellationToken cancellationToken = default);

    Task<PlanDetailResponse> CreateAsync(string studentId, CreatePlanRequest request, CancellationToken cancellationToken = default);

    Task<PlanDetailResponse> UpdateAsync(string studentId, int planId, UpdatePlanRequest request, CancellationToken cancellationToken = default);

    Task<PlanDetailResponse> CopyAsync(string studentId, int planId, CopyPlanRequest request, CancellationToken cancellationToken = default);

    Task<MessageResponse> DeleteAsync(string studentId, int planId, CancellationToken cancellationToken = default);

    Task<PlanDetailResponse> SetPrimaryAsync(string studentId, int planId, CancellationToken cancellationToken = default);

    Task<PlanDetailResponse> AddSectionAsync(string studentId, int planId, AddPlanSectionRequest request, CancellationToken cancellationToken = default);

    Task<PlanDetailResponse> RemoveSectionAsync(string studentId, int planId, int sectionId, CancellationToken cancellationToken = default);

    // ----- Môn cá nhân (D4b) -----

    Task<PlanDetailResponse> AddCustomCourseAsync(string studentId, int planId, CustomCourseRequest request, CancellationToken cancellationToken = default);

    Task<PlanDetailResponse> UpdateCustomCourseAsync(string studentId, int planId, int customCourseId, CustomCourseRequest request, CancellationToken cancellationToken = default);

    Task<PlanDetailResponse> DeleteCustomCourseAsync(string studentId, int planId, int customCourseId, CancellationToken cancellationToken = default);
}
