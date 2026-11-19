namespace HoTroSinhVien.Entities;

/// <summary>Nhật ký mỗi lần điểm chính thức của một môn bị nhập/sửa từ PDF (bảng grade_change_logs).</summary>
public class GradeChangeLog
{
    public long GradeChangeLogId { get; set; }

    public long StudentCourseId { get; set; }

    public long GradeImportBatchId { get; set; }

    /// <summary>IMPORT | CORRECTION | RETAKE.</summary>
    public string ChangeType { get; set; } = string.Empty;

    /// <summary>Điểm trước khi đổi (JSON); null = môn mới thêm.</summary>
    public string? BeforeJson { get; set; }

    public string AfterJson { get; set; } = "{}";

    public DateTime ChangedAt { get; set; }

    public StudentCourse StudentCourse { get; set; } = null!;

    public GradeImportBatch Batch { get; set; } = null!;
}
