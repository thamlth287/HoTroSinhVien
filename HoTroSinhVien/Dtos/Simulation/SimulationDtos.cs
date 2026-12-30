using System.ComponentModel.DataAnnotations;
using HoTroSinhVien.Common;
using HoTroSinhVien.Dtos.Gpa;

namespace HoTroSinhVien.Dtos.Simulation;

/// <summary>Thêm / sửa một môn trong bảng giả lập.</summary>
public class SaveSimulationCourseRequest
{
    [Required(ErrorMessage = "Vui lòng nhập tên môn.")]
    [StringLength(CourseRules.NameMaxLength, ErrorMessage = "Tên môn không quá 200 ký tự.")]
    public string CourseName { get; set; } = string.Empty;

    [StringLength(CourseRules.CodeMaxLength, ErrorMessage = "Mã môn không quá 20 ký tự.")]
    public string? CourseCode { get; set; }

    [Range(CourseRules.MinCredits, CourseRules.MaxCredits, ErrorMessage = "Số tín chỉ phải từ 1 đến 15.")]
    public byte Credits { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Vui lòng chọn học kỳ.")]
    public int SemesterId { get; set; }

    [Range(0d, 10d, ErrorMessage = "Điểm TP1 phải từ 0 đến 10.")]
    public decimal? ComponentScore1 { get; set; }

    [Range(0d, 10d, ErrorMessage = "Điểm TP2 phải từ 0 đến 10.")]
    public decimal? ComponentScore2 { get; set; }

    [Range(0d, 10d, ErrorMessage = "Điểm thi phải từ 0 đến 10.")]
    public decimal? FinalExamScore { get; set; }

    /// <summary>Mã kết quả: N25, TKD, K, DC… (để trống nếu có điểm).</summary>
    [StringLength(20, ErrorMessage = "Mã kết quả không quá 20 ký tự.")]
    public string? ResultCode { get; set; }

    public bool IncludeInGpa { get; set; } = true;

    /// <summary>Bản ghi đang sửa (lấy từ dashboard); bắt buộc khi sửa.</summary>
    public string? RowVersion { get; set; }
}

/// <summary>Phiên bản bảng giả lập (lấy từ dashboard) để chống ghi đè khi mở 2 tab.</summary>
public class SimulationVersionRequest
{
    [Required(ErrorMessage = "Thiếu phiên bản dữ liệu. Tải lại trang.")]
    public string RowVersion { get; set; } = string.Empty;
}

public class SaveSimulationTargetRequest : SimulationVersionRequest
{
    [Range(0d, 4d, ErrorMessage = "GPA mục tiêu phải từ 0 đến 4.")]
    public decimal TargetGpa { get; set; }
}

/// <summary>Một thay đổi trong bản nháp: id &gt; 0 sửa/xoá môn đang có, id &lt; 0 thêm môn mới.</summary>
public class SimulationDraftChange
{
    public long Id { get; set; }

    public bool Delete { get; set; }

    public SaveSimulationCourseRequest? Course { get; set; }
}

/// <summary>Nhiều thay đổi xem trước / lưu một lần.</summary>
public class SimulationDraftRequest : SimulationVersionRequest
{
    [Required]
    [MaxLength(SimulationRules.MaxCourses * 2, ErrorMessage = "Quá nhiều thay đổi trong một lần lưu.")]
    public List<SimulationDraftChange> Changes { get; set; } = [];
}

public class SimulationResetRequest : SimulationVersionRequest
{
    /// <summary>Phải là true: xoá mọi chỉnh sửa, chép lại bảng điểm thật.</summary>
    public bool ConfirmReset { get; set; }
}

/// <summary>Một môn trong bảng giả lập.</summary>
public class SimulationCourseResult
{
    public long SimulationCourseId { get; set; }

    /// <summary>Môn chép từ bảng điểm thật; null = môn dự kiến.</summary>
    public long? SourceStudentCourseId { get; set; }

    public string? CourseCode { get; set; }
    public string CourseName { get; set; } = string.Empty;
    public int? Credits { get; set; }
    public int SemesterId { get; set; }
    public string AcademicYear { get; set; } = string.Empty;
    public byte TermNo { get; set; }
    public decimal? TP1 { get; set; }
    public decimal? TP2 { get; set; }
    public decimal? ComponentScore { get; set; }
    public decimal? FinalExam { get; set; }
    public decimal? CourseScore { get; set; }
    public string? LetterGrade { get; set; }
    public decimal? Grade4 { get; set; }
    public string Status { get; set; } = "PENDING";
    public string? ResultCode { get; set; }
    public bool IncludeInGpa { get; set; }
    public int Attempts { get; set; } = 1;
    public string RowVersion { get; set; } = string.Empty;

    /// <summary>Môn chép từ bảng điểm thật: không xoá được, không đổi tên / tín chỉ / học kỳ.</summary>
    public bool FromTranscript { get; set; }

    /// <summary>Môn thật đã có kết quả (điểm thi, điểm học phần, điểm chữ hoặc mã): khoá cả dòng.</summary>
    public bool Locked { get; set; }

    /// <summary>Môn thật đang học: điểm TP1 / TP2 đã có thì khoá, chỉ thử điểm còn trống.</summary>
    public bool LockedTP1 { get; set; }
    public bool LockedTP2 { get; set; }
}

public sealed record SimulationPendingCourse(
    long SimulationCourseId,
    string CourseName,
    int Credits
);


/// <summary>Tính điểm trung bình cần đạt cho các môn chưa có điểm để chạm GPA mục tiêu.</summary>
public class SimulationGoal
{
    public decimal TargetGpa { get; set; }

    /// <summary>Tín chỉ đã có điểm (tính GPA).</summary>
    public int KnownCredits { get; set; }
    
    public decimal KnownWeightedPoints { get; set; }

    public List<GoalCourse> Courses { get; set; } = [];
    public List<SimulationPendingCourse> PendingCourses { get; set; } = [];

    /// <summary>Tín chỉ chưa có điểm (môn dự kiến, đang học).</summary>
    public int PendingCredits { get; set; }

    /// <summary>false khi còn môn thiếu tín chỉ hoặc điểm không quy đổi được: chưa tính được điểm cần đạt.</summary>
    public bool Reliable { get; set; }

    public decimal? CurrentGpa { get; set; }

    /// <summary>Điểm hệ 4 trung bình cần đạt ở các môn chưa có điểm.</summary>
    public decimal? RequiredAverage { get; set; }

    /// <summary>null = chưa tính được (không còn môn chưa có điểm, hoặc chưa tin cậy).</summary>
    public bool? Achievable { get; set; }

    public bool AlreadyMet { get; set; }

    public List<GradeScaleItem> GradeScales { get; set; } = [];
}

public record GoalCourse(long SimulationCourseId, long? SourceStudentCourseId, string? Code,
    string Name, int? Credits, string Status, decimal? Grade4, bool IncludeInGpa, string Semester);

public record GradeScaleItem(string LetterGrade, decimal GradePoint, bool IsPassed, decimal MinScore);

/// <summary>GET /api/simulation/dashboard, POST /api/simulation/preview.</summary>
public class SimulationDashboardResponse
{
    public long PlanId { get; set; }
    public decimal TargetGpa { get; set; }

    /// <summary>Phiên bản bảng giả lập, gửi kèm khi lưu mục tiêu / bản nháp / khôi phục.</summary>
    public string RowVersion { get; set; } = string.Empty;

    /// <summary>Lần chép bảng điểm thật gần nhất.</summary>
    public DateTime? CopiedAt { get; set; }

    public GpaSummary Summary { get; set; } = new();
    public SimulationGoal Goal { get; set; } = new();
    public List<SimulationCourseResult> Courses { get; set; } = [];
}

/// <summary>Kết quả tạo bảng giả lập.</summary>
public record SimulationInitResponse(string Message, long PlanId, int TotalCourses, bool AlreadyExists);

/// <summary>Kết quả thêm / sửa một môn giả lập.</summary>
public record SimulationCourseSavedResponse(string Message, long SimulationCourseId, string RowVersion);

public record SimulationTargetResponse(string Message, decimal TargetGpa, string RowVersion);
