using HoTroSinhVien.Options;
using Microsoft.Extensions.Options;

namespace HoTroSinhVien.Services.Qldt;

public sealed class QldtClientFactory : IQldtClientFactory
{
    private readonly QldtOptions _options;

    public QldtClientFactory(IOptions<QldtOptions> options)
    {
        _options = options.Value;
    }

    public KmaQldtClient Create() =>
        new(_options.BaseUrl, TimeSpan.FromSeconds(_options.TimeoutSeconds), _options.UseMd5Password);
}
