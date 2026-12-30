namespace HoTroSinhVien.Dtos.Gpa;

// Giữ NGUYÊN tên thuộc tính như bản GPA-Nhaphockma để frontend (wwwroot/gpa) chạy không phải sửa.

/// <summary>Thống kê GPA của sinh viên (theo bộ lọc năm học/kỳ nếu có).</summary>
public class GpaSummary
{
    /// <summary>GPA hệ 4, làm tròn 2 chữ số; null khi chưa có môn nào tính được.</summary>
    public decimal? Gpa4 { get; set; }

    public int RegisteredCredits { get; set; }

    public int EarnedCredits { get; set; }

    public int DebtCredits { get; set; }

    /// <summary>Tổng tín chỉ đã đưa vào mẫu số GPA.</summary>
    public int GpaCredits { get; set; }

    /// <summary>Số môn chưa biết số tín chỉ (môn danh mục Admin chưa nhập tín chỉ).</summary>
    public int MissingCreditCourses { get; set; }

    public int TotalCourses { get; set; }

    public string? AcademicYear { get; set; }

    public byte? TermNo { get; set; }
}

/// <summary>Kết quả từng môn trong bảng điểm.</summary>
public class GpaCourseResult
{
    public long StudentCourseId { get; set; }

    /// <summary>Môn trong danh mục; null = môn cá nhân của sinh viên.</summary>
    public int? CourseId { get; set; }

    public int SemesterId { get; set; }

    public string CourseName { get; set; } = string.Empty;

    public string? CourseCode { get; set; }

    public int? Credits { get; set; }

    /// <summary>"2025-2026", tách từ tên học kỳ 2025_2026_1.</summary>
    public string AcademicYear { get; set; } = string.Empty;

    public byte TermNo { get; set; }

    public decimal? TP1 { get; set; }

    public decimal? TP2 { get; set; }

    /// <summary>Điểm quá trình = TP1 x 0,7 + TP2 x 0,3.</summary>
    public decimal? ComponentScore { get; set; }

    public decimal? FinalExam { get; set; }

    /// <summary>Điểm học phần = ĐQT x 0,3 + Thi x 0,7.</summary>
    public decimal? CourseScore { get; set; }

    public string? LetterGrade { get; set; }

    public decimal? Grade4 { get; set; }

    /// <summary>Mã kết quả đang áp dụng: N100, N25 (SV nhập) hoặc V, K, DC, TKD… (Khảo thí).</summary>
    public string? SpecialGradeCode { get; set; }

    /// <summary>Có kết quả chính thức của Khảo thí (nhập từ PDF): SV không tự sửa điểm môn này.</summary>
    public bool IsOfficial { get; set; }

    /// <summary>Kết quả của đợt thi lại.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool WaitingForExam { get; set; }
    // Distinct subject, even when multiple attempts exist.
    public bool HasRepeatHistory { get; set; }
    public bool IsRetakeResult { get; set; }

    /// <summary>Số lần học môn này; lớn hơn 1 = học lại, chỉ lần mới nhất được tính.</summary>
    public int Attempts { get; set; } = 1;

    /// <summary>PASSED, FAILED, DEBT, PENDING, UNMAPPED.</summary>
    public string Status { get; set; } = "PENDING";

    public bool IncludeInGpa { get; set; }
}

/// <summary>GET /api/gpa/dashboard</summary>
public class GpaDashboardResponse
{
    public GpaSummary Summary { get; set; } = new();

    public List<GpaCourseResult> Courses { get; set; } = new();
}

/// <summary>Một học kỳ cho bộ lọc năm học / kỳ.</summary>
public record GpaSemesterItem(int SemesterId, string AcademicYear, byte TermNo);
