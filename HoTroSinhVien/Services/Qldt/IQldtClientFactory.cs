namespace HoTroSinhVien.Services.Qldt;

/// <summary>Tạo KmaQldtClient mới cho MỖI lần đồng bộ (cookie riêng).</summary>
public interface IQldtClientFactory
{
    KmaQldtClient Create();
}
