namespace HoTroSinhVien.Common;

/// <summary>Quy tắc điểm và GPA (Module E). Công thức theo bản GPA-Nhaphockma.</summary>
public static class GradeRules
{
    /// <summary>Điểm quá trình = TP1 x 70% + TP2 x 30%.</summary>
    public const decimal Component1Weight = 0.7m;
    public const decimal Component2Weight = 0.3m;

    /// <summary>Điểm học phần = Điểm quá trình x 30% + Điểm thi x 70%.</summary>
    public const decimal ComponentWeight = 0.3m;
    public const decimal FinalExamWeight = 0.7m;

    /// <summary>Điểm thi dưới 2 là trượt dù điểm học phần đạt.</summary>
    public const decimal MinFinalExamScore = 2m;

    /// <summary>Mã điểm đặc biệt của Khảo thí: N100, N25... (thay cho điểm thi).</summary>
    public const string SpecialGradePattern = @"^N[0-9]{1,5}$";

    public const string SpecialGradeMessage = "Mã điểm đặc biệt có dạng N100, N25...";

    /// <summary>
    /// Môn có tên chứa các cụm này mặc định KHÔNG tính GPA (dùng cho môn cá nhân,
    /// môn trong danh mục thì theo cột counts_toward_gpa do Admin đặt).
    /// </summary>
    public static readonly string[] NonGpaKeywords = ["giáo dục thể chất", "giáo dục quốc phòng", "gdtc", "gdqp"];

    public static bool LooksNonGpa(string courseName)
    {
        var name = courseName.Trim().ToLowerInvariant();
        return NonGpaKeywords.Any(name.Contains);
    }
}

/// <summary>Trạng thái học một môn của sinh viên.</summary>
public static class StudyStatuses
{
    public const string Planned = "PLANNED";     // định học, chưa có điểm
    public const string Studying = "STUDYING";   // đang học / có điểm một phần / có mã N
    public const string Completed = "COMPLETED"; // đủ TP1, TP2, điểm thi
}
