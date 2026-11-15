using HoTroSinhVien.Common;
using HoTroSinhVien.Entities;

namespace HoTroSinhVien.Services.Grades;

/// <summary>Quy tắc chấm một môn và tính GPA, tách khỏi GpaService để kiểm thử riêng (không cần CSDL).</summary>
public static class GpaCalculator
{
    public static class Statuses
    {
        public const string Pending = "PENDING";     // chưa đủ điểm
        public const string Debt = "DEBT";           // có mã N: nợ môn
        public const string Unmapped = "UNMAPPED";   // điểm không nằm trong bảng quy đổi
        public const string Passed = "PASSED";
        public const string Failed = "FAILED";
    }

    /// <summary>Kết quả một môn. CountsInGpa: môn này có đưa vào phép tính GPA hay không (nếu môn được tính GPA).</summary>
    public sealed record Outcome(string Status, string? LetterGrade, decimal? Grade4, bool CountsInGpa)
    {
        public bool IsPassed => Status == Statuses.Passed;

        /// <summary>Môn đang nợ: có mã N hoặc trượt.</summary>
        public bool IsDebt => Status is Statuses.Debt or Statuses.Failed;
    }

    /// <summary>Chấm một môn theo quy chế KMA.</summary>
    /// <param name="courseScore">Điểm học phần (hệ 10, đã làm tròn 1 chữ số).</param>
    /// <param name="examScore">Điểm thi.</param>
    /// <param name="specialGradeCode">Mã điểm đặc biệt của Khảo thí (N100, N25...).</param>
    /// <param name="conversions">Bảng quy đổi điểm chữ / hệ 4.</param>
    public static Outcome Evaluate(decimal? courseScore, decimal? examScore, string? specialGradeCode,
        IReadOnlyList<GradeConversion> conversions)
    {
        // Mã N: nợ môn, tính 0 điểm vào GPA
        if (!string.IsNullOrWhiteSpace(specialGradeCode))
        {
            return new Outcome(Statuses.Debt, "F", 0m, true);
        }

        if (courseScore is not { } score || examScore is not { } exam)
        {
            return new Outcome(Statuses.Pending, null, null, false);
        }

        var conversion = conversions.FirstOrDefault(g => score >= g.MinScore && score <= g.MaxScore);
        if (conversion is null)
        {
            return new Outcome(Statuses.Unmapped, null, null, false);
        }

        // Điểm thi dưới 2 -> F (0 điểm hệ 4) dù điểm học phần quy đổi được D trở lên
        var examTooLow = exam < GradeRules.MinFinalExamScore;
        var failed = examTooLow || score < 4m || !conversion.IsPassed;
        return new Outcome(
            failed ? Statuses.Failed : Statuses.Passed,
            examTooLow ? "F" : conversion.LetterGrade,
            examTooLow ? 0m : conversion.GradePoint,
            true);
    }

    /// <summary>GPA hệ 4 = tổng (điểm hệ 4 x tín chỉ) / tổng tín chỉ, làm tròn 2 chữ số. Không có tín chỉ nào -> null.</summary>
    public static decimal? Average(IEnumerable<(decimal Grade4, int Credits)> courses)
    {
        var list = courses.Where(c => c.Credits > 0).ToList();
        var credits = list.Sum(c => c.Credits);
        if (credits == 0)
        {
            return null;
        }
        var points = list.Sum(c => c.Grade4 * c.Credits);
        return Math.Round(points / credits, 2, MidpointRounding.AwayFromZero);
    }
}
