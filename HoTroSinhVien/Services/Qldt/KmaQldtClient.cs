using System.Net;
using System.Security.Cryptography;
using System.Text;
using HtmlAgilityPack;

namespace HoTroSinhVien.Services.Qldt;

/// <summary>
/// Kết nối tới QLĐT của KMA (phần mềm CMCSoft, ASP.NET WebForms). Chuyển từ code mẫu KmaTkb.
/// Mỗi lần đồng bộ tạo MỘT đối tượng, dùng xong Dispose -> cookie phiên QLĐT mất theo, không lưu ở đâu cả.
/// Mật khẩu chỉ nằm trong form gửi đi, không giữ lại trong đối tượng, không ghi log.
/// </summary>
public sealed class KmaQldtClient : IDisposable
{
    public const string Root = "/CMCSoft.IU.Web.info";
    private readonly HttpClient _http;
    private readonly bool _useMd5Password;

    public KmaQldtClient(string baseUrl, TimeSpan timeout, bool useMd5Password)
    {
        var handler = new HttpClientHandler
        {
            CookieContainer = new CookieContainer(),   // cookie QLĐT chỉ sống trong đối tượng này
            UseCookies = true,
            AllowAutoRedirect = true,
        };
        _http = new HttpClient(handler) { BaseAddress = new Uri(baseUrl), Timeout = timeout };
        _http.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (HoTroSinhVien; sinh-vien-KMA)");
        _useMd5Password = useMd5Password;
    }

    public record LoginResult(bool Success, string? Error, bool LayoutChanged = false);

    public record Profile(string StudentCode, string FullName);

    /// <summary>Đăng nhập bằng mã SV + mật khẩu QLĐT.</summary>
    public async Task<LoginResult> LoginAsync(string studentCode, string password, CancellationToken ct = default)
    {
        // 1. Mở trang đăng nhập. Lấy URL THẬT sau chuyển hướng: nếu POST vào URL cũ, server chuyển hướng 301/302
        //    và HttpClient đổi POST thành GET -> mất dữ liệu form.
        using var getRes = await _http.GetAsync($"{Root}/Login.aspx", ct);
        var loginUrl = getRes.RequestMessage?.RequestUri ?? new Uri(_http.BaseAddress!, $"{Root}/Login.aspx");
        if (!getRes.IsSuccessStatusCode)
        {
            return new(false, $"QLĐT trả về mã {(int)getRes.StatusCode} khi mở trang đăng nhập.");
        }

        var loginPage = Load(await getRes.Content.ReadAsStringAsync(ct));
        var form = ReadFormFields(loginPage);
        if (!form.ContainsKey("txtUserName") || !form.ContainsKey("txtPassword"))
        {
            return new(false, "Trang đăng nhập QLĐT không có ô tên đăng nhập/mật khẩu như trước.", LayoutChanged: true);
        }

        form["txtUserName"] = Sanitize(studentCode).ToUpperInvariant();
        form["txtPassword"] = _useMd5Password ? Md5Hex(password) : password;
        // Nút đăng nhập: lấy đúng tên/giá trị đang có trên trang thay vì đoán
        var submit = loginPage.DocumentNode.SelectSingleNode("//form//input[@type='submit']");
        form[submit?.GetAttributeValue("name", "btnSubmit") ?? "btnSubmit"] =
            WebUtility.HtmlDecode(submit?.GetAttributeValue("value", "Đăng nhập") ?? "Đăng nhập");

        // 2. Gửi form tới đúng URL vừa mở
        using var postRes = await _http.PostAsync(loginUrl, new FormUrlEncodedContent(form), ct);
        var after = Load(await postRes.Content.ReadAsStringAsync(ct));
        form.Clear();   // không giữ mật khẩu lâu hơn cần thiết

        // 3. Có thông báo lỗi -> sai; vẫn còn ô mật khẩu -> chưa vào được; còn lại -> đã vào
        var error = Clean(after.DocumentNode.SelectSingleNode("//*[@id='lblErrorInfo']")?.InnerText);
        if (!string.IsNullOrEmpty(error))
        {
            return new(false, $"QLĐT báo: {error}");
        }
        if (after.DocumentNode.SelectSingleNode("//input[@name='txtPassword']") is not null)
        {
            return new(false, "Gửi đăng nhập xong QLĐT vẫn ở trang đăng nhập nhưng không báo lỗi.", LayoutChanged: true);
        }
        if (!postRes.IsSuccessStatusCode)
        {
            return new(false, $"QLĐT trả về mã {(int)postRes.StatusCode} sau khi gửi đăng nhập.");
        }
        return new(true, null);
    }

    /// <summary>Đọc mã SV và họ tên ở trang Hồ sơ sinh viên (để đối chiếu đúng tài khoản).</summary>
    public async Task<Profile?> GetProfileAsync(CancellationToken ct = default)
    {
        var (_, html) = await GetPageAsync($"{Root}/StudentProfileNew/HoSoSinhVien.aspx", ct);
        var doc = Load(html);
        string? Val(string name) => Clean(doc.DocumentNode.SelectSingleNode($"//input[@name='{name}']")?.GetAttributeValue("value", ""));

        var code = Val("txtMaSV");
        if (string.IsNullOrEmpty(code))
        {
            return null;   // phiên hết hạn hoặc trang đổi giao diện
        }
        var fullName = string.Join(' ', new[] { Val("txtHoDem"), Val("txtTen") }.Where(x => !string.IsNullOrEmpty(x)));
        return new(code, fullName);
    }

    // ---------------------------------------------------------------- dùng cho các bước đồng bộ sau (D4.3+)

    /// <summary>GET một trang -> URL cuối sau chuyển hướng + HTML.</summary>
    public async Task<(Uri Url, string Html)> GetPageAsync(string pathOrUrl, CancellationToken ct = default)
    {
        using var res = await _http.GetAsync(pathOrUrl, ct);
        res.EnsureSuccessStatusCode();
        var html = await res.Content.ReadAsStringAsync(ct);
        return (res.RequestMessage?.RequestUri ?? new Uri(_http.BaseAddress!, pathOrUrl), html);
    }

    /// <summary>POST form (ASP.NET postback) tới đúng URL của trang -> HTML trả về.</summary>
    public async Task<string> PostPageAsync(Uri url, Dictionary<string, string> form, CancellationToken ct = default)
    {
        using var res = await _http.PostAsync(url, new FormUrlEncodedContent(form), ct);
        res.EnsureSuccessStatusCode();
        return await res.Content.ReadAsStringAsync(ct);
    }

    public static HtmlDocument Load(string html)
    {
        var d = new HtmlDocument();
        d.LoadHtml(html);
        return d;
    }

    /// <summary>Lấy mọi input (trừ submit/checkbox) và select đang chọn trong form: __VIEWSTATE, __EVENTVALIDATION...</summary>
    public static Dictionary<string, string> ReadFormFields(HtmlDocument doc)
    {
        var data = new Dictionary<string, string>();
        foreach (var input in doc.DocumentNode.SelectNodes("//form//input") ?? Enumerable.Empty<HtmlNode>())
        {
            var type = input.GetAttributeValue("type", "text").ToLowerInvariant();
            var name = input.GetAttributeValue("name", "");
            if (name.Length == 0 || type is "submit" or "checkbox" or "button" or "image") continue;
            data[name] = WebUtility.HtmlDecode(input.GetAttributeValue("value", ""));
        }
        foreach (var select in doc.DocumentNode.SelectNodes("//form//select") ?? Enumerable.Empty<HtmlNode>())
        {
            var name = select.GetAttributeValue("name", "");
            if (name.Length == 0) continue;
            var chosen = select.SelectSingleNode("./option[@selected]") ?? select.SelectSingleNode("./option");
            data[name] = chosen?.GetAttributeValue("value", "") ?? "";
        }
        return data;
    }

    /// <summary>Gộp khoảng trắng, giải mã &amp;nbsp; ...</summary>
    public static string? Clean(string? s) =>
        s is null ? null : string.Join(' ', WebUtility.HtmlDecode(s).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    /// <summary>Bỏ khoảng trắng và ký tự ẩn (BOM, zero-width...) hay dính vào khi dán mã SV.</summary>
    private static string Sanitize(string s) =>
        new(s.Where(c => !char.IsWhiteSpace(c) && !char.IsControl(c)
                         && char.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.Format).ToArray());

    private static string Md5Hex(string s) => Convert.ToHexString(MD5.HashData(Encoding.UTF8.GetBytes(s))).ToLowerInvariant();

    public void Dispose() => _http.Dispose();
}
