using HoTroSinhVien.Dtos.Courses;

namespace HoTroSinhVien.Services.Academic;

/// <summary>Admin nhập danh mục môn học từ file Excel.</summary>
public interface ICourseImportService
{
    Task<CourseImportResponse> ImportAsync(string actorId, IFormFile? file, bool dryRun, CancellationToken cancellationToken = default);
}
