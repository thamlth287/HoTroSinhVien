namespace HoTroSinhVien.Common;

/// <summary>
/// Quy tắc tài khoản sinh viên KMA (BR-01).
/// Gom vào MỘT chỗ: đổi định dạng mã SV hoặc tên miền email chỉ cần sửa file này.
/// </summary>
public static class StudentAccountRules
{
    /// <summary>Tên miền email trường.</summary>
    public const string SchoolEmailDomain = "actvn.edu.vn";

    /// <summary>Mã SV: 2 chữ cái + 6 chữ số, VD CT080101 (cho phép khoảng trắng thừa, chữ thường khi nhập).</summary>
    public const string StudentCodePattern = @"^\s*[ACDacd][Tt]\d{6}\s*$";

    /// <summary>Email trường: &lt;mã SV&gt;@actvn.edu.vn, không phân biệt hoa thường khi nhập.</summary>
    public const string SchoolEmailPattern = @"^\s*[ACDacd][Tt]\d{6}@[Aa][Cc][Tt][Vv][Nn]\.[Ee][Dd][Uu]\.[Vv][Nn]\s*$";

    /// <summary>Email trường tương ứng với mã SV: CT080101 -> ct080101@actvn.edu.vn.</summary>
    public static string SchoolEmailOf(string studentCode) =>
        $"{studentCode.Trim().ToUpperInvariant()}@{SchoolEmailDomain}";
}