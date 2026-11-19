namespace HoTroSinhVien.Common;

/// <summary>Quy tắc nhập điểm chính thức từ file PDF của Khảo thí (Quản trị viên).</summary>
public static class GradeImportRules
{
    /// <summary>File PDF tối đa 50 MB (bảng điểm cả khoá có thể vài trăm trang).</summary>
    public const long MaxFileBytes = 50_000_000;

    public const int FileNameMaxLength = 255;

    public const int ErrorMaxLength = 4000;

    /// <summary>Loại đợt nhập: thi lần đầu hay thi lại.</summary>
    public static class Types
    {
        public const string Original = "ORIGINAL";
        public const string Retake = "RETAKE";
    }

    /// <summary>Trạng thái đợt nhập: DRAFT (còn lỗi) -> VALIDATED (đủ điều kiện) -> IMPORTED (đã ghi điểm).</summary>
    public static class Statuses
    {
        public const string Draft = "DRAFT";
        public const string Validated = "VALIDATED";
        public const string Imported = "IMPORTED";
    }

    /// <summary>Trạng thái từng dòng trong đợt nhập.</summary>
    public static class RowStatuses
    {
        public const string Pending = "PENDING";
        public const string Valid = "VALID";
        public const string Invalid = "INVALID";
        public const string Skipped = "SKIPPED";
        public const string Imported = "IMPORTED";
    }

    /// <summary>Loại thay đổi ghi vào nhật ký điểm.</summary>
    public static class ChangeTypes
    {
        public const string Import = "IMPORT";
        public const string Correction = "CORRECTION";
        public const string Retake = "RETAKE";
    }
}

/// <summary>Quy tắc bảng giả lập GPA của sinh viên.</summary>
public static class SimulationRules
{
    public const decimal DefaultTargetGpa = 3.2m;

    public const decimal MinTargetGpa = 0m;

    public const decimal MaxTargetGpa = 4m;

    /// <summary>Bảng giả lập tối đa 200 môn (cả khoá KMA khoảng 60-70 môn).</summary>
    public const int MaxCourses = 200;
}
