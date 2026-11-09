using HoTroSinhVien.Common;
using HoTroSinhVien.Dtos;
using HoTroSinhVien.Dtos.Sections;
using HoTroSinhVien.Services.Academic;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HoTroSinhVien.Controllers.Admin;

/// <summary>D3 - Admin thêm, sửa, xoá lớp học phần.</summary>
[ApiController]
[Route("api/admin/sections")]
[Authorize(Roles = UserRoles.Admin)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
public class AdminSectionsController : ControllerBase
{
    private readonly ISectionService _sectionService;
    private readonly ISectionImportService _importService;

    public AdminSectionsController(ISectionService sectionService, ISectionImportService importService)
    {
        _sectionService = sectionService;
        _importService = importService;
    }

    [HttpPost]
    [ProducesResponseType<SectionResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<SectionResponse>> Create([FromBody] SectionRequest request, CancellationToken cancellationToken)
    {
        var section = await _sectionService.CreateAsync(User.GetUserId(), request, cancellationToken);
        return CreatedAtAction(nameof(SectionsController.Get), "Sections", new { id = section.Id }, section);
    }

    /// <summary>Sửa lớp: gửi lại toàn bộ thông tin và danh sách buổi học.</summary>
    [HttpPut("{id:int}")]
    [ProducesResponseType<SectionResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<SectionResponse>> Update(int id, [FromBody] SectionRequest request, CancellationToken cancellationToken)
        => Ok(await _sectionService.UpdateAsync(User.GetUserId(), id, request, cancellationToken));

    [HttpDelete("{id:int}")]
    [ProducesResponseType<MessageResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<MessageResponse>> Delete(int id, CancellationToken cancellationToken)
        => Ok(await _sectionService.DeleteAsync(User.GetUserId(), id, cancellationToken));

    /// <summary>
    /// Nhập lớp học phần từ file "Lịch học toàn khóa" (.xls/.xlsx, mọi sheet). dryRun=true (mặc định): chỉ kiểm tra.
    /// Lớp cùng học kỳ + tên lớp -> cập nhật; chưa có -> thêm; môn chưa có trong danh mục -> thêm. Còn lỗi thì không lưu gì.
    /// </summary>
    [HttpPost("import")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(ImportRequestLimit)]
    [RequestFormLimits(MultipartBodyLengthLimit = ImportRequestLimit)]
    [ProducesResponseType<SectionImportResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<SectionImportResponse>> Import(
        IFormFile? file, [FromQuery] bool dryRun = true, CancellationToken cancellationToken = default)
        => Ok(await _importService.ImportAsync(User.GetUserId(), file, dryRun, cancellationToken));

    /// <summary>Chặn cứng ở tầng HTTP 10 MB; file 2-10 MB nhận thông báo tiếng Việt từ service.</summary>
    private const long ImportRequestLimit = 10 * 1024 * 1024;
}
