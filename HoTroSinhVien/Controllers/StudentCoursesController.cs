using HoTroSinhVien.Common;
using HoTroSinhVien.Dtos;
using HoTroSinhVien.Dtos.Gpa;
using HoTroSinhVien.Services.Grades;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HoTroSinhVien.Controllers;

/// <summary>Module E - sinh viên quản lý các môn trong bảng điểm của mình.</summary>
[ApiController]
[Route("api/student-courses")]
[Authorize(Roles = UserRoles.Student)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
[Tags("Điểm và GPA")]
public class StudentCoursesController : ControllerBase
{
    private readonly IStudentCourseService _service;

    public StudentCoursesController(IStudentCourseService service)
    {
        _service = service;
    }

    /// <summary>Danh mục môn để chọn (tối đa 100 môn, tìm theo tên hoặc mã).</summary>
    [HttpGet("courses")]
    [ProducesResponseType<List<CourseOptionItem>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<List<CourseOptionItem>>> GetCourses(
        [FromQuery] string? search, CancellationToken cancellationToken)
        => Ok(await _service.GetCourseOptionsAsync(search, cancellationToken));

    /// <summary>Thêm môn và điểm vào bảng điểm.</summary>
    [HttpPost]
    [ProducesResponseType<StudentCourseSavedResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<StudentCourseSavedResponse>> Create(
        [FromBody] SaveStudentCourseRequest request, CancellationToken cancellationToken)
        => Ok(await _service.CreateAsync(User.GetUserId(), request, cancellationToken));

    /// <summary>Sửa môn (tên, tín chỉ, học kỳ, điểm). Môn có điểm Khảo thí không sửa được (422).</summary>
    [HttpPut("{id:long}")]
    [ProducesResponseType<StudentCourseSavedResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<StudentCourseSavedResponse>> Update(
        long id, [FromBody] SaveStudentCourseRequest request, CancellationToken cancellationToken)
        => Ok(await _service.UpdateAsync(User.GetUserId(), id, request, cancellationToken));

    /// <summary>Xoá môn khỏi bảng điểm. Môn có điểm Khảo thí không xoá được (422).</summary>
    [HttpDelete("{id:long}")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType<MessageResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<MessageResponse>> Delete(long id, CancellationToken cancellationToken)
        => Ok(await _service.DeleteAsync(User.GetUserId(), id, cancellationToken));
}
