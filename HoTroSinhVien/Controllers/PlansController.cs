using HoTroSinhVien.Common;
using HoTroSinhVien.Dtos;
using HoTroSinhVien.Dtos.Plans;
using HoTroSinhVien.Services.Planning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HoTroSinhVien.Controllers;

/// <summary>Lập lịch học ảo.</summary>
[ApiController]
[Route("api/plans")]
[Authorize(Roles = UserRoles.Student)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
[Tags("Lập lịch học ảo")]
public class PlansController : ControllerBase
{
    private readonly IPlanService _planService;

    public PlansController(IPlanService planService)
    {
        _planService = planService;
    }

    /// <summary>Các phương án của tôi trong một học kỳ (phương án chính đứng đầu).</summary>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<PlanSummaryResponse>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<PlanSummaryResponse>>> GetList(
        [FromQuery] int semesterId, CancellationToken cancellationToken)
        => Ok(await _planService.GetListAsync(User.GetUserId(), semesterId, cancellationToken));

    /// <summary>Chi tiết phương án: lớp đã chọn, buổi học, tổng tín chỉ, chỗ trùng lịch.</summary>
    [HttpGet("{id:int}")]
    [ProducesResponseType<PlanDetailResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PlanDetailResponse>> Get(int id, CancellationToken cancellationToken)
        => Ok(await _planService.GetAsync(User.GetUserId(), id, cancellationToken));

    /// <summary>Tạo phương án trống, đặt tên trước (giao diện dùng bản nháp: xếp trước, đặt tên khi lưu).</summary>
    [HttpPost]
    [ProducesResponseType<PlanDetailResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<PlanDetailResponse>> Create(
        [FromBody] CreatePlanRequest request, CancellationToken cancellationToken)
        => Ok(await _planService.CreateAsync(User.GetUserId(), request, cancellationToken));

    /// <summary>Đổi tên, ghi chú (bản nháp: dùng /save; lịch QLĐT: chỉ sửa ghi chú).</summary>
    [HttpPut("{id:int}")]
    [ProducesResponseType<PlanDetailResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<PlanDetailResponse>> Update(
        int id, [FromBody] UpdatePlanRequest request, CancellationToken cancellationToken)
        => Ok(await _planService.UpdateAsync(User.GetUserId(), id, request, cancellationToken));

    /// <summary>Sao chép thành phương án mới (để thử đổi vài lớp mà không mất phương án cũ).</summary>
    [HttpPost("{id:int}/copy")]
    [ProducesResponseType<PlanDetailResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<PlanDetailResponse>> Copy(
        int id, [FromBody] CopyPlanRequest request, CancellationToken cancellationToken)
        => Ok(await _planService.CopyAsync(User.GetUserId(), id, request, cancellationToken));

    /// <summary>Xoá phương án, hoặc xoá bản nháp (lần sau mở trang có bản nháp trống mới).</summary>
    [HttpDelete("{id:int}")]
    [ProducesResponseType<MessageResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<MessageResponse>> Delete(int id, CancellationToken cancellationToken)
        => Ok(await _planService.DeleteAsync(User.GetUserId(), id, cancellationToken));

    /// <summary>Đặt làm phương án chính của học kỳ (phương án chính cũ thôi là chính).</summary>
    [HttpPost("{id:int}/primary")]
    [ProducesResponseType<PlanDetailResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<PlanDetailResponse>> SetPrimary(int id, CancellationToken cancellationToken)
        => Ok(await _planService.SetPrimaryAsync(User.GetUserId(), id, cancellationToken));

    // Bản nháp: xếp lớp trước, đặt tên khi lưu

    /// <summary>Bản nháp của học kỳ (chưa có thì tạo trống). Thêm/bỏ lớp, lịch cá nhân dùng các API như phương án thường.</summary>
    [HttpPost("draft")]
    [ProducesResponseType<PlanDetailResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<PlanDetailResponse>> GetOrCreateDraft(
        [FromBody] DraftRequest request, CancellationToken cancellationToken)
        => Ok(await _planService.GetOrCreateDraftAsync(User.GetUserId(), request, cancellationToken));

    /// <summary>Lưu bản nháp thành phương án (đặt tên ở bước này).</summary>
    [HttpPost("{id:int}/save")]
    [ProducesResponseType<PlanDetailResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<PlanDetailResponse>> SaveDraft(
        int id, [FromBody] SaveDraftRequest request, CancellationToken cancellationToken)
        => Ok(await _planService.SaveDraftAsync(User.GetUserId(), id, request, cancellationToken));

    /// <summary>Chép một phương án vào bản nháp (thay nội dung bản nháp) để sửa rồi lưu thành phương án mới.</summary>
    [HttpPost("{id:int}/copy-to-draft")]
    [ProducesResponseType<PlanDetailResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<PlanDetailResponse>> CopyToDraft(int id, CancellationToken cancellationToken)
        => Ok(await _planService.CopyToDraftAsync(User.GetUserId(), id, cancellationToken));

    /// <summary>Thêm lớp học phần.</summary>
    [HttpPost("{id:int}/sections")]
    [ProducesResponseType<PlanDetailResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<PlanDetailResponse>> AddSection(
        int id, [FromBody] AddPlanSectionRequest request, CancellationToken cancellationToken)
        => Ok(await _planService.AddSectionAsync(User.GetUserId(), id, request, cancellationToken));

    /// <summary>Bỏ một lớp học phần khỏi phương án.</summary>
    [HttpDelete("{id:int}/sections/{sectionId:int}")]
    [ProducesResponseType<PlanDetailResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PlanDetailResponse>> RemoveSection(int id, int sectionId, CancellationToken cancellationToken)
        => Ok(await _planService.RemoveSectionAsync(User.GetUserId(), id, sectionId, cancellationToken));

    // Môn cá nhân

    /// <summary>Thêm môn cá nhân (học thêm, câu lạc bộ, việc làm thêm…) để xem cùng các lớp của trường.</summary>
    [HttpPost("{id:int}/custom-courses")]
    [ProducesResponseType<PlanDetailResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<PlanDetailResponse>> AddCustomCourse(
        int id, [FromBody] CustomCourseRequest request, CancellationToken cancellationToken)
        => Ok(await _planService.AddCustomCourseAsync(User.GetUserId(), id, request, cancellationToken));

    /// <summary>Sửa môn cá nhân (gửi lại toàn bộ danh sách buổi).</summary>
    [HttpPut("{id:int}/custom-courses/{customId:int}")]
    [ProducesResponseType<PlanDetailResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<PlanDetailResponse>> UpdateCustomCourse(
        int id, int customId, [FromBody] CustomCourseRequest request, CancellationToken cancellationToken)
        => Ok(await _planService.UpdateCustomCourseAsync(User.GetUserId(), id, customId, request, cancellationToken));

    /// <summary>Xoá một môn cá nhân khỏi phương án.</summary>
    [HttpDelete("{id:int}/custom-courses/{customId:int}")]
    [ProducesResponseType<PlanDetailResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PlanDetailResponse>> DeleteCustomCourse(int id, int customId, CancellationToken cancellationToken)
        => Ok(await _planService.DeleteCustomCourseAsync(User.GetUserId(), id, customId, cancellationToken));
}
