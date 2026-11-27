using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using HoTroSinhVien.Common;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.WordExtractor;

namespace HoTroSinhVien.Services.Grades.Import;

/// <summary>Một chữ trên trang PDF kèm toạ độ (gốc toạ độ PDF: góc DƯỚI trái, Y càng lớn càng lên trên).</summary>
public sealed record PdfWord(string Text, double Left, double Right, double Bottom, double Top)
{
    public double X => (Left + Right) / 2;
    public double Y => (Top + Bottom) / 2;
}

public sealed record PdfPageWords(int Number, IReadOnlyList<PdfWord> Words);

/// <summary>Kiểu bảng trên một trang PDF của Khảo thí.</summary>
public static class GradePageLayouts
{
    /// <summary>Bảng điểm học phần: TP1, TP2, THI, TKHP, Chữ.</summary>
    public const string Standard = "STANDARD";

    /// <summary>Kết quả phúc khảo: THI (lần 1), KQ chấm phúc khảo, TKHP, Chữ.</summary>
    public const string Review = "REVIEW";

    /// <summary>Đính chính: "Bảng điểm cũ" và "Bảng điểm mới" (chỉ lấy bảng mới).</summary>
    public const string Correction = "CORRECTION";
}

/// <summary>Một dòng điểm đọc được từ PDF.</summary>
public sealed class ParsedGradeRow
{
    public string Layout { get; set; } = GradePageLayouts.Standard;
    public int Page { get; set; }
    public int RowNumber { get; set; }
    public string StudentCode { get; set; } = string.Empty;
    public string? StudentName { get; set; }
    public string? ClassName { get; set; }
    public string? CourseCode { get; set; }
    public string CourseName { get; set; } = string.Empty;
    public byte? Credits { get; set; }
    public decimal? ComponentScore1 { get; set; }
    public decimal? ComponentScore2 { get; set; }
    /// <summary>Điểm thi dùng để tính (phúc khảo: điểm sau phúc khảo).</summary>
    public decimal? FinalExamScore { get; set; }
    /// <summary>Phúc khảo: điểm thi lần 1 trước khi phúc khảo.</summary>
    public decimal? ExamBeforeReview { get; set; }
    public decimal? CourseScore { get; set; }
    public string? LetterGrade { get; set; }
    /// <summary>Mã kết quả ở ô TP1/TP2/THI: N25, TKD, K, DC, V…</summary>
    public string? ResultCode { get; set; }
    public List<string> Errors { get; set; } = [];
    public string RawText { get; set; } = string.Empty;
}

public sealed class ParsedGradeFile
{
    public string? AcademicYear { get; set; }
    public byte? TermNo { get; set; }
    public string ImportType { get; set; } = GradeImportRules.Types.Original;
    public List<ParsedGradeRow> Rows { get; } = [];
    public List<string> Warnings { get; } = [];
}

/// <summary>
/// Đọc file PDF điểm của Khảo thí KMA. Viết lại từ GradeParserService của bản GPA-Nhaphockma (18/11/2026):
/// thêm trang kết quả phúc khảo và trang đính chính (bảng mới), đọc học kỳ trong nội dung PDF (tên file chỉ là dự phòng).
/// Các cột được nhận theo vị trí tiêu đề cột, không theo thứ tự chữ.
/// </summary>
public static partial class GradePdfParser
{
    /// <summary>Đọc chữ và toạ độ bằng PdfPig. File quét ảnh (không có lớp chữ) -> lỗi.</summary>
    public static List<PdfPageWords> ReadWords(Stream pdf)
    {
        using var document = PdfDocument.Open(pdf);
        var pages = new List<PdfPageWords>();
        foreach (var page in document.GetPages())
        {
            var words = NearestNeighbourWordExtractor.Instance.GetWords(page.Letters)
                .Select(w => new PdfWord(Clean(w.Text), w.BoundingBox.Left, w.BoundingBox.Right, w.BoundingBox.Bottom, w.BoundingBox.Top))
                .Where(w => w.Text.Length > 0)
                .ToList();
            pages.Add(new PdfPageWords(page.Number, words));
        }

        return pages;
    }

    public static ParsedGradeFile Parse(IReadOnlyList<PdfPageWords> pages, string fileName)
    {
        var result = new ParsedGradeFile();
        var allText = string.Join("\n", pages.SelectMany(p => Lines(p.Words).Select(l => l.Text)));

        // Học kỳ: ưu tiên nội dung PDF ("HỌC KỲ 2 NĂM HỌC 2023_2024"), không có thì đọc tên file "nam-23-24-hk2"
        var term = TermRegex().Match(allText);
        if (term.Success && int.Parse(term.Groups[3].Value) == int.Parse(term.Groups[2].Value) + 1)
        {
            result.TermNo = byte.Parse(term.Groups[1].Value);
            result.AcademicYear = $"{term.Groups[2].Value}-{term.Groups[3].Value}";
        }
        else if (FileTermRegex().Match(fileName) is { Success: true } file
                 && int.Parse(file.Groups[2].Value) == int.Parse(file.Groups[1].Value) + 1)
        {
            result.TermNo = byte.Parse(file.Groups[3].Value);
            result.AcademicYear = $"20{file.Groups[1].Value}-20{file.Groups[2].Value}";
        }

        foreach (var page in pages)
        {
            ParsePage(page, result);
        }

        // Đợt thi lại: tiêu đề ghi "(Thi lại)" / "(thi lần 2)" hoặc tên file có "thi-lai".
        // KHÔNG tìm chữ "thi lại" trong cả file: cột Ghi chú của vài SV ở đợt thường cũng ghi "Thi lại HK2".
        result.ImportType = result.Rows.Any(r => r.Layout != GradePageLayouts.Standard)
            ? GradeImportRules.Types.Correction
            : fileName.Contains("thi-lai", StringComparison.OrdinalIgnoreCase) || RetakeTitleRegex().IsMatch(allText)
                ? GradeImportRules.Types.Retake
                : GradeImportRules.Types.Original;

        if (result.Rows.Count == 0)
        {
            result.Warnings.Add("Không đọc được dòng điểm nào. File có thể là ảnh quét, hoặc mẫu bảng điểm chưa được hỗ trợ.");
        }

        return result;
    }

    private static void ParsePage(PdfPageWords page, ParsedGradeFile result)
    {
        var students = page.Words.Where(w => StudentCodeRegex().IsMatch(w.Text)).ToList();
        if (students.Count == 0)
        {
            return;   // trang bìa, danh mục
        }

        var lines = Lines(page.Words);
        var pageText = string.Join("\n", lines.Select(l => l.Text));
        var upper = pageText.ToUpperInvariant();

        var layout = upper.Contains("ĐÍNH CHÍNH") ? GradePageLayouts.Correction
            : upper.Contains("PHÚC KHẢO") ? GradePageLayouts.Review
            : GradePageLayouts.Standard;

        // Đính chính: chỉ lấy các dòng nằm DƯỚI chữ "Bảng điểm mới"
        if (layout == GradePageLayouts.Correction)
        {
            var newTable = lines.FirstOrDefault(l => l.Text.Contains("Bảng điểm mới", StringComparison.OrdinalIgnoreCase));
            if (newTable is null)
            {
                result.Warnings.Add($"Trang {page.Number}: trang đính chính không có \"Bảng điểm mới\", bỏ qua {students.Count} dòng.");
                return;
            }

            students = students.Where(s => s.Y < newTable.Y).ToList();
            if (students.Count == 0)
            {
                return;
            }
        }

        // Dòng "Học phần: ... Số TC: 2 Mã học phần: ATATTM11" gần nhất PHÍA TRÊN các dòng điểm
        var top = students.Max(s => s.Y);
        var courseLine = lines.Where(l => l.Y > top && CourseLineRegex().IsMatch(l.Text))
            .OrderBy(l => l.Y).FirstOrDefault();
        if (courseLine is null)
        {
            result.Warnings.Add($"Trang {page.Number}: không thấy dòng \"Học phần:\", bỏ qua {students.Count} dòng.");
            return;
        }

        // Mã học phần có thể bị xuống dòng ("Mã học AT1LLLM3" / "phần:") -> tìm trong dòng học phần và dòng ngay dưới
        var courseText = courseLine.Text + " " + string.Join(" ",
            lines.Where(l => l.Y < courseLine.Y && l.Y > courseLine.Y - 14).Select(l => l.Text));
        var courseName = CourseNameOf(courseLine.Text);
        var codeMatch = CourseCodeRegex().Match(courseText);
        var creditsMatch = CreditsRegex().Match(courseText);
        var courseCode = codeMatch.Success ? codeMatch.Groups[1].Value : null;
        byte? credits = creditsMatch.Success && byte.TryParse(creditsMatch.Groups[1].Value, out var c) ? c : null;
        if (string.IsNullOrEmpty(courseName))
        {
            result.Warnings.Add($"Trang {page.Number}: không đọc được tên môn, bỏ qua {students.Count} dòng.");
            return;
        }

        // Toạ độ các cột: tiêu đề gần nhất phía trên các dòng điểm
        var headerNames = layout == GradePageLayouts.Review
            ? new[] { "THI", "PHÚC", "TKHP", "CHỮ" }
            : new[] { "TP1", "TP2", "THI", "TKHP", "CHỮ" };
        var centers = new List<double>();
        foreach (var name in headerNames)
        {
            var header = page.Words
                .Where(w => w.Y > top && w.Y < courseLine.Y && HeaderMatches(w.Text, name))
                .OrderBy(w => w.Y)
                .FirstOrDefault();
            if (header is null && name == "PHÚC" && centers.Count == 1)
            {
                centers.Add(double.NaN);   // tính sau từ THI và TKHP
                continue;
            }

            if (header is null)
            {
                result.Warnings.Add($"Trang {page.Number}, môn {courseName}: không thấy cột {name}, bỏ qua {students.Count} dòng.");
                return;
            }

            centers.Add(header.X);
        }

        if (layout == GradePageLayouts.Review && double.IsNaN(centers[1]))
        {
            centers[1] = (centers[0] + centers[2]) / 2;
        }

        for (var i = 1; i < centers.Count; i++)
        {
            if (centers[i] <= centers[i - 1])
            {
                result.Warnings.Add($"Trang {page.Number}, môn {courseName}: thứ tự cột điểm không đúng, bỏ qua {students.Count} dòng.");
                return;
            }
        }

        var bounds = new List<double> { centers[0] - (centers[1] - centers[0]) / 2 };
        for (var i = 0; i < centers.Count - 1; i++)
        {
            bounds.Add((centers[i] + centers[i + 1]) / 2);
        }

        bounds.Add(centers[^1] + (centers[^1] - centers[^2]) / 2);

        var index = 0;
        foreach (var student in students.OrderByDescending(s => s.Y))
        {
            index++;
            var rowWords = page.Words.Where(w => Math.Abs(w.Y - student.Y) < RowTolerance).OrderBy(w => w.Left).ToList();
            var cells = new string[centers.Count];
            for (var i = 0; i < cells.Length; i++)
            {
                cells[i] = string.Join(" ", rowWords.Where(w => w.X >= bounds[i] && w.X < bounds[i + 1]).Select(w => w.Text)).Trim();
            }

            var identity = rowWords.Where(w => w.Left > student.Right - 1 && w.Right < bounds[0]).ToList();
            var classWord = identity.LastOrDefault(w => ClassRegex().IsMatch(w.Text));
            var stt = rowWords.FirstOrDefault(w => w.Right < student.Left && int.TryParse(w.Text, out _));

            var row = new ParsedGradeRow
            {
                Layout = layout,
                Page = page.Number,
                RowNumber = stt is not null && int.TryParse(stt.Text, out var no) ? no : index,
                StudentCode = student.Text.ToUpperInvariant(),
                StudentName = Limit(string.Join(" ", identity.Where(w => w != classWord).Select(w => w.Text)), 150),
                ClassName = classWord?.Text,
                CourseCode = courseCode,
                CourseName = courseName,
                Credits = credits,
                RawText = Limit(string.Join(" ", rowWords.Select(w => w.Text)), 500)
            };

            string examCell;
            if (layout == GradePageLayouts.Review)
            {
                row.ExamBeforeReview = Score(cells[0]);
                examCell = cells[1];
                row.CourseScore = ScoreOrError(cells[2], "TKHP", row);
                row.LetterGrade = Letter(cells[3]);
                row.ResultCode = Code(examCell);
            }
            else
            {
                examCell = cells[2];
                row.ComponentScore1 = Score(cells[0]);
                row.ComponentScore2 = Score(cells[1]);
                row.CourseScore = ScoreOrError(cells[3], "TKHP", row);
                row.LetterGrade = Letter(cells[4]);
                row.ResultCode = Code(cells[0]) ?? Code(cells[1]) ?? Code(examCell);
            }

            row.FinalExamScore = Score(examCell);
            foreach (var (cell, name) in layout == GradePageLayouts.Review
                         ? new[] { (examCell, "Phúc khảo") }
                         : new[] { (cells[0], "TP1"), (cells[1], "TP2"), (examCell, "THI") })
            {
                if (cell.Length > 0 && Score(cell) is null && Code(cell) is null)
                {
                    row.Errors.Add($"Cột {name} có giá trị \"{cell}\" không đọc được.");
                }
            }

            result.Rows.Add(row);
        }
    }

    // ===== Hàm phụ =====

    private const double RowTolerance = 3.3;

    private sealed record Line(double Y, string Text);

    /// <summary>Gộp chữ thành dòng theo toạ độ Y, từ trên xuống.</summary>
    private static List<Line> Lines(IReadOnlyList<PdfWord> words)
    {
        var groups = new List<List<PdfWord>>();
        foreach (var word in words.OrderByDescending(w => w.Y).ThenBy(w => w.Left))
        {
            var current = groups.LastOrDefault();
            // So với Y trung bình của dòng (dấu "-" nhỏ hơn chữ nên tâm thấp hơn vài điểm)
            if (current is null || Math.Abs(current.Average(w => w.Y) - word.Y) > RowTolerance)
            {
                current = [];
                groups.Add(current);
            }

            current.Add(word);
        }

        return groups.Select(g => new Line(g.Average(w => w.Y), string.Join(" ", g.OrderBy(w => w.Left).Select(w => w.Text)))).ToList();
    }

    private static bool HeaderMatches(string text, string name)
    {
        var t = text.Trim().TrimEnd(':').ToUpperInvariant();
        return name switch
        {
            "TKHP" => t is "TKHP" or "HP",
            "PHÚC" => t.StartsWith("PHÚC", StringComparison.Ordinal),
            _ => t == name
        };
    }

    private static string CourseNameOf(string line)
    {
        var name = CourseLineRegex().Replace(line, string.Empty, 1);
        name = CourseTailRegex().Split(name)[0];
        name = CohortSuffixRegex().Replace(name.Trim(), string.Empty);
        return Limit(CourseRules.NormalizeName(name), CourseRules.NameMaxLength);
    }

    private static decimal? Score(string cell)
    {
        var text = cell.Trim();
        if (!NumberRegex().IsMatch(text)
            || !decimal.TryParse(text.Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var value))
        {
            return null;
        }

        return value is >= 0 and <= 10 ? value : null;
    }

    private static decimal? ScoreOrError(string cell, string column, ParsedGradeRow row)
    {
        var value = Score(cell);
        if (value is null && cell.Length > 0)
        {
            row.Errors.Add($"Cột {column} có giá trị \"{cell}\" không đọc được.");
        }

        return value;
    }

    /// <summary>Ô chứa chữ (không phải số) = mã kết quả: N25, TKĐ, K, DC, V…</summary>
    private static string? Code(string cell)
    {
        var text = cell.Trim();
        if (text.Length == 0 || Score(text) is not null || !text.Any(char.IsLetter))
        {
            return null;
        }

        return GpaCalculator.NormalizeCode(text);
    }

    private static string? Letter(string cell)
    {
        var text = cell.Trim().ToUpperInvariant();
        return text.Length is > 0 and <= 2 ? text : null;
    }

    private static string Clean(string text) => text.Normalize(NormalizationForm.FormC).Trim();

    private static string Limit(string text, int max) => text.Length <= max ? text : text[..max];

    [GeneratedRegex(@"^(AT|CT|DT)\d{6}$")]
    private static partial Regex StudentCodeRegex();

    [GeneratedRegex(@"^(AT|CT|DT)\d+[A-Z]*$")]
    private static partial Regex ClassRegex();

    [GeneratedRegex(@"^\d{1,2}(?:[.,]\d{1,2})?$")]
    private static partial Regex NumberRegex();

    [GeneratedRegex(@"HỌC\s*KỲ\s*([1-3])\D{0,12}?NĂM\s*HỌC\s*(\d{4})\s*[_\-–]\s*(\d{4})", RegexOptions.IgnoreCase)]
    private static partial Regex TermRegex();

    [GeneratedRegex(@"\(\s*thi\s*(?:lại|lai|lần\s*2|lan\s*2)\s*\)", RegexOptions.IgnoreCase)]
    private static partial Regex RetakeTitleRegex();

    [GeneratedRegex(@"nam-(\d{2})-(\d{2})-hk([1-3])", RegexOptions.IgnoreCase)]
    private static partial Regex FileTermRegex();

    [GeneratedRegex(@"^\s*(?:Học\s*phần|Môn\s*thi)\s*:\s*", RegexOptions.IgnoreCase)]
    private static partial Regex CourseLineRegex();

    [GeneratedRegex(@"Số\s*TC|Mã\s*học", RegexOptions.IgnoreCase)]
    private static partial Regex CourseTailRegex();

    /// <summary>Bỏ đuôi khoá/lớp ở tên môn: "Tiếng Anh 2 - A19C7D6" -> "Tiếng Anh 2", "... - Học lại".</summary>
    [GeneratedRegex(@"\s*[-–—]\s*(?:(?=[A-Z0-9]*[A-Z])(?=[A-Z0-9]*\d)[A-Z0-9]+|Học\s+lại)\s*$")]
    private static partial Regex CohortSuffixRegex();

    [GeneratedRegex(@"(?i:Mã\s*học(?:\s*phần)?\s*:?)\s*([A-Z0-9][A-Z0-9_.-]{2,19})")]
    private static partial Regex CourseCodeRegex();

    [GeneratedRegex(@"Số\s*TC\s*:?\s*(\d{1,2})\b", RegexOptions.IgnoreCase)]
    private static partial Regex CreditsRegex();
}
