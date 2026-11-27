using HoTroSinhVien.Dtos;
using HoTroSinhVien.Dtos.Sections;
using HoTroSinhVien.Services.Academic;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HoTroSinhVien.Controllers;

/// <summary>Xem lớp học phần và khung giờ tiết (mọi người đã đăng nhập).</summary>
[ApiController]
[Authorize]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
[Tags("Danh mục")]
public class SectionsController : ControllerBase
{
    private readonly ISectionService _sectionService;

    public SectionsController(ISectionService sectionService)
    {
        _sectionService = sectionService;
    }

    /// <summary>Khung giờ 16 tiết.</summary>
    [HttpGet("api/class-periods")]
    [ProducesResponseType<IReadOnlyList<ClassPeriodResponse>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<ClassPeriodResponse>>> GetPeriods(CancellationToken cancellationToken)
        => Ok(await _sectionService.GetPeriodsAsync(cancellationToken));

    /// <summary>Danh sách lớp học phần (lọc theo học kỳ, môn, khóa, từ khoá), kèm các buổi học.</summary>
    [HttpGet("api/sections")]
    [ProducesResponseType<PagedResponse<SectionResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PagedResponse<SectionResponse>>> GetPage(
        [FromQuery] SectionListQuery query, CancellationToken cancellationToken)
        => Ok(await _sectionService.GetPageAsync(query, cancellationToken));

    /// <summary>Các khóa có lớp trong học kỳ (VD AT20, CT8, DT7), để xem TKB của khóa khác khi học lại.</summary>
    [HttpGet("api/sections/cohorts")]
    [ProducesResponseType<IReadOnlyList<string>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<string>>> GetCohorts(
        [FromQuery] int semesterId, CancellationToken cancellationToken)
        => Ok(await _sectionService.GetCohortsAsync(semesterId, cancellationToken));

    /// <summary>Xem một lớp học phần kèm các buổi học.</summary>
    [HttpGet("api/sections/{id:int}")]
    [ProducesResponseType<SectionResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<SectionResponse>> Get(int id, CancellationToken cancellationToken)
        => Ok(await _sectionService.GetAsync(id, cancellationToken));
}
