namespace HoTroSinhVien.Common;

/// <summary>Quy tắc môn học.</summary>
public static class CourseRules
{
    /// <summary>Mã học phần: 2-20 ký tự gồm chữ không dấu, số, dấu chấm, gạch ngang, gạch dưới.</summary>
    public const string CodePattern = @"^\s*[A-Za-z0-9._-]{2,20}\s*$";

    public const string CodeMessage = "Mã học phần dài 2-20 ký tự, chỉ gồm chữ không dấu, số, dấu chấm, dấu - hoặc _.";

    public const int CodeMaxLength = 20;

    public const int NameMaxLength = 200;

    public const int MinCredits = 1;

    public const int MaxCredits = 15;

    /// <summary>Chuẩn hoá mã: bỏ khoảng trắng hai đầu, viết hoa -> "atcbmm1" và "ATCBMM1" là một môn.</summary>
    public static string NormalizeCode(string code) => code.Trim().ToUpperInvariant();

    /// <summary>Khoá so tên môn: NFC, chữ thường, gộp khoảng trắng, mọi loại gạch (– — ‑) thành "-" và bỏ khoảng trắng quanh gạch.
    /// "Triết học Mác – Lênin" và "Triết học Mác - Lênin" cho cùng một khoá.</summary>
    public static string NameKey(string? name)
    {
        var text = (name ?? string.Empty).Normalize(System.Text.NormalizationForm.FormC).ToLowerInvariant()
            .Replace('–', '-').Replace('—', '-').Replace('‑', '-').Replace('−', '-');
        text = string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return text.Replace(" - ", "-").Replace(" -", "-").Replace("- ", "-");
    }

    /// <summary>Gộp khoảng trắng thừa trong tên môn.</summary>
    public static string NormalizeName(string name) =>
        string.Join(' ', name.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
}
