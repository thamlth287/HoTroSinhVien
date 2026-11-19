namespace HoTroSinhVien.Entities;

/// <summary>Một lần Quản trị viên tải file PDF điểm của Khảo thí lên (bảng grade_import_batches).</summary>
public class GradeImportBatch
{
    public long GradeImportBatchId { get; set; }

    public string FileName { get; set; } = string.Empty;

    /// <summary>SHA-256 của file: cùng một file không nhập 2 lần.</summary>
    public string FileSha256 { get; set; } = string.Empty;

    public int SemesterId { get; set; }

    /// <summary>ORIGINAL (thi lần đầu) | RETAKE (thi lại).</summary>
    public string ImportType { get; set; } = string.Empty;

    /// <summary>DRAFT | VALIDATED | IMPORTED.</summary>
    public string Status { get; set; } = string.Empty;

    /// <summary>Quản trị viên tải file lên.</summary>
    public string CreatedBy { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; }

    public DateTime? ImportedAt { get; set; }

    public string? ErrorMessage { get; set; }

    /// <summary>Chống 2 yêu cầu sửa cùng lúc (optimistic concurrency).</summary>
    public byte[] RowVersion { get; set; } = [];

    public Semester Semester { get; set; } = null!;

    public User Creator { get; set; } = null!;

    public List<GradeImportRow> Rows { get; set; } = [];
}
