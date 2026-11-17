using HoTroSinhVien.Common;
using HoTroSinhVien.Dtos;
using HoTroSinhVien.Dtos.Sections;
using HoTroSinhVien.Services.Academic;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HoTroSinhVien.Controllers.Admin;

/// <summary>Admin thêm, sửa, xoá lớp học phần.</summary>
[ApiController]
[Route("api/admin/sections")]
[Authorize(Roles = UserRoles.Admin)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
[Tags("Quản trị: danh mục")]
public class AdminSectionsController : ControllerBase
{
    private readonly ISectionService _sectionService;
    private readonly ISectionImportService _importService;

    public AdminSectionsController(ISectionService sectionService, ISectionImportService importService)
    {
        _sectionService = sectionService;
        _importService = importService;
    }

    /// <summary>Thêm lớp học phần kèm các buổi học.</summary>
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

    /// <summary>Xoá lớp học phần (không xoá được khi đang có trong thời khoá biểu của sinh viên; khi đó đổi trạng thái sang Huỷ).</summary>
    [HttpDelete("{id:int}")]
    [ProducesResponseType<MessageResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<MessageResponse>> Delete(int id, CancellationToken cancellationToken)
        => Ok(await _sectionService.DeleteAsync(User.GetUserId(), id, cancellationToken));

    /// <summary>Nhập lớp học phần từ file "Lịch học toàn khóa" (.xls/.xlsx, mọi sheet).</summary>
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
