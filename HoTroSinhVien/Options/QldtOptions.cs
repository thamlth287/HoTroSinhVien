namespace HoTroSinhVien.Options;

/// <summary>Cấu hình kết nối QLĐT của KMA (mục "Qldt" trong appsettings.json, không bắt buộc - có giá trị mặc định).</summary>
public class QldtOptions
{
    public const string SectionName = "Qldt";

    /// <summary>Địa chỉ QLĐT.</summary>
    public string BaseUrl { get; set; } = "http://qldt.actvn.edu.vn";

    /// <summary>Thời gian chờ mỗi yêu cầu tới QLĐT (giây).</summary>
    public int TimeoutSeconds { get; set; } = 30;

    /// <summary>QLĐT KMA hiện nhận mật khẩu GỐC (đã thử thật 29/10/2026).</summary>
    public bool UseMd5Password { get; set; }

    /// <summary>Mỗi sinh viên tối đa bấy nhiêu lần kết nối QLĐT trong một cửa sổ thời gian.</summary>
    public int MaxAttemptsPerWindow { get; set; } = 5;

    public int WindowMinutes { get; set; } = 10;
}
