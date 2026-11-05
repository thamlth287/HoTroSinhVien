namespace HoTroSinhVien.Common;

/// <summary>Quy tắc hồ sơ cá nhân (BR-07) - dùng chung cho DTO và cấu hình CSDL.</summary>
public static class ProfileRules
{
    /// <summary>BR-07: số điện thoại gồm 10 chữ số, bắt đầu bằng 0.</summary>
    public const string PhonePattern = @"^0\d{9}$";

    /// <summary>BR-07: tuổi tối thiểu tính theo ngày sinh.</summary>
    public const int MinAge = 16;

    /// <summary>Khóa: 2 chữ cái + 1-2 chữ số, VD CT8, AT19, DT7.</summary>
    public const string CohortPattern = @"^[A-Za-z]{2}\d{1,2}$";

    /// <summary>Lớp hành chính: khóa + tối đa 4 ký tự chữ/số, VD CT8D, AT19A.</summary>
    public const string ClassNamePattern = @"^[A-Za-z]{2}\d{1,2}[A-Za-z0-9]{0,4}$";
}

/// <summary>Giá trị hợp lệ của users.gender (khớp CHECK chk_users_gender).</summary>
public static class Genders
{
    public const string Male = "MALE";
    public const string Female = "FEMALE";
    public const string Other = "OTHER";

    public const string Pattern = "^(?i:MALE|FEMALE|OTHER)$"; // không phân biệt hoa thường
}