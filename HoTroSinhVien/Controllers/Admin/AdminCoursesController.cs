using HoTroSinhVien.Common;
using HoTroSinhVien.Dtos;
using HoTroSinhVien.Dtos.Courses;
using HoTroSinhVien.Services.Academic;
using HoTroSinhVien.Services.AcademicIntelligence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HoTroSinhVien.Controllers.Admin;

/// <summary>Admin thêm, sửa, xoá môn học.</summary>
[ApiController]
[Route("api/admin/courses")]
[Authorize(Roles = UserRoles.Admin)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
[Tags("Quản trị: danh mục")]
public class AdminCoursesController : ControllerBase
{
    private readonly ICourseService _courseService;
    private readonly ICourseImportService _importService;

    public AdminCoursesController(ICourseService courseService, ICourseImportService importService)
    {
        _courseService = courseService;
        _importService = importService;
    }

    [HttpGet("{id:int}/skills")]
    public Task<object> Skills(int id, [FromServices] CourseSkillMappingService mappings, CancellationToken token)
        => mappings.GetAsync(id, token);

    [HttpPut("{id:int}/skills")]
    public async Task<IActionResult> UpdateSkills(int id, [FromBody] SkillMatrixUpdate update,
        [FromServices] CourseSkillMappingService mappings, CancellationToken token)
    {
        await mappings.ReplaceAsync(id, update, token);
        return NoContent();
    }

    /// <summary>Thêm môn học.</summary>
    [HttpPost]
    [ProducesResponseType<CourseResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<CourseResponse>> Create(
        [FromBody] CourseRequest request, CancellationToken cancellationToken)
    {
        var course = await _courseService.CreateAsync(User.GetUserId(), request, cancellationToken);
        return CreatedAtAction(nameof(CoursesController.Get), "Courses", new { id = course.Id }, course);
    }

    /// <summary>Sửa môn học.</summary>
    [HttpPut("{id:int}")]
    [ProducesResponseType<CourseResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<CourseResponse>> Update(
        int id, [FromBody] CourseRequest request, CancellationToken cancellationToken)
        => Ok(await _courseService.UpdateAsync(User.GetUserId(), id, request, cancellationToken));

    /// <summary>Xoá môn học (không xoá được khi đã có lớp học phần hoặc điểm).</summary>
    [HttpDelete("{id:int}")]
    [ProducesResponseType<MessageResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<MessageResponse>> Delete(int id, CancellationToken cancellationToken)
        => Ok(await _courseService.DeleteAsync(User.GetUserId(), id, cancellationToken));

    /// <summary>Nhập môn học từ Excel (.xlsx/.xls, sheet đầu tiên).</summary>
    [HttpPost("import")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(ImportRequestLimit)]
    [RequestFormLimits(MultipartBodyLengthLimit = ImportRequestLimit)]
    [ProducesResponseType<CourseImportResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<CourseImportResponse>> Import(
        IFormFile? file, [FromQuery] bool dryRun = true, CancellationToken cancellationToken = default)
        => Ok(await _importService.ImportAsync(User.GetUserId(), file, dryRun, cancellationToken));

    /// <summary>Chặn cứng ở tầng HTTP: 10 MB (bảo vệ máy chủ).</summary>
    private const long ImportRequestLimit = 10 * 1024 * 1024;
}
