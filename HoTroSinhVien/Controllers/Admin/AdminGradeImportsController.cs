using HoTroSinhVien.Common;
using HoTroSinhVien.Dtos;
using HoTroSinhVien.Dtos.GradeImport;
using HoTroSinhVien.Services.Grades.Import;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HoTroSinhVien.Controllers.Admin;

/// <summary>Quản trị viên nhập điểm chính thức từ file PDF của Khảo thí (ghép từ bản GPA-Nhaphockma).</summary>
[ApiController]
[Route("api/admin/grade-imports")]
[Authorize(Roles = UserRoles.Admin)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
[Tags("Quản trị: nhập điểm")]
public class AdminGradeImportsController : ControllerBase
{
    private readonly IGradeImportService _service;

    public AdminGradeImportsController(IGradeImportService service)
    {
        _service = service;
    }

    /// <summary>Tải file PDF lên: đọc điểm, lưu vào bảng tạm, CHƯA ghi vào bảng điểm.</summary>
    [HttpPost]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(GradeImportRules.MaxFileBytes + 1_000_000)]
    [ProducesResponseType<GradeImportDetailResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<GradeImportDetailResponse>> Upload(IFormFile file, CancellationToken cancellationToken)
    {
        await using var stream = file.OpenReadStream();
        return Ok(await _service.UploadAsync(User.GetUserId(), stream, file.FileName, file.Length, cancellationToken));
    }

    /// <summary>100 đợt nhập gần nhất.</summary>
    [HttpGet]
    [ProducesResponseType<List<GradeImportBatchItem>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<List<GradeImportBatchItem>>> List(CancellationToken cancellationToken)
        => Ok(await _service.ListAsync(cancellationToken));

    /// <summary>Chi tiết một đợt và các dòng (dòng lỗi lên đầu, tối đa 500 dòng).</summary>
    [HttpGet("{id:long}")]
    [ProducesResponseType<GradeImportDetailResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<GradeImportDetailResponse>> Get(long id, [FromQuery] GradeImportRowQuery query,
        CancellationToken cancellationToken)
        => Ok(await _service.GetAsync(id, query, cancellationToken));

    /// <summary>Đối chiếu lại (sau khi sửa danh mục môn, tín chỉ...).</summary>
    [HttpPost("{id:long}/revalidate")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<GradeImportDetailResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<GradeImportDetailResponse>> Revalidate(long id, CancellationToken cancellationToken)
        => Ok(await _service.RevalidateAsync(id, cancellationToken));

    /// <summary>Ghi điểm vào bảng điểm SV. SV chưa có tài khoản: lưu chờ, ghi khi SV xác thực email.</summary>
    [HttpPost("{id:long}/commit")]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<GradeImportCommitResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<GradeImportCommitResponse>> Commit(long id, [FromBody] GradeImportCommitRequest request,
        CancellationToken cancellationToken)
        => Ok(await _service.CommitAsync(User.GetUserId(), id, request, cancellationToken));

    /// <summary>Xoá đợt. Đợt đã ghi điểm: trả bảng điểm SV về như trước khi ghi (theo nhật ký) rồi xoá; bị chặn nếu đợt sau đã ghi đè cùng môn.</summary>
    [HttpDelete("{id:long}")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<MessageResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<MessageResponse>> Delete(long id, CancellationToken cancellationToken)
        => Ok(await _service.DeleteAsync(id, cancellationToken));
}
