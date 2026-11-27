using System.Text.RegularExpressions;
using HoTroSinhVien.Common;

namespace HoTroSinhVien.Services.Grades.Import;

/// <summary>Chọn môn trong danh mục cho dòng PDF KHÔNG ghi mã (bảng điểm từ 2024-2025 chỉ có "Môn thi: tên").
/// Môn chung nhiều ngành thường có nhiều mã cùng tên (VD Toán rời rạc của AT, CT, DT): chọn theo ngành của SV
/// (2 chữ đầu mã SV: AT / CT / DT) theo KẾ HOẠCH GIẢNG DẠY (người dùng chốt 27/11/2026), thứ tự ưu tiên:
/// 1. Môn thuộc chương trình đào tạo SV đã chọn (student_profiles.program_id).
/// 2. Môn thuộc chương trình đào tạo của ngành SV. VD Toán rời rạc: CT, DT -> B701502; AT -> CBTT6.
///    Các chuyên ngành của một ngành ghi mã khác nhau -> hoà, xét tiếp.
/// 3. Mã kế hoạch giảng dạy mang ngành: A7xxxxx (ATTT), C7xxxxx (CNTT), D7xxxxx (ĐTVT).
/// 4. Lịch sử: môn đã được ghi cho nhiều SV cùng ngành nhất ở các đợt nhập trước.
/// 5. Mã lịch học bắt đầu bằng AT/CT/DT (yếu nhất: "AT" trong ATCBTT6 dùng chung cho mọi ngành).
/// Không phân biệt được thì báo lỗi, không đoán.</summary>
public static partial class CourseMajorMatcher
{
    public const string It = "CT";
    public const string Security = "AT";
    public const string Electronics = "DT";

    /// <summary>Một môn ứng viên. ProgramMajors: ngành của các chương trình có môn này; ProgramIds: các chương trình có môn này;
    /// History: số dòng đã ghi theo ngành SV.</summary>
    public sealed record Candidate(
        int CourseId,
        string? Code,
        string Name,
        byte? Credits,
        IReadOnlyCollection<string> ProgramMajors,
        IReadOnlyDictionary<string, int> History,
        IReadOnlyCollection<int>? ProgramIds = null);

    /// <summary>Ngành của SV theo mã: "AT170101" -> AT.</summary>
    public static string? MajorOfStudent(string studentCode)
    {
        var prefix = studentCode.Length >= 2 ? studentCode[..2].ToUpperInvariant() : string.Empty;
        return prefix is Security or It or Electronics ? prefix : null;
    }

    /// <summary>Ngành theo mã kế hoạch giảng dạy A7/C7/D7xxxxx; mã môn chung B7xxxxx và mã kiểu khác -> null.</summary>
    public static string? MajorOfPlanCode(string? code)
    {
        var m = PlanCodeRegex().Match((code ?? string.Empty).Trim().ToUpperInvariant());
        return m.Success ? m.Groups[1].Value switch { "A" => Security, "C" => It, "D" => Electronics, _ => null } : null;
    }

    /// <summary>2 chữ đầu mã lịch học nếu là AT/CT/DT (VD CTCTKM9 -> CT). Chỉ là gợi ý yếu.</summary>
    public static string? MajorOfSchedulePrefix(string? code)
    {
        var c = (code ?? string.Empty).Trim().ToUpperInvariant();
        return c.Length >= 2 && c[..2] is Security or It or Electronics ? c[..2] : null;
    }

    /// <summary>Ngành của chương trình đào tạo theo tên sheet / dòng tiêu đề của file kế hoạch giảng dạy.</summary>
    public static string? MajorOfProgram(string name, string? note)
    {
        var text = CourseRules.NameKey($"{name} {note}");
        if (text.Contains("7480202") || text.Contains("attt") || text.Contains("an toàn thông tin")) return Security;
        if (text.Contains("7520207") || text.Contains("đtvt") || text.Contains("điện tử")) return Electronics;
        if (text.Contains("7480201") || text.Contains("cntt") || text.Contains("công nghệ thông tin")
            || text.Contains("ttnt") || text.Contains("ktpm") || text.Contains("trí tuệ nhân tạo") || text.Contains("phần mềm")) return It;
        return null;
    }

    public static Candidate? Choose(IReadOnlyList<Candidate> candidates, string studentCode, out string? problem) =>
        Choose(candidates, studentCode, null, out problem);

    /// <summary>Chọn môn cho một dòng điểm; studentProgramId là chương trình SV đã chọn (null nếu chưa chọn).</summary>
    public static Candidate? Choose(IReadOnlyList<Candidate> candidates, string studentCode, int? studentProgramId, out string? problem)
    {
        problem = null;
        if (candidates.Count == 0)
        {
            problem = "PDF không ghi mã học phần và danh mục chưa có môn cùng tên. Thêm môn (mã, số TC) ở trang Môn học rồi bấm Kiểm tra lại.";
            return null;
        }

        IReadOnlyList<Candidate> pick = candidates;
        if (pick.Count > 1 && pick.Any(c => c.Credits is not null))
        {
            pick = pick.Where(c => c.Credits is not null).ToList();
        }
        if (pick.Count == 1)
        {
            return pick[0];
        }

        var major = MajorOfStudent(studentCode);
        if (major is not null)
        {
            // Thứ tự ưu tiên: chương trình của SV > chương trình của ngành > mã kế hoạch mang ngành > lịch sử > tiền tố mã lịch học
            var ranked = pick
                .Select(c => (Candidate: c,
                    Key: (Own: studentProgramId is { } own && c.ProgramIds?.Contains(own) == true ? 1 : 0,
                          Program: c.ProgramMajors.Contains(major) ? 1 : 0,
                          Plan: MajorOfPlanCode(c.Code) == major ? 1 : 0,
                          History: c.History.GetValueOrDefault(major),
                          Prefix: MajorOfSchedulePrefix(c.Code) == major ? 1 : 0)))
                .OrderByDescending(x => x.Key.Own).ThenByDescending(x => x.Key.Program).ThenByDescending(x => x.Key.Plan)
                .ThenByDescending(x => x.Key.History).ThenByDescending(x => x.Key.Prefix)
                .ToList();
            var best = ranked[0].Key;
            var hasSignal = best.Own > 0 || best.Program > 0 || best.Plan > 0 || best.History > 0 || best.Prefix > 0;
            if (hasSignal && ranked[1].Key != best)
            {
                return ranked[0].Candidate;
            }
            // Nhiều môn cùng hạng: thu hẹp danh sách báo lỗi về các môn đó
            if (hasSignal)
            {
                pick = ranked.Where(x => x.Key == best).Select(x => x.Candidate).ToList();
            }
        }

        problem = $"PDF không ghi mã học phần, danh mục có {pick.Count} môn cùng tên ({string.Join(", ", pick.Select(c => c.Code ?? "chưa mã"))}) "
                  + $"và không xác định được môn nào dành cho ngành {major ?? "của SV"}. Gộp hoặc đổi tên môn ở trang Môn học rồi bấm Kiểm tra lại.";
        return null;
    }

    [GeneratedRegex(@"^([ABCD])7\d{5}$")]
    private static partial Regex PlanCodeRegex();
}
