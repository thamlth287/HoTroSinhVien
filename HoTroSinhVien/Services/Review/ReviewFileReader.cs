using System.Diagnostics;
using System.IO.Compression;
using System.Xml;
using System.Xml.Linq;
using HoTroSinhVien.Exceptions;
using HoTroSinhVien.Services.Import;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;

namespace HoTroSinhVien.Services.Review;

public static class ReviewFileReader
{
    public const int RequestLimit = 2 * 1024 * 1024 + 65536;

    public static async Task<string> ReadAsync(IFormFile file, string? libreOfficePath, CancellationToken token)
    {
        if (file.Length is <= 0 or > ExcelTableReader.MaxFileBytes)
            throw new BusinessRuleException("Chọn file có dung lượng tối đa 2 MB.");

        try
        {
            var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
            if (extension is ".xls" or ".xlsx")
            {
                var rows = await ExcelTableReader.ReadFirstSheetAsync(file, 1500, token);
                return string.Join("\n", rows.SelectMany(row => row).OfType<string>());
            }
            if (extension == ".doc")
                return await ConvertDocAsync(file, libreOfficePath, token);

            using var buffer = new MemoryStream();
            await file.CopyToAsync(buffer, token);
            buffer.Position = 0;
            return extension switch
            {
                ".docx" => ReadDocx(buffer),
                ".pdf" => ReadPdf(buffer, token),
                _ => throw new BusinessRuleException("Chỉ nhận .xls, .xlsx, .doc, .docx hoặc .pdf.")
            };
        }
        catch (Exception ex) when (ex is not AppException and not OperationCanceledException)
        {
            throw new BusinessRuleException("Không đọc được file. Kiểm tra định dạng và mẫu câu hỏi rồi thử lại.");
        }
    }

    private static string ReadDocx(Stream stream)
    {
        using var archive = new ZipArchive(stream);
        var entry = archive.GetEntry("word/document.xml") ?? throw new InvalidDataException();
        using var input = entry.Open();
        using var reader = XmlReader.Create(input, new XmlReaderSettings
        {
            MaxCharactersInDocument = 2_000_000,
            DtdProcessing = DtdProcessing.Prohibit
        });
        var document = XDocument.Load(reader);
        XNamespace w = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";
        return string.Join("\n", document.Descendants(w + "p").Select(paragraph =>
            string.Concat(paragraph.Descendants().Select(node =>
                node.Name == w + "t" ? node.Value :
                node.Name == w + "br" || node.Name == w + "cr" ? "\n" :
                node.Name == w + "tab" ? " " : ""))));
    }

    private static string ReadPdf(Stream stream, CancellationToken token)
    {
        using var pdf = PdfDocument.Open(stream);
        if (pdf.NumberOfPages > 80)
            throw new BusinessRuleException("PDF có tối đa 80 trang.");

        var pages = new List<string>();
        foreach (var page in pdf.GetPages())
        {
            token.ThrowIfCancellationRequested();
            pages.Add(ContentOrderTextExtractor.GetText(page));
        }
        var text = string.Join("\n", pages);
        if (string.IsNullOrWhiteSpace(text))
            throw new BusinessRuleException("PDF không có lớp văn bản. Hãy OCR hoặc chuyển sang Word trước khi nhập.");
        return text;
    }

    private static async Task<string> ConvertDocAsync(IFormFile file, string? executable, CancellationToken token)
    {
        if (string.IsNullOrWhiteSpace(executable) || !Path.IsPathFullyQualified(executable))
            throw new BusinessRuleException("Máy chủ chưa cấu hình LibreOffice cho .doc. Bạn có thể lưu file thành .docx để nhập.");

        var folder = Directory.CreateTempSubdirectory("review-doc-");
        try
        {
            var source = Path.Combine(folder.FullName, "source.doc");
            await using (var output = File.Create(source))
                await file.CopyToAsync(output, token);

            var start = new ProcessStartInfo(executable) { UseShellExecute = false, CreateNoWindow = true };
            start.ArgumentList.Add($"-env:UserInstallation={new Uri(Path.Combine(folder.FullName, "profile")).AbsoluteUri}");
            foreach (var argument in new[] { "--headless", "--convert-to", "docx", "--outdir", folder.FullName, source })
                start.ArgumentList.Add(argument);

            using var process = Process.Start(start) ?? throw new InvalidOperationException();
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
            timeout.CancelAfter(TimeSpan.FromSeconds(20));
            try
            {
                await process.WaitForExitAsync(timeout.Token);
            }
            catch (OperationCanceledException)
            {
                if (!process.HasExited) process.Kill(entireProcessTree: true);
                await process.WaitForExitAsync();
                token.ThrowIfCancellationRequested();
                throw new BusinessRuleException("Quá thời gian đọc file .doc. Hãy thử lưu thành .docx.");
            }
            if (process.ExitCode != 0) throw new InvalidDataException();
            using var converted = File.OpenRead(Path.Combine(folder.FullName, "source.docx"));
            return ReadDocx(converted);
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }
}
