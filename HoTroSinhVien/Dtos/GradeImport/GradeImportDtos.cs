using System.ComponentModel.DataAnnotations;

namespace HoTroSinhVien.Dtos.GradeImport;

/// <summary>Tóm tắt một đợt nhập PDF.</summary>
public class GradeImportBatchItem
{
    public long Id { get; set; }
    public string FileName { get; set; } = string.Empty;
    public int SemesterId { get; set; }
    public string SemesterName { get; set; } = string.Empty;
    /// <summary>ORIGINAL (bảng điểm gốc) | RETAKE (thi lại) | CORRECTION (phúc khảo, đính chính).</summary>
    public string ImportType { get; set; } = string.Empty;
    /// <summary>DRAFT (còn dòng lỗi) | VALIDATED (sẵn sàng ghi) | IMPORTED (đã ghi điểm).</summary>
    public string Status { get; set; } = string.Empty;
    public string CreatedBy { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public DateTime? ImportedAt { get; set; }
    public int TotalRows { get; set; }
    public int ValidRows { get; set; }
    public int InvalidRows { get; set; }
    /// <summary>Dòng của SV chưa có tài khoản (hoặc chưa xác thực email): chờ SV tạo tài khoản.</summary>
    public int WaitingRows { get; set; }
    /// <summary>Dòng chưa ghi của SV chưa có tài khoản đã xác thực (trước khi ghi điểm).</summary>
    public int NoAccountRows { get; set; }
    public int ImportedRows { get; set; }
    public int SkippedRows { get; set; }
}

/// <summary>Một dòng điểm đọc từ PDF.</summary>
public class GradeImportRowItem
{
    public long Id { get; set; }
    public int Page { get; set; }
    public int RowNumber { get; set; }
    public string StudentCode { get; set; } = string.Empty;
    public string? StudentName { get; set; }
    public string? ClassName { get; set; }
    /// <summary>SV đã có tài khoản đã xác thực: ghi điểm ngay; false = lưu chờ.</summary>
    public bool HasAccount { get; set; }
    public string? CourseCode { get; set; }
    public string CourseName { get; set; } = string.Empty;
    public int? Credits { get; set; }
    /// <summary>Môn chưa có trong danh mục: khi ghi điểm sẽ thêm vào danh mục.</summary>
    public bool NewCourse { get; set; }
    public decimal? TP1 { get; set; }
    public decimal? TP2 { get; set; }
    public decimal? FinalExam { get; set; }
    /// <summary>Phúc khảo: điểm thi lần 1 (trước phúc khảo).</summary>
    public decimal? ExamBeforeReview { get; set; }
    public decimal? CourseScore { get; set; }
    public string? LetterGrade { get; set; }
    public string? ResultCode { get; set; }
    /// <summary>VALID | INVALID | WAITING | IMPORTED | SKIPPED.</summary>
    public string Status { get; set; } = string.Empty;
    /// <summary>Lỗi (INVALID) hoặc ghi chú (SKIPPED).</summary>
    public string? Note { get; set; }
}

public class GradeImportDetailResponse
{
    public GradeImportBatchItem Batch { get; set; } = new();
    /// <summary>Cảnh báo khi đọc PDF (trang bỏ qua...).</summary>
    public List<string> Warnings { get; set; } = [];
    /// <summary>Tổng số dòng khớp bộ lọc (danh sách Rows tối đa 500 dòng).</summary>
    public int RowsTotal { get; set; }
    public List<GradeImportRowItem> Rows { get; set; } = [];
}

/// <summary>GET /api/admin/grade-imports/{id}?status=&amp;q=</summary>
public class GradeImportRowQuery
{
    [RegularExpression("^(VALID|INVALID|WAITING|IMPORTED|SKIPPED)$", ErrorMessage = "Trạng thái không hợp lệ.")]
    public string? Status { get; set; }

    /// <summary>Tìm theo mã SV, tên SV hoặc tên môn.</summary>
    [StringLength(100)]
    public string? Q { get; set; }
}

public class GradeImportCommitRequest
{
    /// <summary>true: bỏ qua các dòng lỗi, ghi các dòng hợp lệ.</summary>
    public bool SkipInvalid { get; set; }
}

public record GradeImportCommitResponse(
    string Message, int ImportedRows, int WaitingRows, int SkippedRows, int NewCourses);
