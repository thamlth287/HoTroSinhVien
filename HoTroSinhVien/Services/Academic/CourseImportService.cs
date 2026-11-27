using System.ComponentModel.DataAnnotations;
using System.Globalization;
using HoTroSinhVien.Common;
using HoTroSinhVien.Data;
using HoTroSinhVien.Dtos.Courses;
using HoTroSinhVien.Entities;
using HoTroSinhVien.Exceptions;
using HoTroSinhVien.Services.Import;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace HoTroSinhVien.Services.Academic;

/// <summary>Quy tắc nhập.</summary>
public class CourseImportService : ICourseImportService
{
    /// <summary>Số dòng tối đa của file (kể cả tiêu đề).</summary>
    public const int MaxRows = 2000;

    private const int HeaderSearchRows = 20;

    private static readonly string[] CodeHeaders = ["mahp", "mahocphan", "mamon", "mamonhoc"];
    private static readonly string[] NameHeaders = ["tenhp", "tenhocphan", "tenmon", "tenmonhoc"];
    private static readonly string[] CreditHeaders = ["sotc", "sotinchi", "tinchi", "tc"];
    private static readonly string[] GpaHeaders = ["tinhgpa", "gpa", "tinhdiemtrungbinh", "tinhdiemtb"];

    private static readonly string[] TrueWords = ["co", "x", "1", "true", "yes", "y"];
    private static readonly string[] FalseWords = ["khong", "0", "false", "no", "n"];

    private readonly AppDbContext _db;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<CourseImportService> _logger;

    public CourseImportService(AppDbContext db, TimeProvider timeProvider, ILogger<CourseImportService> logger)
    {
        _db = db;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public async Task<CourseImportResponse> ImportAsync(string actorId, IFormFile? file, bool dryRun, CancellationToken cancellationToken = default)
    {
        var table = await ExcelTableReader.ReadFirstSheetAsync(file, MaxRows, cancellationToken);
        var columns = FindHeader(table);

        // 1.
        var parsed = new List<ParsedRow>();
        var errors = new List<CourseImportError>();
        // Khoá chống lặp trong file: mã, hoặc tên khi dòng không ghi mã
        var firstRowOfCode = new Dictionary<string, int>();

        for (var index = columns.HeaderIndex + 1; index < table.Count; index++)
        {
            var cells = table[index];
            if (cells.All(c => c is null))
            {
                continue; // dòng trống
            }

            var rowNumber = index + 1; // Excel đánh số từ 1
            var row = ParseRow(cells, columns, rowNumber, out var rowErrors);
            if (row is null)
            {
                errors.AddRange(rowErrors);
                continue;
            }

            var key = row.Code ?? "#" + CourseRules.NameKey(row.Name);
            if (firstRowOfCode.TryGetValue(key, out var firstRow))
            {
                errors.Add(new CourseImportError(rowNumber, row.Code, row.Code is null
                    ? $"Môn \"{row.Name}\" (không ghi mã) bị lặp, đã có ở dòng {firstRow}."
                    : $"Mã {row.Code} bị lặp, đã có ở dòng {firstRow}."));
                continue;
            }

            firstRowOfCode[key] = rowNumber;
            parsed.Add(row);
        }

        var totalRows = parsed.Count + errors.Select(e => e.RowNumber).Distinct().Count();
        if (totalRows == 0)
        {
            throw new BusinessRuleException("File không có dòng dữ liệu nào bên dưới dòng tiêu đề.");
        }

        // 2.
        var codes = parsed.Where(r => r.Code != null).Select(r => r.Code!).ToList();
        var existing = await _db.Courses
            .Where(c => c.Code != null && codes.Contains(c.Code))
            .ToDictionaryAsync(c => c.Code!, StringComparer.OrdinalIgnoreCase, cancellationToken);
        var uncoded = await UncodedCourseMatcher.LoadAsync(_db, cancellationToken);
        // Dòng không ghi mã: tìm môn cùng tên (ưu tiên môn chưa mã) để khỏi thêm trùng
        var byName = parsed.Any(r => r.Code is null)
            ? (await _db.Courses.ToListAsync(cancellationToken)).ToLookup(c => CourseRules.NameKey(c.Name))
            : null;

        var now = _timeProvider.GetVietnamNow();
        var resultRows = new List<CourseImportRow>();
        int created = 0, updated = 0, unchanged = 0;

        foreach (var row in parsed)
        {
            string action;
            Course? course;
            var filledCode = false;
            if (row.Code is not null)
            {
                if (!existing.TryGetValue(row.Code, out course))
                {
                    course = uncoded.Claim(row.Code, row.Name, now);
                    filledCode = course is not null;
                }
            }
            else
            {
                var sameName = byName![CourseRules.NameKey(row.Name)].ToList();
                course = sameName.Count(c => c.Code is null) == 1 ? sameName.Single(c => c.Code is null)
                    : sameName.Count == 1 ? sameName[0]
                    : null;
            }

            if (course is not null)
            {
                var credits = row.Credits ?? course.Credits;                 // ô trống -> giữ nguyên
                var gpa = row.CountsTowardGpa ?? course.CountsTowardGpa;
                if (!filledCode && course.Name == row.Name && course.Credits == credits && course.CountsTowardGpa == gpa)
                {
                    action = "UNCHANGED";
                    unchanged++;
                }
                else
                {
                    action = filledCode ? "FILL_CODE" : "UPDATE";
                    updated++;
                    course.Name = row.Name;
                    course.Credits = credits;
                    course.CountsTowardGpa = gpa;
                    course.UpdatedAt = now;
                }
                resultRows.Add(new CourseImportRow(row.RowNumber, course.Code, row.Name, credits, gpa, action));
            }
            else
            {
                action = "CREATE";
                created++;
                var gpa = row.CountsTowardGpa ?? true;
                _db.Courses.Add(new Course
                {
                    Code = row.Code,
                    Name = row.Name,
                    Credits = row.Credits,
                    CountsTowardGpa = gpa,
                    CreatedAt = now,
                    UpdatedAt = now
                });
                resultRows.Add(new CourseImportRow(row.RowNumber, row.Code, row.Name, row.Credits, gpa, action));
            }
        }

        // Mỗi dòng lỗi hiện 1 lần trong bảng xem trước (một dòng có thể có nhiều lỗi)
        foreach (var error in errors.DistinctBy(e => e.RowNumber))
        {
            resultRows.Add(new CourseImportRow(error.RowNumber, error.Code, string.Empty, null, false, "ERROR"));
        }
        resultRows.Sort((a, b) => a.RowNumber.CompareTo(b.RowNumber));

        // 3.
        var saved = false;
        if (!dryRun && errors.Count == 0 && created + updated > 0)
        {
            try
            {
                await _db.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
            {
                throw new ConflictException("Có mã học phần vừa được người khác thêm. Hãy kiểm tra lại file.");
            }
            saved = true;
            _logger.LogInformation("Admin {ActorId} nhập môn học từ Excel: {Created} thêm, {Updated} sửa, {Unchanged} giữ nguyên",
                actorId, created, updated, unchanged);
        }

        return new CourseImportResponse(saved, totalRows, created, updated, unchanged, resultRows, errors);
    }

    // Hàm dùng chung

    private sealed record Columns(int HeaderIndex, int Code, int Name, int? Credits, int? Gpa);

    /// <summary>Code = null: dòng không ghi mã (môn chưa có mã).</summary>
    private sealed record ParsedRow(int RowNumber, string? Code, string Name, byte? Credits, bool? CountsTowardGpa);

    /// <summary>Tìm dòng tiêu đề: dòng đầu tiên có cả cột mã và cột tên.</summary>
    private static Columns FindHeader(List<string?[]> table)
    {
        for (var index = 0; index < Math.Min(HeaderSearchRows, table.Count); index++)
        {
            var headers = table[index].Select(ExcelTableReader.NormalizeHeader).ToArray();
            var code = IndexOf(headers, CodeHeaders);
            var name = IndexOf(headers, NameHeaders);
            if (code is not null && name is not null)
            {
                return new Columns(index, code.Value, name.Value, IndexOf(headers, CreditHeaders), IndexOf(headers, GpaHeaders));
            }
        }

        throw new BusinessRuleException(
            "Không tìm thấy dòng tiêu đề. File cần có cột \"Mã HP\" và \"Tên học phần\" (có thể thêm \"Số TC\", \"Tính GPA\"). Hãy dùng file mẫu.");
    }

    private static int? IndexOf(string[] headers, string[] candidates)
    {
        var index = Array.FindIndex(headers, h => candidates.Contains(h));
        return index >= 0 ? index : null;
    }

    private static string? Cell(string?[] cells, int? column) =>
        column is { } c && c < cells.Length ? cells[c] : null;

    private static ParsedRow? ParseRow(string?[] cells, Columns columns, int rowNumber, out List<CourseImportError> errors)
    {
        errors = [];
        var rawCode = Cell(cells, columns.Code);
        var code = string.IsNullOrWhiteSpace(rawCode) ? null : CourseRules.NormalizeCode(rawCode);

        // Số tín chỉ: Excel lưu số dạng 3 hoặc 3.0; chữ "3" cũng nhận
        int? credits = null;
        var rawCredits = Cell(cells, columns.Credits);
        if (rawCredits is not null)
        {
            if (double.TryParse(rawCredits.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var number)
                && number == Math.Floor(number) && number is >= int.MinValue and <= int.MaxValue)
            {
                credits = (int)number;
            }
            else
            {
                errors.Add(new CourseImportError(rowNumber, code, $"Số tín chỉ \"{rawCredits}\" không phải số nguyên."));
            }
        }

        bool? gpa = null;
        var rawGpa = Cell(cells, columns.Gpa);
        if (rawGpa is not null)
        {
            var word = ExcelTableReader.NormalizeHeader(rawGpa);
            if (TrueWords.Contains(word)) gpa = true;
            else if (FalseWords.Contains(word)) gpa = false;
            else errors.Add(new CourseImportError(rowNumber, code, $"Cột Tính GPA chỉ nhận Có/Không (hoặc x, 1/0), không nhận \"{rawGpa}\"."));
        }

        // Dùng lại đúng các ràng buộc của form thêm tay (CourseRequest) -> một quy tắc, hai cách nhập
        var request = new CourseRequest
        {
            Code = rawCode,
            Name = Cell(cells, columns.Name) ?? string.Empty,
            Credits = credits
        };
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(request, new ValidationContext(request), results, validateAllProperties: true);
        errors.AddRange(results.Select(r => new CourseImportError(rowNumber, code, r.ErrorMessage ?? "Dữ liệu không hợp lệ.")));

        if (errors.Count > 0)
        {
            return null;
        }

        return new ParsedRow(rowNumber, code, CourseRules.NormalizeName(request.Name),
            credits is { } c ? (byte)c : null, gpa);
    }
}
