using HoTroSinhVien.Common;
using HoTroSinhVien.Dtos;
using HoTroSinhVien.Dtos.Courses;
using HoTroSinhVien.Services.Academic;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HoTroSinhVien.Controllers.Admin;

/// <summary>D2 - Admin thêm, sửa, xoá môn học.</summary>
[ApiController]
[Route("api/admin/courses")]
[Authorize(Roles = UserRoles.Admin)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
public class AdminCoursesController : ControllerBase
{
    private readonly ICourseService _courseService;

    public AdminCoursesController(ICourseService courseService)
    {
        _courseService = courseService;
    }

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

    [HttpPut("{id:int}")]
    [ProducesResponseType<CourseResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<CourseResponse>> Update(
        int id, [FromBody] CourseRequest request, CancellationToken cancellationToken)
        => Ok(await _courseService.UpdateAsync(User.GetUserId(), id, request, cancellationToken));

    [HttpDelete("{id:int}")]
    [ProducesResponseType<MessageResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<MessageResponse>> Delete(int id, CancellationToken cancellationToken)
        => Ok(await _courseService.DeleteAsync(User.GetUserId(), id, cancellationToken));
}