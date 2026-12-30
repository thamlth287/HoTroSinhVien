using System.Text;
using System.Text.RegularExpressions;
using HoTroSinhVien.Common;
using HoTroSinhVien.Entities;

namespace HoTroSinhVien.Services.Grades;

/// <summary>
/// Quy tắc chấm một môn và tính GPA, tách khỏi GpaService để kiểm thử riêng (không cần CSDL).
/// Bản GPA v2 (ghép từ GPA-Nhaphockma 18/11/2026): ưu tiên điểm Khảo thí công bố, nhận các mã kết quả V, K, DC, TKD…
/// </summary>
public static partial class GpaCalculator
{
    public static class Statuses
    {
        public const string Pending = "PENDING";     // chưa đủ điểm / vắng thi chờ thi bù (V)
        public const string Debt = "DEBT";           // nợ môn: mã N…, TKD, DEBT
        public const string Unmapped = "UNMAPPED";   // điểm/mã không quy đổi được
        public const string Passed = "PASSED";
        public const string Failed = "FAILED";
    }

    /// <summary>Kết quả một môn. CountsInGpa: môn này có đưa vào phép tính GPA hay không (nếu môn được tính GPA).</summary>
    public sealed record Outcome(string Status, string? LetterGrade, decimal? Grade4, bool CountsInGpa)
    {
        /// <summary>Điểm học phần hiển thị: điểm Khảo thí nếu có, không thì điểm tự tính.</summary>
        public decimal? CourseScore { get; init; }

        public bool IsPassed => Status == Statuses.Passed;

        /// <summary>Môn đang nợ: có mã nợ hoặc trượt.</summary>
        public bool IsDebt => Status is Statuses.Debt or Statuses.Failed;
    }

    /// <summary>Dữ liệu điểm của một môn: phần SV tự nhập và phần Khảo thí công bố (nếu đã nhập PDF).</summary>
    public sealed record GradeInput(
        decimal? CourseScore,
        decimal? FinalExamScore,
        string? SpecialGradeCode,
        decimal? OfficialCourseScore = null,
        string? OfficialLetterGrade = null,
        string? OfficialResultCode = null,
        bool FromImport = false)
    {
        /// <summary>Có kết quả chính thức của Khảo thí.</summary>
        public bool IsOfficial => FromImport || OfficialCourseScore.HasValue || !string.IsNullOrWhiteSpace(OfficialLetterGrade);

        /// <summary>Mã kết quả đang áp dụng (mã Khảo thí ưu tiên hơn mã SV tự nhập), in hoa, Đ -> D.</summary>
        public string Code => NormalizeCode(OfficialResultCode ?? SpecialGradeCode);
    }

    /// <summary>Mã vắng thi, chờ thi bù: chưa tính trượt, chưa tính GPA.</summary>
    public const string WaitingCode = "V";

    public static string NormalizeCode(string? code) =>
        (code ?? string.Empty).Trim().ToUpperInvariant().Replace('Đ', 'D');

    /// <summary>Mã nợ môn: DEBT, TKD, TDK (không đủ điều kiện dự thi), N100, N25…</summary>
    public static bool IsDebtCode(string code) => code is "DEBT" or "TKD" or "TDK" || DebtCodeRegex().IsMatch(code);

    /// <summary>Mã trượt: K (không thi), DC (đình chỉ), NO_EXAM.</summary>
    public static bool IsFailCode(string code) => code is "K" or "DC" or "NO_EXAM";

    /// <summary>Chấm một môn chỉ có điểm SV tự nhập (giữ cho các chỗ gọi cũ).</summary>
    public static Outcome Evaluate(decimal? courseScore, decimal? examScore, string? specialGradeCode,
        IReadOnlyList<GradeConversion> conversions) =>
        Evaluate(new GradeInput(courseScore, examScore, specialGradeCode), conversions);

    /// <summary>Chấm một môn theo quy chế KMA.</summary>
    public static Outcome Evaluate(GradeInput input, IReadOnlyList<GradeConversion> conversions)
    {
        var code = input.Code;
        var official = input.IsOfficial;
        var shownScore = official ? input.OfficialCourseScore : input.CourseScore;
        var officialLetter = official ? NormalizeCode(input.OfficialLetterGrade) : string.Empty;

        // Vắng thi, chờ thi bù: chưa tính trượt hay GPA
        if (code == WaitingCode)
        {
            return new Outcome(Statuses.Pending, null, null, false) { CourseScore = shownScore };
        }

        // Nợ môn / trượt theo mã: F, 0 điểm, vẫn tính vào GPA
        if (IsDebtCode(code))
        {
            return new Outcome(Statuses.Debt, "F", 0m, true);
        }

        if (IsFailCode(code) || officialLetter == "I")
        {
            return new Outcome(Statuses.Failed, "F", 0m, true) { CourseScore = shownScore };
        }

        // Mã lạ chưa biết quy tắc
        if (code.Length > 0)
        {
            return new Outcome(Statuses.Unmapped, null, null, false) { CourseScore = shownScore };
        }

        if (official)
        {
            // Khảo thí đã công bố điểm chữ: quy đổi theo điểm chữ, không tính lại từ điểm thành phần
            var byLetter = conversions.FirstOrDefault(g =>
                string.Equals(g.LetterGrade.Trim(), officialLetter, StringComparison.OrdinalIgnoreCase));
            if (input.OfficialCourseScore is null || byLetter is null)
            {
                return new Outcome(Statuses.Unmapped, null, null, false) { CourseScore = shownScore };
            }

            return new Outcome(byLetter.IsPassed ? Statuses.Passed : Statuses.Failed,
                byLetter.LetterGrade, byLetter.GradePoint, true) { CourseScore = shownScore };
        }

        if (input.CourseScore is not { } score || input.FinalExamScore is not { } exam)
        {
            return new Outcome(Statuses.Pending, null, null, false);
        }

        var conversion = conversions.FirstOrDefault(g => score >= g.MinScore && score <= g.MaxScore);
        if (conversion is null)
        {
            return new Outcome(Statuses.Unmapped, null, null, false) { CourseScore = score };
        }

        // Điểm thi dưới 2 -> F (0 điểm hệ 4) dù điểm học phần quy đổi được D trở lên
        var examTooLow = exam < GradeRules.MinFinalExamScore;
        var failed = examTooLow || score < 4m || !conversion.IsPassed;
        return new Outcome(
            failed ? Statuses.Failed : Statuses.Passed,
            examTooLow ? "F" : conversion.LetterGrade,
            examTooLow ? 0m : conversion.GradePoint,
            true) { CourseScore = score };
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

    [GeneratedRegex(@"^N\d+$")]
    private static partial Regex DebtCodeRegex();
}

/// <summary>
/// Mặc định giữ cách chọn theo tên của bản GPA-Nhaphockma. Khi cấu hình BR-02, ưu tiên mã môn.
/// Lần học đang vắng thi chờ thi bù (V) không thay lần học trước; nếu chỉ có lần V thì vẫn giữ để hiện "chờ thi bù".
/// </summary>
public static class CourseAttemptRules
{
    public enum Policy { LegacyLatest, Latest, Highest }

    public static Policy Read(IConfiguration? config) => config?["Gpa:AttemptPolicy"]?.Trim().ToUpperInvariant() switch
    {
        null or "" or "LEGACYLATEST" => Policy.LegacyLatest,
        "LATEST" => Policy.Latest,
        "HIGHEST" => Policy.Highest,
        _ => throw new InvalidOperationException("Gpa:AttemptPolicy phải là LegacyLatest, Latest hoặc Highest.")
    };

    public static string Key(IAttempt row, Policy policy) =>
        policy != Policy.LegacyLatest && !string.IsNullOrWhiteSpace(row.CourseCode)
            ? "code:" + NameKey(row.CourseCode) : "name:" + NameKey(row.CourseName);

    /// <summary>Khoá so môn: tên môn chuẩn hoá (bỏ khoảng trắng thừa, in hoa) — bảng điểm Khảo thí chỉ chắc chắn có tên môn.</summary>
    public static string NameKey(string? name) =>
        string.Join(' ', (name ?? string.Empty).Normalize(NormalizationForm.FormC)
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)).ToUpperInvariant();

    /// <summary>Một lần học của một môn.</summary>
    public interface IAttempt
    {
        string? CourseCode => null;
        string CourseName { get; }
        /// <summary>Thứ tự thời gian của học kỳ (ngày bắt đầu).</summary>
        DateOnly SemesterStart { get; }
        string SemesterName { get; }
        DateTime UpdatedAt { get; }
        long Id { get; }
        /// <summary>Mã kết quả đang áp dụng (đã chuẩn hoá).</summary>
        string Code { get; }
    }

    /// <summary>Chọn lần học được tính cho mỗi môn; trả kèm số lần học của môn đó.</summary>
    public static IOrderedEnumerable<T> NewestFirst<T>(IEnumerable<T> attempts) where T : IAttempt =>
        attempts.OrderByDescending(r => r.SemesterStart)
            .ThenByDescending(r => r.SemesterName,StringComparer.Ordinal)
            .ThenByDescending(r => r.UpdatedAt).ThenByDescending(r => r.Id);

    public static List<(T Attempt, int Attempts)> SelectLatest<T>(IEnumerable<T> rows) where T : IAttempt =>
        Select(rows, Policy.LegacyLatest, _ => null);

    public static List<(T Attempt, int Attempts)> Select<T>(IEnumerable<T> rows, Policy policy,
        Func<T,decimal?> grade4) where T : IAttempt =>
        rows.GroupBy(r => Key(r, policy))
            .Select(g =>
            {
                var ordered = NewestFirst(g).ToList();
                var eligible = ordered.Where(r => r.Code != GpaCalculator.WaitingCode);
                // Sắp xếp ổn định, ưu tiên lần gần nhất khi bằng điểm.
                if (policy == Policy.Highest) eligible = eligible.OrderByDescending(grade4);
                var chosen = eligible.DefaultIfEmpty(ordered[0]).First();
                return (chosen, ordered.Count);
            })
            .ToList();
}
