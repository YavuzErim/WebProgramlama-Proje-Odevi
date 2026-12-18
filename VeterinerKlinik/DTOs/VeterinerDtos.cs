namespace VeterinerKlinik.DTOs; // Veteriner, hizmet ve müsaitlik veri aktarım nesneleri (DTO) ad alanı

// Bir hizmetin özet bilgilerini veteriner listelerinde göstermek için kullanılan hafif DTO
public class HizmetOzetDto
{
    public int Id { get; set; } // Hizmetin benzersiz kimliği
    public string Ad { get; set; } = string.Empty; // Hizmetin adı
    public int SureDakika { get; set; } // Hizmet süresi (dakika)
    public decimal Ucret { get; set; } // Hizmetin güncel ücreti (TL)
    public string KlinikAdi { get; set; } = string.Empty; // Hizmetin bağlı olduğu kliniğin adı
}

// Veteriner hekimin haftalık bir çalışma gününe ait müsaitlik aralığını temsil eden DTO
public class MusaitlikDto
{
    public int Id { get; set; } // Müsaitlik kaydının kimliği
    public DayOfWeek Gun { get; set; } // Haftanın günü (DayOfWeek enum değeri)
    public string GunAdi { get; set; } = string.Empty; // Günün Türkçe adı (Pazartesi, Salı vb.)
    public string BaslangicSaati { get; set; } = string.Empty; // "HH:mm" biçiminde mesai başlangıç saati
    public string BitisSaati { get; set; } = string.Empty; // "HH:mm" biçiminde mesai bitiş saati
    public bool AktifMi { get; set; } // Bu müsaitlik diliminin aktif olup olmadığı
}

// Veteriner hekimleri hizmetleri ve çalışma saatleriyle birlikte listelemek için kullanılan DTO
public class VeterinerListDto
{
    public int Id { get; set; } // Veteriner hekimin kimliği
    public string AdSoyad { get; set; } = string.Empty; // Hekimin adı soyadı
    public string Unvan { get; set; } = string.Empty; // Hekimin mesleki unvanı
    public string TamAd => $"{Unvan} {AdSoyad}".Trim(); // Unvan ve AdSoyad birleştirilerek üretilen hesaplanmış tam ad
    public string UzmanlikAlani { get; set; } = string.Empty; // Hekimin uzmanlık alanı
    public string? Biyografi { get; set; } // Hekimin opsiyonel biyografisi
    public int KlinikId { get; set; } // Görev yaptığı kliniğin kimliği
    public string KlinikAdi { get; set; } = string.Empty; // Görev yaptığı kliniğin adı
    public bool AktifMi { get; set; } // Hekimin aktif görevde olup olmadığı
    public List<HizmetOzetDto> Hizmetler { get; set; } = []; // Hekimin verebildiği hizmetlerin özet listesi
    public List<MusaitlikDto> Musaitlikler { get; set; } = []; // Hekimin haftalık çalışma saatleri listesi
}

// Belirli bir tarih ve hizmet için randevuya uygun hekimleri ve boş saat slotlarını döndüren DTO (REST API & MCP)
public class UygunHekimDto
{
    public int VeterinerId { get; set; } // Uygun bulunan veteriner hekimin kimliği
    public string VeterinerTamAd { get; set; } = string.Empty; // Hekimin unvan + ad soyad bilgisi
    public string UzmanlikAlani { get; set; } = string.Empty; // Hekimin uzmanlık alanı
    public string KlinikAdi { get; set; } = string.Empty; // Hekimin görev yaptığı kliniğin adı
    public int HizmetId { get; set; } // Sorgulanan hizmetin kimliği
    public string HizmetAdi { get; set; } = string.Empty; // Sorgulanan hizmetin adı
    public int SureDakika { get; set; } // Hizmetin süresi (slot hesaplamasında kullanılır)
    public decimal Ucret { get; set; } // Hizmetin ücreti (TL)
    public string Tarih { get; set; } = string.Empty; // Sorgulanan tarih ("yyyy-MM-dd" formatında)
    public List<string> UygunSaatler { get; set; } = []; // Çakışmayan ve randevu alınabilir boş başlangıç saatleri (ör. "09:00", "09:30")
}
