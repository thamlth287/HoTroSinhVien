using HoTroSinhVien.Common;
using HoTroSinhVien.Dtos.Gpa;
using HoTroSinhVien.Services.Grades;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HoTroSinhVien.Controllers;

/// <summary>Module E - bảng điểm và GPA của sinh viên đang đăng nhập.</summary>
[ApiController]
[Route("api/gpa")]
[Authorize(Roles = UserRoles.Student)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
[Tags("Điểm và GPA")]
public class GpaController : ControllerBase
{
    private readonly IGpaService _gpaService;

    public GpaController(IGpaService gpaService)
    {
        _gpaService = gpaService;
    }

    /// <summary>Bảng điểm + GPA. Điểm Khảo thí được ưu tiên; môn học nhiều lần chỉ tính lần mới nhất.</summary>
    [HttpGet("dashboard")]
    [ProducesResponseType<GpaDashboardResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<GpaDashboardResponse>> GetDashboard(
        [FromQuery] GpaDashboardQuery query, CancellationToken cancellationToken)
        => Ok(await _gpaService.GetDashboardAsync(User.GetUserId(), query, cancellationToken));

    /// <summary>Các học kỳ (năm học + kỳ) cho bộ lọc và ô chọn học kỳ.</summary>
    [HttpGet("semesters")]
    [ProducesResponseType<List<GpaSemesterItem>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<List<GpaSemesterItem>>> GetSemesters(CancellationToken cancellationToken)
        => Ok(await _gpaService.GetSemestersAsync(cancellationToken));
}
