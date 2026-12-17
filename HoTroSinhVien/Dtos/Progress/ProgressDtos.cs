using System.ComponentModel.DataAnnotations;

namespace HoTroSinhVien.Dtos.Progress;

/// <summary>Chương trình đào tạo để sinh viên chọn. Suggested: cùng ngành với mã SV.</summary>
public record StudentProgramOption(int Id, string Name, string? Note, bool Suggested);

/// <summary>Chọn chương trình (PUT /api/gpa/program). ProgramId = null để bỏ chọn.</summary>
public class SelectProgramRequest
{
    [Range(1, int.MaxValue, ErrorMessage = "Chương trình không hợp lệ.")]
    public int? ProgramId { get; set; }
}

/// <summary>Trạng thái một môn trong chương trình: PASSED (đạt), IN_PROGRESS (đang học / chờ điểm),
/// FAILED (trượt / nợ môn), NOT_TAKEN (chưa học).</summary>
public record ProgressCourseItem(
    int? CourseId,
    string? Code,
    string Name,
    int? Credits,
    string? Track,
    string Status,
    string? LetterGrade,
    decimal? Grade4,
    string? AcademicYear,
    byte? TermNo,
    bool CountsTowardGpa,
    long? StudentCourseId = null,
    int? TranscriptCredits = null,
    string? MatchStatus = null,
    IReadOnlyList<string>? Suggestions = null);

/// <summary>Nhóm tự chọn: đã tích luỹ CreditsEarned / CreditsRequired tín chỉ.</summary>
public record ProgressGroupItem(
    int GroupId,
    string Title,
    string? GroupCode,
    int CreditsRequired,
    int CreditsEarned,
    bool Done,
    IReadOnlyList<ProgressCourseItem> Options);

public record ProgressSemesterItem(
    int SemesterNo,
    IReadOnlyList<ProgressCourseItem> Required,
    IReadOnlyList<ProgressGroupItem> Groups);

public record ProgressTotals(
    int RequiredCredits,
    int EarnedCredits,
    int InProgressCredits,
    int RequiredCourses,
    int PassedCourses,
    int FailedCourses,
    int NotTakenCourses,
    int ElectiveGroups,
    int ElectiveGroupsDone);

/// <summary>Tiến độ theo chương trình. ProgramId null = SV chưa chọn chương trình.
/// Track: hướng tốt nghiệp đang xem (DO_AN / THI_TN); HasTracks = chương trình có phân hướng.
/// OutsideProgram: môn có điểm nhưng không thuộc chương trình.</summary>
public record ProgressResponse(
    int? ProgramId,
    string? ProgramName,
    string? Track,
    bool HasTracks,
    ProgressTotals? Totals,
    IReadOnlyList<ProgressSemesterItem> Semesters,
    IReadOnlyList<ProgressCourseItem> OutsideProgram,
    IReadOnlyList<ProgressCourseItem>? OtherTrack = null);
