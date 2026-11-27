using System.Globalization;
using System.Text.RegularExpressions;
using HoTroSinhVien.Common;
using HoTroSinhVien.Dtos.Programs;
using HoTroSinhVien.Services.Import;

namespace HoTroSinhVien.Services.Programs;

/// <summary>Đọc file "Kế hoạch giảng dạy theo kỳ": mỗi sheet có cột Học kỳ, Mã HP, Tên học phần, Số TC, Loại là một chương trình.
/// Sheet không có các cột đó (Tổng hợp, Nhật ký sửa...) bị bỏ qua.
/// Loại: "Bắt buộc" = môn bắt buộc; "Tự chọn" = dòng NHÓM (không phải môn, Số TC = số TC phải chọn);
/// "Phương án tự chọn" (dòng ↳) = môn thuộc nhóm tự chọn ngay phía trên.
/// Cột Định hướng "Làm đồ án TN" / "Thi tốt nghiệp" = hướng tốt nghiệp; dòng "Tổng học kỳ" có "Tài liệu ghi: N TC" dùng để đối chiếu.
/// Không đụng CSDL -> kiểm thử được riêng.</summary>
public static partial class ProgramSheetParser
{
    private const int HeaderSearchRows = 20;

    private static readonly string[] SemesterHeaders = ["hocky", "hk", "ky"];
    private static readonly string[] OrderHeaders = ["tt", "stt"];
    private static readonly string[] CodeHeaders = ["mahp", "mahocphan", "mamon", "mamonhoc"];
    private static readonly string[] NameHeaders = ["tenhp", "tenhocphan", "tenmon", "tenmonhoc"];
    private static readonly string[] CreditHeaders = ["sotc", "sotinchi", "tinchi", "tc"];
    private static readonly string[] TypeHeaders = ["loai", "loaihocphan"];
    private static readonly string[] NoteHeaders = ["ghichu"];

    public sealed class Group
    {
        public required int Row { get; init; }
        public required byte SemesterNo { get; init; }
        public required string Title { get; init; }
        public string? GroupCode { get; init; }
        public required byte CreditsRequired { get; init; }
        public string? Note { get; init; }
        /// <summary>Nhóm "chọn 1": mỗi môn trong nhóm có số TC bằng số TC của nhóm.</summary>
        public bool ChooseOne { get; init; }
        public int OptionCount { get; set; }
    }

    /// <summary>Một môn của chương trình (bắt buộc hoặc phương án của nhóm). Code = null: chưa có mã.</summary>
    public sealed record Entry(int Row, byte SemesterNo, string? Code, string Name, byte? Credits, Group? Group, string? Track);

    public sealed record Total(int Row, byte SemesterNo, string? Track, int Expected);

    public sealed record Program(string Sheet, string Name, string? Note, List<Entry> Entries, List<Group> Groups, List<Total> Totals);

    public sealed record Result(List<Program> Programs, List<ProgramImportIssue> Errors, List<ProgramImportIssue> Warnings, List<string> Skipped);

    private sealed record Columns(int Header, int Semester, int? Order, int Code, int Name, int Credits, int Type, int? Track, int? Note);

    public static Result Parse(IEnumerable<ExcelSheet> sheets)
    {
        var programs = new List<Program>();
        var errors = new List<ProgramImportIssue>();
        var warnings = new List<ProgramImportIssue>();
        var skipped = new List<string>();

        foreach (var sheet in sheets)
        {
            var columns = FindHeader(sheet.Rows);
            if (columns is null)
            {
                skipped.Add(sheet.Name);
                continue;
            }
            programs.Add(ParseSheet(sheet, columns, errors, warnings));
        }

        return new Result(programs, errors, warnings, skipped);
    }

    /// <summary>Bỏ "↳" và khoảng trắng đầu dòng của tên phương án tự chọn.</summary>
    public static string CleanName(string name) => CourseRules.NormalizeName(name.Replace("↳", " "));

    /// <summary>"Giáo dục thể chất 3" -> "Giáo dục thể chất"; tên không có số cuối giữ nguyên.</summary>
    public static string BaseName(string name)
    {
        var match = TrailingNumberRegex().Match(name);
        return match.Success ? match.Groups[1].Value.Trim() : name;
    }

    public static string? TrackOf(string? text) => ExcelTableReader.NormalizeHeader(text) switch
    {
        "lamdoantn" or "lamdoantotnghiep" or "doantotnghiep" => ProgramRules.Tracks.Thesis,
        "thitotnghiep" or "thitn" => ProgramRules.Tracks.Exam,
        _ => null
    };

    private static Program ParseSheet(ExcelSheet sheet, Columns c, List<ProgramImportIssue> errors, List<ProgramImportIssue> warnings)
    {
        var name = sheet.Name.Trim();
        if (name.Length > ProgramRules.NameMaxLength) name = name[..ProgramRules.NameMaxLength];
        // Dòng tiêu đề lớn phía trên bảng (VD "Ngành CNTT – Chuyên ngành Trí tuệ nhân tạo ứng dụng") làm ghi chú
        var note = sheet.Rows.Take(c.Header).Select(r => r.FirstOrDefault(x => x is not null)).FirstOrDefault(x => x is not null);
        if (note is { Length: > ProgramRules.NoteMaxLength }) note = note[..ProgramRules.NoteMaxLength];

        var entries = new List<Entry>();
        var groups = new List<Group>();
        var totals = new List<Total>();
        Group? openGroup = null;
        byte lastSemester = 0;

        for (var index = c.Header + 1; index < sheet.Rows.Count; index++)
        {
            var cells = sheet.Rows[index];
            if (cells.All(x => x is null)) continue;
            var row = index + 1;
            void Error(string message) => errors.Add(new ProgramImportIssue(sheet.Name, row, message));

            var rawName = Cell(cells, c.Name);
            var rawSemester = Cell(cells, c.Semester);
            var semester = ParseInt(rawSemester);

            if (semester is null)
            {
                // Dòng "HỌC KỲ 1", dòng Tổng học kỳ... không phải môn
                if (rawName is not null && CourseRules.NameKey(rawName).StartsWith("tổng", StringComparison.Ordinal) && lastSemester > 0)
                {
                    var noteText = Cell(cells, c.Note);
                    var match = noteText is null ? Match.Empty : ExpectedCreditsRegex().Match(noteText);
                    if (match.Success)
                    {
                        totals.Add(new Total(row, lastSemester, TrackOf(Cell(cells, c.Track)), int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture)));
                    }
                }
                else if (rawSemester is not null && rawName is not null && !rawSemester.StartsWith("HỌC KỲ", StringComparison.OrdinalIgnoreCase))
                {
                    Error($"Cột Học kỳ \"{rawSemester}\" không phải số.");
                }
                continue;
            }

            if (semester is < 1 or > ProgramRules.MaxSemesterNo)
            {
                Error($"Học kỳ {semester} không hợp lệ (từ 1 đến {ProgramRules.MaxSemesterNo}).");
                continue;
            }
            var semesterNo = (byte)semester.Value;
            if (semesterNo != lastSemester) openGroup = null;
            lastSemester = semesterNo;

            if (rawName is null)
            {
                Error("Thiếu tên học phần.");
                continue;
            }
            var courseName = CleanName(rawName);
            if (courseName.Length is < 2 or > CourseRules.NameMaxLength)
            {
                Error($"Tên học phần \"{courseName}\" phải dài từ 2 đến {CourseRules.NameMaxLength} ký tự.");
                continue;
            }

            var rawCredits = Cell(cells, c.Credits);
            var credits = ParseInt(rawCredits);
            if (rawCredits is not null && credits is null)
            {
                Error($"Số TC \"{rawCredits}\" không phải số nguyên.");
                continue;
            }

            var rawCode = Cell(cells, c.Code);
            string? code = null;
            if (rawCode is not null)
            {
                if (!Regex.IsMatch(rawCode, CourseRules.CodePattern))
                {
                    Error($"Mã HP \"{rawCode}\": {CourseRules.CodeMessage}");
                    continue;
                }
                code = CourseRules.NormalizeCode(rawCode);
            }

            var track = TrackOf(Cell(cells, c.Track));
            var type = ExcelTableReader.NormalizeHeader(Cell(cells, c.Type));
            switch (type)
            {
                case "tuchon":
                {
                    if (credits is not { } need || need < 1 || need > ProgramRules.MaxGroupCredits)
                    {
                        Error($"Nhóm tự chọn \"{courseName}\" cần Số TC phải chọn từ 1 đến {ProgramRules.MaxGroupCredits}.");
                        openGroup = null;
                        continue;
                    }
                    if (code is not null)
                    {
                        warnings.Add(new ProgramImportIssue(sheet.Name, row, $"Dòng nhóm \"{courseName}\" có ghi mã {code}; mã này được lưu là mã nhóm, không phải mã môn."));
                    }
                    var title = courseName.Length > ProgramRules.GroupTitleMaxLength ? courseName[..ProgramRules.GroupTitleMaxLength] : courseName;
                    var groupNote = Cell(cells, c.Note);
                    openGroup = new Group
                    {
                        Row = row,
                        SemesterNo = semesterNo,
                        Title = title,
                        GroupCode = code ?? GroupCodeOf(courseName),
                        CreditsRequired = (byte)need,
                        Note = groupNote is { Length: > ProgramRules.NoteMaxLength } ? groupNote[..ProgramRules.NoteMaxLength] : groupNote,
                        ChooseOne = ExcelTableReader.NormalizeHeader(courseName).Contains("chon1", StringComparison.Ordinal)
                    };
                    groups.Add(openGroup);
                    break;
                }
                case "phuongantuchon":
                {
                    if (openGroup is null)
                    {
                        Error($"Phương án \"{courseName}\" không nằm ngay dưới một dòng nhóm tự chọn (Loại = Tự chọn) của cùng học kỳ.");
                        continue;
                    }
                    // Nhóm chọn 1: môn nào cũng bằng số TC của nhóm; nhóm khác: lấy theo ô Số TC (thường để trống)
                    var optionCredits = credits ?? (openGroup.ChooseOne && openGroup.CreditsRequired <= CourseRules.MaxCredits ? openGroup.CreditsRequired : null);
                    if (!ValidCredits(optionCredits))
                    {
                        Error($"Số TC {optionCredits} của \"{courseName}\" phải từ {CourseRules.MinCredits} đến {CourseRules.MaxCredits}.");
                        continue;
                    }
                    openGroup.OptionCount++;
                    entries.Add(new Entry(row, semesterNo, code, courseName, (byte?)optionCredits, openGroup, track));
                    break;
                }
                case "batbuoc":
                {
                    openGroup = null;
                    if (!ValidCredits(credits))
                    {
                        Error($"Số TC {credits} của \"{courseName}\" phải từ {CourseRules.MinCredits} đến {CourseRules.MaxCredits}.");
                        continue;
                    }
                    if (credits is null)
                    {
                        warnings.Add(new ProgramImportIssue(sheet.Name, row, $"Môn \"{courseName}\" chưa có Số TC."));
                    }
                    entries.Add(new Entry(row, semesterNo, code, courseName, (byte?)credits, null, track));
                    break;
                }
                default:
                    Error($"Cột Loại \"{Cell(cells, c.Type)}\" chỉ nhận: Bắt buộc, Tự chọn, Phương án tự chọn.");
                    break;
            }
        }

        foreach (var group in groups.Where(g => g.OptionCount == 0))
        {
            warnings.Add(new ProgramImportIssue(sheet.Name, group.Row, $"Nhóm \"{group.Title}\" chưa có môn nào (dòng ↳ bên dưới)."));
        }

        // Đối chiếu tổng TC từng kỳ với số ghi trong tài liệu
        foreach (var total in totals)
        {
            var sum = SemesterCredits(entries, groups, total.SemesterNo, total.Track);
            if (sum != total.Expected)
            {
                warnings.Add(new ProgramImportIssue(sheet.Name, total.Row,
                    $"Học kỳ {total.SemesterNo}: tính được {sum} TC, tài liệu ghi {total.Expected} TC."));
            }
        }

        return new Program(sheet.Name, name, note, entries, groups, totals);
    }

    /// <summary>TC của một học kỳ: môn bắt buộc (chung + đúng hướng) + TC phải chọn của các nhóm.</summary>
    public static int SemesterCredits(IEnumerable<Entry> entries, IEnumerable<Group> groups, byte semesterNo, string? track) =>
        entries.Where(e => e.SemesterNo == semesterNo && e.Group is null && (e.Track is null || e.Track == track)).Sum(e => e.Credits ?? 0)
        + groups.Where(g => g.SemesterNo == semesterNo).Sum(g => g.CreditsRequired);

    private static bool ValidCredits(int? credits) => credits is null or (>= CourseRules.MinCredits and <= CourseRules.MaxCredits);

    private static string? GroupCodeOf(string title)
    {
        var match = GroupCodeRegex().Match(title);
        return match.Success && Regex.IsMatch(match.Groups[1].Value, CourseRules.CodePattern)
            ? CourseRules.NormalizeCode(match.Groups[1].Value)
            : null;
    }

    private static Columns? FindHeader(List<string?[]> rows)
    {
        for (var index = 0; index < Math.Min(HeaderSearchRows, rows.Count); index++)
        {
            var headers = rows[index].Select(ExcelTableReader.NormalizeHeader).ToArray();
            int? Find(string[] names) { var i = Array.FindIndex(headers, h => names.Contains(h)); return i >= 0 ? i : null; }
            var track = Array.FindIndex(headers, h => h.StartsWith("dinhhuong", StringComparison.Ordinal) || h == "chuyennganh");
            if (Find(SemesterHeaders) is { } semester && Find(CodeHeaders) is { } code && Find(NameHeaders) is { } name
                && Find(CreditHeaders) is { } credits && Find(TypeHeaders) is { } type)
            {
                return new Columns(index, semester, Find(OrderHeaders), code, name, credits, type, track >= 0 ? track : null, Find(NoteHeaders));
            }
        }
        return null;
    }

    private static string? Cell(string?[] cells, int? column) =>
        column is { } c && c < cells.Length ? cells[c] : null;

    private static int? ParseInt(string? text)
    {
        if (text is null) return null;
        return double.TryParse(text.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var number)
               && number == Math.Floor(number) && number is >= -1000 and <= 1000
            ? (int)number
            : null;
    }

    [GeneratedRegex(@"Tài liệu ghi:\s*(\d+)\s*TC", RegexOptions.IgnoreCase)]
    private static partial Regex ExpectedCreditsRegex();

    [GeneratedRegex(@"mã nhóm\s+([^\s)]+)", RegexOptions.IgnoreCase)]
    private static partial Regex GroupCodeRegex();

    [GeneratedRegex(@"^(.*\D)\s*\d+$")]
    private static partial Regex TrailingNumberRegex();
}
