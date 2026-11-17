using HoTroSinhVien.Dtos;
using HoTroSinhVien.Dtos.Courses;
using HoTroSinhVien.Services.Academic;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HoTroSinhVien.Controllers;

/// <summary>Xem môn học (mọi người đã đăng nhập).</summary>
[ApiController]
[Route("api/courses")]
[Authorize]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
[Tags("Danh mục")]
public class CoursesController : ControllerBase
{
    private readonly ICourseService _courseService;

    public CoursesController(ICourseService courseService)
    {
        _courseService = courseService;
    }

    /// <summary>Danh sách môn học, sắp theo mã, có tìm kiếm và phân trang.</summary>
    [HttpGet]
    [ProducesResponseType<PagedResponse<CourseResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PagedResponse<CourseResponse>>> GetPage(
        [FromQuery] CourseListQuery query, CancellationToken cancellationToken)
        => Ok(await _courseService.GetPageAsync(query, cancellationToken));

    /// <summary>Xem một môn học.</summary>
    [HttpGet("{id:int}")]
    [ProducesResponseType<CourseResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CourseResponse>> Get(int id, CancellationToken cancellationToken)
        => Ok(await _courseService.GetAsync(id, cancellationToken));
}
