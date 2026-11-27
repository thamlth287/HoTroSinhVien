using System.ComponentModel.DataAnnotations;
using HoTroSinhVien.Common;

namespace HoTroSinhVien.Dtos.Programs;

/// <summary>Một dòng lỗi / cảnh báo khi nhập file kế hoạch giảng dạy. Row = số dòng Excel (từ 1), null = cả sheet.</summary>
public record ProgramImportIssue(string Sheet, int? Row, string Message);

/// <summary>Kết quả từng chương trình (mỗi sheet một chương trình).
/// Action: CREATE (chương trình mới) | REPLACE (thay toàn bộ môn của chương trình đã có).
/// TotalCredits: tổng TC toàn khóa theo hướng làm đồ án (môn bắt buộc + TC phải chọn của các nhóm).</summary>
public record ProgramImportSummary(
    string Sheet,
    string Name,
    string Action,
    int RequiredCourses,
    int ElectiveGroups,
    int ElectiveOptions,
    int TotalCredits);

/// <summary>Môn mới sẽ thêm vào danh mục. Code = null: môn chưa có mã.</summary>
public record ProgramImportCourse(string? Code, string Name, int? Credits);

/// <summary>Kết quả nhập file kế hoạch giảng dạy. Saved = false khi chỉ kiểm tra (dryRun) hoặc còn lỗi.</summary>
public record ProgramImportResponse(
    bool Saved,
    IReadOnlyList<ProgramImportSummary> Programs,
    IReadOnlyList<ProgramImportCourse> CoursesCreated,
    IReadOnlyList<string> CodesFilled,
    IReadOnlyList<ProgramImportIssue> Warnings,
    IReadOnlyList<ProgramImportIssue> Errors,
    IReadOnlyList<string> SkippedSheets);

public record ProgramListItem(int Id, string Name, string? Note, int CourseCount, int GroupCount, DateTime UpdatedAt);

/// <summary>Môn trong chương trình. Track: null = chung; DO_AN | THI_TN.</summary>
public record ProgramCourseItem(int CourseId, string? Code, string Name, int? Credits, string? Track);

public record ElectiveGroupItem(
    int Id,
    string Title,
    string? GroupCode,
    int CreditsRequired,
    string? Note,
    IReadOnlyList<ProgramCourseItem> Options);

public record ProgramSemesterItem(
    int SemesterNo,
    int Credits,
    IReadOnlyList<ProgramCourseItem> Required,
    IReadOnlyList<ElectiveGroupItem> Groups);

/// <summary>Chương trình theo học kỳ. TotalCredits: tổng TC theo hướng làm đồ án.</summary>
public record ProgramDetailResponse(
    int Id,
    string Name,
    string? Note,
    int TotalCredits,
    DateTime UpdatedAt,
    IReadOnlyList<ProgramSemesterItem> Semesters);

/// <summary>Sửa nhóm tự chọn (Admin).</summary>
public class UpdateElectiveGroupRequest
{
    [Required(ErrorMessage = "Vui lòng nhập tên nhóm.")]
    [StringLength(ProgramRules.GroupTitleMaxLength, MinimumLength = 2, ErrorMessage = "Tên nhóm dài từ 2 đến 200 ký tự.")]
    public string Title { get; set; } = string.Empty;

    [Range(1, ProgramRules.MaxGroupCredits, ErrorMessage = "Số tín chỉ phải chọn từ 1 đến 60.")]
    public int CreditsRequired { get; set; }

    [StringLength(ProgramRules.NoteMaxLength, ErrorMessage = "Ghi chú tối đa 500 ký tự.")]
    public string? Note { get; set; }
}
