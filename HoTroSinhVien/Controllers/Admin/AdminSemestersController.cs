using HoTroSinhVien.Common;
using HoTroSinhVien.Dtos;
using HoTroSinhVien.Dtos.Semesters;
using HoTroSinhVien.Services.Academic;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HoTroSinhVien.Controllers.Admin;

/// <summary>Admin thêm, sửa, xoá học kỳ.</summary>
[ApiController]
[Route("api/admin/semesters")]
[Authorize(Roles = UserRoles.Admin)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
[Tags("Quản trị: danh mục")]
public class AdminSemestersController : ControllerBase
{
    private readonly ISemesterService _semesterService;

    public AdminSemestersController(ISemesterService semesterService)
    {
        _semesterService = semesterService;
    }

    /// <summary>Thêm học kỳ (bắt đầu thứ Hai, kết thúc Chủ nhật, không chồng ngày học kỳ khác).</summary>
    [HttpPost]
    [ProducesResponseType<SemesterResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<SemesterResponse>> Create(
        [FromBody] SemesterRequest request, CancellationToken cancellationToken)
    {
        var semester = await _semesterService.CreateAsync(User.GetUserId(), request, cancellationToken);
        return CreatedAtAction(nameof(SemestersController.Get), "Semesters", new { id = semester.Id }, semester);
    }

    /// <summary>Sửa học kỳ.</summary>
    [HttpPut("{id:int}")]
    [ProducesResponseType<SemesterResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<SemesterResponse>> Update(
        int id, [FromBody] SemesterRequest request, CancellationToken cancellationToken)
        => Ok(await _semesterService.UpdateAsync(User.GetUserId(), id, request, cancellationToken));

    /// <summary>Xoá học kỳ (không xoá được khi đã có lớp học phần hoặc điểm).</summary>
    [HttpDelete("{id:int}")]
    [ProducesResponseType<MessageResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<MessageResponse>> Delete(int id, CancellationToken cancellationToken)
        => Ok(await _semesterService.DeleteAsync(User.GetUserId(), id, cancellationToken));
}
