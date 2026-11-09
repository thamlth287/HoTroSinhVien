namespace HoTroSinhVien.Services.Qldt;

/// <summary>Tạo KmaQldtClient mới cho MỖI lần đồng bộ (cookie riêng). Tách ra để kiểm thử có thể thay QLĐT giả.</summary>
public interface IQldtClientFactory
{
    KmaQldtClient Create();
}
