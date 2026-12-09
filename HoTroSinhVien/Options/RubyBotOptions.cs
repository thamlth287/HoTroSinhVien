using System.ComponentModel.DataAnnotations;

namespace HoTroSinhVien.Options;

public sealed class RubyBotOptions
{
    public const string SectionName = "RubyBot";

    public string BaseUrl { get; set; } = "http://127.0.0.1:5005/";

    [Range(10, 300)]
    public int TimeoutSeconds { get; set; } = 180;

    public bool HasValidBaseUrl() =>
        Uri.TryCreate(BaseUrl, UriKind.Absolute, out var uri)
        && uri.Scheme is "http" or "https"
        && string.IsNullOrEmpty(uri.UserInfo)
        && string.IsNullOrEmpty(uri.Query)
        && string.IsNullOrEmpty(uri.Fragment);
}