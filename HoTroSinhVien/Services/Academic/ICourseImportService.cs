using HoTroSinhVien.Dtos.Courses;

namespace HoTroSinhVien.Services.Academic;

/// <summary>D2 - Admin nhập danh mục môn học từ file Excel.</summary>
public interface ICourseImportService
{
    /// <param name="dryRun">true: chỉ kiểm tra, trả kết quả xem trước, không lưu.</param>
    Task<CourseImportResponse> ImportAsync(string actorId, IFormFile? file, bool dryRun, CancellationToken cancellationToken = default);
}