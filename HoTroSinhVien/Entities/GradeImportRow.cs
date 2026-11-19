namespace HoTroSinhVien.Entities;

/// <summary>Một dòng điểm đọc từ PDF Khảo thí, chờ đối chiếu trước khi ghi vào bảng điểm (bảng grade_import_rows).</summary>
public class GradeImportRow
{
    public long GradeImportRowId { get; set; }

    public long GradeImportBatchId { get; set; }

    public int PageNumber { get; set; }

    public int RowNumber { get; set; }

    /// <summary>Mã SV in trong PDF.</summary>
    public string StudentCode { get; set; } = string.Empty;

    public string? StudentName { get; set; }

    public string? ClassName { get; set; }

    public string? CourseCode { get; set; }

    public string CourseName { get; set; } = string.Empty;

    public byte? Credits { get; set; }

    public decimal? ComponentScore1 { get; set; }

    public decimal? ComponentScore2 { get; set; }

    public decimal? FinalExamScore { get; set; }

    public decimal? CourseScore { get; set; }

    public string? LetterGrade { get; set; }

    /// <summary>Mã kết quả của Khảo thí: N25, V, K, DC, TKD…</summary>
    public string? ResultCode { get; set; }

    /// <summary>Tài khoản SV khớp mã SV (null = SV chưa có tài khoản).</summary>
    public string? MatchedStudentId { get; set; }

    public int? MatchedCourseId { get; set; }

    /// <summary>PENDING | VALID | INVALID | SKIPPED | IMPORTED.</summary>
    public string Status { get; set; } = string.Empty;

    /// <summary>Dữ liệu đọc được từ PDF (JSON) để đối chiếu lại.</summary>
    public string RawDataJson { get; set; } = "{}";

    public string? ValidationErrors { get; set; }

    public GradeImportBatch Batch { get; set; } = null!;

    public User? MatchedStudent { get; set; }

    public Course? MatchedCourse { get; set; }
}
