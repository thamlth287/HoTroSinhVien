using System.Globalization;
using System.Text;
using ExcelDataReader;
using HoTroSinhVien.Exceptions;

namespace HoTroSinhVien.Services.Import;

/// <summary>
/// Đọc sheet ĐẦU TIÊN của file Excel (.xlsx hoặc .xls) thành bảng ô.
/// Dùng chung cho mọi chức năng nhập Excel (môn học, sau này lịch học...).
/// </summary>
public static class ExcelTableReader
{
    /// <summary>File tối đa 2 MB (danh mục vài nghìn dòng chỉ khoảng 100 KB).</summary>
    public const long MaxFileBytes = 2 * 1024 * 1024;

    private static readonly string[] AllowedExtensions = [".xlsx", ".xls"];

    /// <summary>
    /// Đọc tối đa <paramref name="maxRows"/> dòng. Mỗi ô là string đã Trim, ô trống là null.
    /// File sai định dạng/quá lớn/hỏng -> BusinessRuleException (422) với thông báo tiếng Việt.
    /// </summary>
    public static async Task<List<string?[]>> ReadFirstSheetAsync(IFormFile? file, int maxRows, CancellationToken cancellationToken)
    {
        var sheets = await ReadSheetsAsync(file, maxRows, firstOnly: true, cancellationToken);
        return sheets.Count > 0 ? sheets[0].Rows : new List<string?[]>();
    }

    /// <summary>
    /// Đọc MỌI sheet (VD lịch học toàn khóa: mỗi sheet một nhóm khóa).
    /// <paramref name="maxRows"/> áp dụng cho từng sheet.
    /// </summary>
    public static Task<List<ExcelSheet>> ReadAllSheetsAsync(IFormFile? file, int maxRows, CancellationToken cancellationToken) =>
        ReadSheetsAsync(file, maxRows, firstOnly: false, cancellationToken);

    private static async Task<List<ExcelSheet>> ReadSheetsAsync(IFormFile? file, int maxRows, bool firstOnly, CancellationToken cancellationToken)
    {
        if (file is null || file.Length == 0)
        {
            throw new BusinessRuleException("Vui lòng chọn file Excel (.xlsx hoặc .xls).");
        }

        if (file.Length > MaxFileBytes)
        {
            throw new BusinessRuleException("File quá lớn, tối đa 2 MB.");
        }

        var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (!AllowedExtensions.Contains(extension))
        {
            throw new BusinessRuleException("Chỉ nhận file .xlsx hoặc .xls.");
        }

        // Chép vào bộ nhớ: ExcelDataReader cần stream tua lại được để tự nhận dạng .xls/.xlsx
        using var buffer = new MemoryStream();
        await file.CopyToAsync(buffer, cancellationToken);
        buffer.Position = 0;

        var sheets = new List<ExcelSheet>();
        try
        {
            using var reader = ExcelReaderFactory.CreateReader(buffer);
            do
            {
                var rows = new List<string?[]>();
                while (reader.Read())
                {
                    if (rows.Count >= maxRows)
                    {
                        throw new BusinessRuleException($"Sheet \"{reader.Name}\" có quá nhiều dòng, tối đa {maxRows} dòng.");
                    }

                    var cells = new string?[reader.FieldCount];
                    for (var i = 0; i < reader.FieldCount; i++)
                    {
                        cells[i] = CellToString(reader.GetValue(i));
                    }
                    rows.Add(cells);
                }

                sheets.Add(new ExcelSheet(reader.Name, rows));
            }
            while (!firstOnly && reader.NextResult());
        }
        catch (AppException)
        {
            throw;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Đổi đuôi file .txt thành .xlsx, file hỏng, file có mật khẩu...
            throw new BusinessRuleException("Không đọc được file. Hãy mở bằng Excel rồi lưu lại dạng .xlsx và thử lại.");
        }

        return sheets;
    }

    /// <summary>Số 3.0 -> "3", ngày -> "yyyy-MM-dd", chữ -> bỏ khoảng trắng hai đầu.</summary>
    private static string? CellToString(object? value)
    {
        var text = value switch
        {
            null => null,
            double d => d.ToString(CultureInfo.InvariantCulture),
            DateTime dt => dt.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            bool b => b ? "TRUE" : "FALSE",
            _ => Convert.ToString(value, CultureInfo.InvariantCulture)
        };
        // Chuẩn hoá chữ tiếng Việt về dạng dựng sẵn (NFC): file của trường có ô lưu kiểu tách dấu,
        // nếu không chuẩn hoá thì "Hệ" (tách dấu) và "Hệ" (dựng sẵn) bị coi là khác nhau.
        text = text?.Normalize(NormalizationForm.FormC).Trim();
        return string.IsNullOrEmpty(text) ? null : text;
    }

    /// <summary>
    /// Chuẩn hoá tên cột để so khớp: bỏ dấu, chữ thường, bỏ khoảng trắng và ký tự đặc biệt.
    /// "Mã HP" -> "mahp", "Số tín chỉ" -> "sotinchi".
    /// </summary>
    public static string NormalizeHeader(string? header)
    {
        if (string.IsNullOrWhiteSpace(header))
        {
            return string.Empty;
        }

        var decomposed = header.Replace('đ', 'd').Replace('Đ', 'D').Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);
        foreach (var c in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark && char.IsLetterOrDigit(c))
            {
                builder.Append(char.ToLowerInvariant(c));
            }
        }
        return builder.ToString();
    }
}

/// <summary>Một sheet đã đọc: tên sheet + các dòng ô.</summary>
public record ExcelSheet(string Name, List<string?[]> Rows);
