//check
using System.Net;
using System.Security.Cryptography;
using System.Text;
using HtmlAgilityPack;

namespace HoTroSinhVien.Services.Qldt;

/// <summary>Kết nối tới QLĐT của KMA (phần mềm CMCSoft, ASP.NET WebForms).</summary>
public sealed class KmaQldtClient : IDisposable
{
    public const string Root = "/CMCSoft.IU.Web.Info";
    public const string StudentTimeTablePath = Root + "/Reports/Form/StudentTimeTable.aspx";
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
        Console.WriteLine($"QLDT BaseUrl: {baseUrl}");
        Console.WriteLine($"QLDT UseMd5Password: {_useMd5Password}");
    }

    public record LoginResult(bool Success, string? Error, bool LayoutChanged = false);

    public record Profile(string StudentCode, string FullName);

    /// <summary>Đăng nhập bằng mã SV + mật khẩu QLĐT.</summary>
    public async Task<LoginResult> LoginAsync(string studentCode, string password, CancellationToken ct = default)
    {
        // 1.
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

        // 2.
        var actionUrl = FormAction(loginPage, loginUrl);

        using var request = new HttpRequestMessage(
            HttpMethod.Post, actionUrl)
        {
            Content = new FormUrlEncodedContent(form)
        };

        request.Headers.Referrer = loginUrl;

        using var postRes = await _http.SendAsync(request, ct);

        Console.WriteLine($"Login URL: {loginUrl}");
        Console.WriteLine($"Form Action: {actionUrl}");
        Console.WriteLine($"Final URL: {postRes.RequestMessage?.RequestUri}");
        Console.WriteLine($"Status Code: {postRes.StatusCode}");

        // 3.
        var afterHtml = await postRes.Content.ReadAsStringAsync(ct);
        var after = Load(afterHtml);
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

    /// <summary>GET trang thời khóa biểu bằng cookie của phiên đăng nhập hiện tại.</summary>
    public async Task<(Uri Url, string Html)> GetStudentTimeTablePageAsync(CancellationToken ct = default)
    {
        var page = await GetPageAsync(StudentTimeTablePath, ct);
        EnsureStudentTimeTablePage(page.Url, page.Html);
        return page;
    }

    /// <summary>Kiểm tra trang sau GET/postback, tránh đọc nhầm trang đăng nhập hoặc trang khác.</summary>
    public void EnsureStudentTimeTablePage(Uri url, string html)
    {
        var expected = new Uri(_http.BaseAddress!, StudentTimeTablePath);
        if (url.AbsolutePath.EndsWith("/Login.aspx", StringComparison.OrdinalIgnoreCase)
            || Load(html).DocumentNode.SelectSingleNode("//input[@name='txtPassword']") is not null)
        {
            throw new HttpRequestException("Phiên đăng nhập QLĐT đã hết hạn.");
        }

        if (!url.Host.Equals(expected.Host, StringComparison.OrdinalIgnoreCase)
            || url.Scheme != expected.Scheme
            || url.Port != expected.Port
            || !url.AbsolutePath.Equals(expected.AbsolutePath, StringComparison.OrdinalIgnoreCase))
        {
            throw new HttpRequestException("QLĐT không trả về đúng trang StudentTimeTable.aspx.");
        }
    }

    // dùng cho các bước đồng bộ sau (+)

    /// <summary>GET một trang -> URL cuối sau chuyển hướng + HTML.</summary>
    public async Task<(Uri Url, string Html)> GetPageAsync(string pathOrUrl, CancellationToken ct = default)
    {
        using var res = await _http.GetAsync(pathOrUrl, ct);
        res.EnsureSuccessStatusCode();
        var html = await res.Content.ReadAsStringAsync(ct);
        return (res.RequestMessage?.RequestUri ?? new Uri(_http.BaseAddress!, pathOrUrl), html);
    }

    /// <summary>POST form (ASP.NET postback) tới đúng URL của trang -> HTML trả về.</summary>
    public async Task<string> PostPageAsync(Uri url, Dictionary<string, string> form, CancellationToken ct = default) =>
        (await PostFormAsync(url, url, form, ct)).Html;

    /// <summary>Kết quả gửi form: URL cuối, có bị chuyển hướng sang GET không, HTML.</summary>
    public record PostResult(Uri FinalUrl, bool RedirectedToGet, string Html);

    /// <summary>
    /// Gửi form như trình duyệt: tới địa chỉ action của form, kèm Referer là trang đang mở.
    /// Báo lại nếu máy chủ chuyển hướng (khi đó HttpClient đổi POST thành GET và dữ liệu form bị bỏ).
    /// </summary>
    public async Task<PostResult> PostFormAsync(Uri actionUrl, Uri pageUrl, Dictionary<string, string> form, CancellationToken ct = default)
    {
        using var req = new HttpRequestMessage(HttpMethod.Post, actionUrl) { Content = new FormUrlEncodedContent(form) };
        req.Headers.Referrer = pageUrl;
        using var res = await _http.SendAsync(req, ct);
        res.EnsureSuccessStatusCode();
        var final = res.RequestMessage?.RequestUri ?? actionUrl;
        var redirected = res.RequestMessage?.Method != HttpMethod.Post;
        return new(final, redirected, await res.Content.ReadAsStringAsync(ct));
    }

    /// <summary>Địa chỉ gửi form = thuộc tính action của form, tính theo trang đang mở (giống trình duyệt).</summary>
    public static Uri FormAction(HtmlDocument doc, Uri pageUrl)
    {
        var action = WebUtility.HtmlDecode(doc.DocumentNode.SelectSingleNode("//form")?.GetAttributeValue("action", "") ?? "").Trim();
        return action.Length > 0 && Uri.TryCreate(pageUrl, action, out var url)
               && url.Host.Equals(pageUrl.Host, StringComparison.OrdinalIgnoreCase)
               && url.Scheme == pageUrl.Scheme && url.Port == pageUrl.Port
            ? url
            : pageUrl;   // action rỗng hoặc trỏ sang máy khác: gửi về chính trang
    }

    public static HtmlDocument Load(string html)
    {
        var d = new HtmlDocument();
        d.LoadHtml(html);
        return d;
    }

    /// <summary>Lấy các ô trình duyệt sẽ gửi (trừ nút bấm, ô đánh dấu, ô bị khoá, nút chọn chưa chọn) và select đang chọn: __VIEWSTATE, __EVENTVALIDATION...</summary>
    public static Dictionary<string, string> ReadFormFields(HtmlDocument doc)
    {
        var data = new Dictionary<string, string>();
        foreach (var input in doc.DocumentNode.SelectNodes("//form//input") ?? Enumerable.Empty<HtmlNode>())
        {
            var type = input.GetAttributeValue("type", "text").ToLowerInvariant();
            var name = input.GetAttributeValue("name", "");
            if (name.Length == 0 || type is "submit" or "checkbox" or "button" or "image" or "file") continue;
            if (input.Attributes.Contains("disabled")) continue;                   // trình duyệt không gửi ô bị khoá
            if (type == "radio" && !input.Attributes.Contains("checked")) continue; // chỉ gửi nút chọn đang được chọn
            data[name] = WebUtility.HtmlDecode(input.GetAttributeValue("value", ""));
        }
        foreach (var select in doc.DocumentNode.SelectNodes("//form//select") ?? Enumerable.Empty<HtmlNode>())
        {
            var name = select.GetAttributeValue("name", "");
            if (name.Length == 0 || select.Attributes.Contains("disabled")) continue;
            var chosen = select.SelectSingleNode("./option[@selected]") ?? select.SelectSingleNode("./option");
            data[name] = chosen?.GetAttributeValue("value", "") ?? "";
        }
        return data;
    }

    /// <summary>Gộp khoảng trắng, giải mã &amp;nbsp; ...</summary>
    public static string? Clean(string? s) =>
        s is null ? null : string.Join(' ', WebUtility.HtmlDecode(s).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    /// <summary>Bỏ khoảng trắng và ký tự ẩn (BOM, zero-width…) hay dính vào khi dán mã SV.</summary>
    private static string Sanitize(string s) =>
        new(s.Where(c => !char.IsWhiteSpace(c) && !char.IsControl(c)
                         && char.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.Format).ToArray());

    private static string Md5Hex(string s) => Convert.ToHexString(MD5.HashData(Encoding.UTF8.GetBytes(s))).ToLowerInvariant();

    public void Dispose() => _http.Dispose();
}
