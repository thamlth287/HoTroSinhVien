using HoTroSinhVien.Common;
using HoTroSinhVien.Dtos;
using HoTroSinhVien.Dtos.Programs;
using HoTroSinhVien.Services.Programs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HoTroSinhVien.Controllers.Admin;

/// <summary>Admin nhập kế hoạch giảng dạy, xem / xoá chương trình đào tạo, sửa nhóm tự chọn.</summary>
[ApiController]
[Route("api/admin/programs")]
[Authorize(Roles = UserRoles.Admin)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
[Tags("Quản trị: danh mục")]
public class AdminProgramsController : ControllerBase
{
    private readonly IProgramService _programService;
    private readonly IProgramImportService _importService;

    public AdminProgramsController(IProgramService programService, IProgramImportService importService)
    {
        _programService = programService;
        _importService = importService;
    }

    /// <summary>Danh sách chương trình đào tạo.</summary>
    [HttpGet]
    [ProducesResponseType<List<ProgramListItem>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<List<ProgramListItem>>> List(CancellationToken cancellationToken)
        => Ok(await _programService.GetListAsync(cancellationToken));

    /// <summary>Chi tiết theo học kỳ: môn bắt buộc, nhóm tự chọn và các môn trong nhóm.</summary>
    [HttpGet("{id:int}")]
    [ProducesResponseType<ProgramDetailResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ProgramDetailResponse>> Get(int id, CancellationToken cancellationToken)
        => Ok(await _programService.GetAsync(id, cancellationToken));

    /// <summary>Xoá chương trình (môn học trong danh mục giữ nguyên).</summary>
    [HttpDelete("{id:int}")]
    [ProducesResponseType<MessageResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<MessageResponse>> Delete(int id, CancellationToken cancellationToken)
        => Ok(await _programService.DeleteAsync(User.GetUserId(), id, cancellationToken));

    /// <summary>Sửa tên, số TC phải chọn, ghi chú của nhóm tự chọn.</summary>
    [HttpPut("groups/{groupId:int}")]
    [ProducesResponseType<ElectiveGroupItem>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ElectiveGroupItem>> UpdateGroup(
        int groupId, [FromBody] UpdateElectiveGroupRequest request, CancellationToken cancellationToken)
        => Ok(await _programService.UpdateGroupAsync(User.GetUserId(), groupId, request, cancellationToken));

    /// <summary>Nhập file "Kế hoạch giảng dạy theo kỳ" (mỗi sheet một chương trình). dryRun=true: chỉ kiểm tra.</summary>
    [HttpPost("import")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(ImportRequestLimit)]
    [RequestFormLimits(MultipartBodyLengthLimit = ImportRequestLimit)]
    [ProducesResponseType<ProgramImportResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<ProgramImportResponse>> Import(
        IFormFile? file, [FromQuery] bool dryRun = true, CancellationToken cancellationToken = default)
        => Ok(await _importService.ImportAsync(User.GetUserId(), file, dryRun, cancellationToken));

    private const long ImportRequestLimit = 10 * 1024 * 1024;
}
