namespace VeterinerKlinik.DTOs; // API, MCP ve servis katmanı veri aktarım nesneleri (DTO) ad alanı

// Tek bir aşı kaydını durum ve kalan gün bilgisiyle birlikte dışa aktaran DTO
public class AsiKaydiDto
{
    public int Id { get; set; } // Aşı kaydının benzersiz kimliği
    public int EvcilHayvanId { get; set; } // Aşının ait olduğu evcil hayvanın kimliği
    public string EvcilHayvanAdi { get; set; } = string.Empty; // Aşının yapıldığı evcil hayvanın adı
    public string AsiAdi { get; set; } = string.Empty; // Uygulanan aşının adı (ör. Kuduz Aşısı)
    public DateOnly YapildigiTarih { get; set; } // Aşının uygulandığı tarih
    public DateOnly? SonrakiDozTarihi { get; set; } // Varsa bir sonraki tekrar (rapel) doz tarihi
    public string? VeterinerAdi { get; set; } // Aşıyı uygulayan veteriner hekimin adı (opsiyonel)
    public string? Notlar { get; set; } // Aşıya ilişkin ek klinik notlar (opsiyonel)
    public string Durum { get; set; } = string.Empty; // Hesaplanan aşı durumu metni (ör. Gecikmiş, Yaklaşıyor, Planlandı, Tamamlandı)
    public int? KalanGun { get; set; } // Sonraki doz tarihine kalan gün sayısı (geçtiyse negatif, tarih yoksa null)
}

// Bir evcil hayvanın tüm aşı geçmişini kategorize edilmiş listeler halinde sunan DTO (REST API & MCP)
public class HayvanAsiTakvimiDto
{
    public int EvcilHayvanId { get; set; } // Takvimi sorgulanan evcil hayvanın kimliği
    public string HayvanAdi { get; set; } = string.Empty; // Evcil hayvanın adı
    public string Tur { get; set; } = string.Empty; // Evcil hayvanın türü (Kedi, Köpek vb.)
    public string Irk { get; set; } = string.Empty; // Evcil hayvanın ırkı
    public List<AsiKaydiDto> GecmisAsilar { get; set; } = []; // Yapılmış tüm aşı kayıtlarının listesi
    public List<AsiKaydiDto> YaklasanAsilar { get; set; } = []; // Sonraki doz tarihi gelecekte olan yaklaşan aşılar listesi
    public List<AsiKaydiDto> GecikmisAsilar { get; set; } = []; // Sonraki doz tarihi geçmiş (gecikmiş) aşılar listesi
}
