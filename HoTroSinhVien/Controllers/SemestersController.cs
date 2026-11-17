using HoTroSinhVien.Dtos.Semesters;
using HoTroSinhVien.Services.Academic;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HoTroSinhVien.Controllers;

/// <summary>Xem học kỳ (mọi người đã đăng nhập).</summary>
[ApiController]
[Route("api/semesters")]
[Authorize]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
[Tags("Danh mục")]
public class SemestersController : ControllerBase
{
    private readonly ISemesterService _semesterService;

    public SemestersController(ISemesterService semesterService)
    {
        _semesterService = semesterService;
    }

    /// <summary>Tất cả học kỳ, mới nhất trước.</summary>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<SemesterResponse>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<SemesterResponse>>> GetAll(CancellationToken cancellationToken)
        => Ok(await _semesterService.GetAllAsync(cancellationToken));

    /// <summary>Học kỳ đang diễn ra và tuần hiện tại.</summary>
    [HttpGet("current")]
    [ProducesResponseType<SemesterResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<SemesterResponse>> GetCurrent(CancellationToken cancellationToken)
        => Ok(await _semesterService.GetCurrentAsync(cancellationToken));

    /// <summary>Xem một học kỳ.</summary>
    [HttpGet("{id:int}")]
    [ProducesResponseType<SemesterResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<SemesterResponse>> Get(int id, CancellationToken cancellationToken)
        => Ok(await _semesterService.GetAsync(id, cancellationToken));
}
