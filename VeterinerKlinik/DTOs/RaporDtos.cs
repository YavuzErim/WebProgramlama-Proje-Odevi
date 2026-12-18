namespace VeterinerKlinik.DTOs; // Raporlama ve analiz veri aktarım nesneleri (DTO) ad alanı

// Her bir hizmet türü için randevu dağılımı ve ciro istatistiklerini tutan rapor DTO'su
public class HizmetCiroRaporDto
{
    public int HizmetId { get; set; } // Raporlanan hizmetin kimliği
    public string HizmetAdi { get; set; } = string.Empty; // Hizmetin adı
    public string KlinikAdi { get; set; } = string.Empty; // Hizmetin sunulduğu kliniğin adı
    public decimal BirimUcret { get; set; } // Hizmetin güncel birim ücreti (TL)
    public int ToplamRandevuSayisi { get; set; } // Bu hizmet için alınmış tüm randevuların toplam adedi
    public int TamamlananSayisi { get; set; } // Durumu Tamamlandi olan randevuların adedi
    public int OnaylananSayisi { get; set; } // Durumu Onaylandi olan randevuların adedi
    public int BekleyenSayisi { get; set; } // Durumu Bekliyor olan randevuların adedi
    public int IptalRedSayisi { get; set; } // Durumu IptalEdildi veya Reddedildi olan randevuların toplam adedi
    public decimal ToplamCiro { get; set; } // İptal/red dışındaki (veya onaylı/tamamlanan) beklenen + gerçekleşen toplam ciro
    public decimal GerceklesenCiro { get; set; } // Yalnızca Tamamlandi durumundaki randevulardan elde edilen kesinleşmiş ciro
}

// Admin Dashboard ve /api/raporlar/ozet ucu için sistem geneli özet istatistiklerini taşıyan DTO
public class GenelOzetRaporDto
{
    public int ToplamKlinik { get; set; } // Sistemde kayıtlı toplam klinik sayısı
    public int ToplamHizmet { get; set; } // Sistemde tanımlı toplam hizmet sayısı
    public int ToplamVeteriner { get; set; } // Sistemde kayıtlı toplam veteriner hekim sayısı
    public int ToplamEvcilHayvan { get; set; } // Sisteme kayıtlı toplam evcil hayvan sayısı
    public int ToplamRandevu { get; set; } // Sistemdeki tüm randevuların toplam sayısı
    public int BekleyenRandevu { get; set; } // Onay bekleyen (Bekliyor durumundaki) randevuların sayısı
    public decimal ToplamCiro { get; set; } // Sistem geneli hesaplanan toplam ciro (TL)
    public List<HizmetCiroRaporDto> HizmetBazliRaporlar { get; set; } = []; // Hizmet bazında detaylandırılmış ciro ve adet raporu listesi
}
