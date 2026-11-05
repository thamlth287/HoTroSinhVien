namespace HoTroSinhVien.Common;

/// <summary>
/// Quy tắc tài khoản sinh viên KMA (BR-01).
/// Gom vào MỘT chỗ: đổi định dạng mã SV hoặc tên miền email chỉ cần sửa file này.
///
/// Cấu trúc mã SV, VD CT080248:
///   CT = ngành (AT: An toàn thông tin, CT: Công nghệ thông tin, DT: Kỹ thuật điện tử viễn thông)
///   08 = khóa 8  -> khóa "CT8"
///   02 = lớp thứ 2 -> lớp B -> lớp hành chính "CT8B"
///   48 = số thứ tự của sinh viên
/// </summary>
public static class StudentAccountRules
{
    /// <summary>Tên miền email trường.</summary>
    public const string SchoolEmailDomain = "actvn.edu.vn";

    /// <summary>Phần lõi của mã SV: ngành AT|CT|DT + khóa 01-99 + lớp 01-26 (A-Z) + 2 số thứ tự.</summary>
    private const string StudentCodeCore = @"(?i:AT|CT|DT)(?:0[1-9]|[1-9]\d)(?:0[1-9]|1\d|2[0-6])\d{2}";

    /// <summary>Mã SV, VD CT080101 (cho phép khoảng trắng thừa, chữ thường khi nhập).</summary>
    public const string StudentCodePattern = @"^\s*" + StudentCodeCore + @"\s*$";

    public const string StudentCodeMessage =
        "Mã sinh viên gồm mã ngành AT, CT hoặc DT và 6 chữ số (khóa, lớp, số thứ tự), VD: CT080101.";

    /// <summary>Email trường: &lt;mã SV&gt;@actvn.edu.vn, không phân biệt hoa thường khi nhập.</summary>
    public const string SchoolEmailPattern = @"^\s*" + StudentCodeCore + @"@(?i:actvn\.edu\.vn)\s*$";

    /// <summary>Tên ngành theo 2 chữ cái đầu của mã SV.</summary>
    public static readonly IReadOnlyDictionary<string, string> Majors = new Dictionary<string, string>
    {
        ["AT"] = "An toàn thông tin",
        ["CT"] = "Công nghệ thông tin",
        ["DT"] = "Kỹ thuật điện tử viễn thông"
    };

    /// <summary>
    /// Email trường tương ứng với mã SV, phần trước @ VIẾT HOA: CT080101 -> CT080101@actvn.edu.vn.
    /// (Thực nghiệm 04/11/2026: hộp thư trường nhận được thư gửi tới địa chỉ viết hoa.)
    /// </summary>
    public static string SchoolEmailOf(string studentCode) =>
        $"{studentCode.Trim().ToUpperInvariant()}@{SchoolEmailDomain}";

    /// <summary>
    /// Tách mã SV (đã hợp lệ theo StudentCodePattern) thành ngành, khóa, lớp.
    /// CT080248 -> ngành "Công nghệ thông tin", khóa "CT8", lớp "CT8B".
    /// </summary>
    public static StudentCodeInfo Parse(string studentCode)
    {
        var code = studentCode.Trim().ToUpperInvariant();
        var majorCode = code[..2];
        var cohortNumber = int.Parse(code.Substring(2, 2));
        var classNumber = int.Parse(code.Substring(4, 2));
        var cohort = $"{majorCode}{cohortNumber}";
        var classLetter = (char)('A' + classNumber - 1);

        return new StudentCodeInfo(code, majorCode, Majors[majorCode], cohort, $"{cohort}{classLetter}");
    }
    
    /// <summary>Như Parse nhưng trả null nếu mã không đúng định dạng (VD tài khoản tạo trước khi có quy tắc mới).</summary>
    public static StudentCodeInfo? TryParse(string? studentCode) =>
        studentCode is not null && System.Text.RegularExpressions.Regex.IsMatch(studentCode, StudentCodePattern)
            ? Parse(studentCode)
            : null;
}

/// <summary>Thông tin suy ra từ mã sinh viên.</summary>
/// <param name="MajorCode">AT | CT | DT.</param>
/// <param name="Cohort">Khóa, VD CT8.</param>
/// <param name="ClassName">Lớp hành chính, VD CT8B.</param>
public sealed record StudentCodeInfo(string Code, string MajorCode, string MajorName, string Cohort, string ClassName);