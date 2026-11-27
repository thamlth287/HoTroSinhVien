using HoTroSinhVien.Common;
using HoTroSinhVien.Dtos;
using HoTroSinhVien.Dtos.Gpa;
using HoTroSinhVien.Services.Grades;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HoTroSinhVien.Controllers.Admin;

/// <summary>
/// Module E - bảng điểm của từng sinh viên do QUẢN TRỊ VIÊN nhập tay. CHỈ ADMIN.
/// Sinh viên chỉ được xem (GET /api/gpa/dashboard), không thêm / sửa / xoá môn.
/// Môn lấy từ file PDF Khảo thí cũng sửa / xoá được: sửa xong thành điểm nhập tay và bỏ liên kết đợt nhập.
/// </summary>
[ApiController]
[Route("api/admin/student-grades")]
[Authorize(Roles = UserRoles.Admin)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
[Tags("Quản trị: điểm sinh viên")]
public class AdminStudentGradesController : ControllerBase
{
    private readonly IStudentCourseService _service;
    private readonly IGpaService _gpaService;

    public AdminStudentGradesController(IStudentCourseService service, IGpaService gpaService)
    {
        _service = service;
        _gpaService = gpaService;
    }

    /// <summary>Các học kỳ để chọn khi nhập điểm.</summary>
    [HttpGet("semesters")]
    [ProducesResponseType<List<GpaSemesterItem>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<List<GpaSemesterItem>>> GetSemesters(CancellationToken cancellationToken)
        => Ok(await _gpaService.GetSemestersAsync(cancellationToken));

    /// <summary>Danh mục môn để chọn (tối đa 100 môn, tìm theo tên hoặc mã).</summary>
    [HttpGet("courses")]
    [ProducesResponseType<List<CourseOptionItem>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<List<CourseOptionItem>>> GetCourses(
        [FromQuery] string? search, CancellationToken cancellationToken)
        => Ok(await _service.GetCourseOptionsAsync(search, cancellationToken));

    /// <summary>Bảng điểm + GPA của một sinh viên (giống trang sinh viên xem).</summary>
    [HttpGet("{studentId}")]
    [ProducesResponseType<GpaDashboardResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<GpaDashboardResponse>> GetDashboard(
        [FromRoute] string studentId, [FromQuery] GpaDashboardQuery query, CancellationToken cancellationToken)
    {
        var id = await _service.EnsureStudentAsync(studentId, cancellationToken);
        return Ok(await _gpaService.GetDashboardAsync(id, query, cancellationToken));
    }

    /// <summary>Thêm môn và điểm vào bảng điểm của sinh viên.</summary>
    [HttpPost("{studentId}/courses")]
    [ProducesResponseType<StudentCourseSavedResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<StudentCourseSavedResponse>> Create(
        [FromRoute] string studentId, [FromBody] SaveStudentCourseRequest request, CancellationToken cancellationToken)
    {
        var id = await _service.EnsureStudentAsync(studentId, cancellationToken);
        return Ok(await _service.CreateAsync(id, request, cancellationToken, User.GetUserId()));
    }

    /// <summary>Sửa môn (tên, tín chỉ, học kỳ, điểm). Môn lấy từ PDF: thành điểm nhập tay, tính lại từ TP1 / TP2 / Thi.</summary>
    [HttpPut("{studentId}/courses/{id:long}")]
    [ProducesResponseType<StudentCourseSavedResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<StudentCourseSavedResponse>> Update(
        [FromRoute] string studentId, long id, [FromBody] SaveStudentCourseRequest request, CancellationToken cancellationToken)
    {
        var student = await _service.EnsureStudentAsync(studentId, cancellationToken);
        return Ok(await _service.UpdateAsync(student, id, request, cancellationToken, User.GetUserId()));
    }

    /// <summary>Xoá môn khỏi bảng điểm (kể cả môn lấy từ PDF).</summary>
    [HttpDelete("{studentId}/courses/{id:long}")]
    [ProducesResponseType<MessageResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<MessageResponse>> Delete(
        [FromRoute] string studentId, long id, CancellationToken cancellationToken)
    {
        var student = await _service.EnsureStudentAsync(studentId, cancellationToken);
        return Ok(await _service.DeleteAsync(student, id, cancellationToken, User.GetUserId()));
    }
}
