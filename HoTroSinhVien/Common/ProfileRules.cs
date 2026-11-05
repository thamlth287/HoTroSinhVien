namespace HoTroSinhVien.Common;

/// <summary>Quy tắc hồ sơ cá nhân (BR-07) - dùng chung cho DTO và cấu hình CSDL.</summary>
public static class ProfileRules
{
    /// <summary>BR-07: số điện thoại gồm 10 chữ số, bắt đầu bằng 0.</summary>
    public const string PhonePattern = @"^0\d{9}$";

    /// <summary>BR-07: tuổi tối thiểu tính theo ngày sinh.</summary>
    public const int MinAge = 16;

    /// <summary>
    /// Lớp hành chính: chữ, số, dấu gạch ngang, 3-20 ký tự, VD CT8B, AT20-ATTT1.
    /// Phải bắt đầu bằng khóa của sinh viên (kiểm tra trong ProfileService vì cần biết khóa).
    /// </summary>
    public const string ClassNamePattern = @"^\s*[A-Za-z0-9-]{3,20}\s*$";
}

/// <summary>Giá trị hợp lệ của users.gender (khớp CHECK chk_users_gender).</summary>
public static class Genders
{
    public const string Male = "MALE";
    public const string Female = "FEMALE";
    public const string Other = "OTHER";

    public const string Pattern = "^(?i:MALE|FEMALE|OTHER)$"; // không phân biệt hoa thường
}