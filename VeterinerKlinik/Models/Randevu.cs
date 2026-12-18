using System.ComponentModel.DataAnnotations; // [Required], [StringLength], [Display] doğrulama ve etiket öznitelikleri için
using System.ComponentModel.DataAnnotations.Schema; // [Column] veritabanı tip yapılandırma özniteliği için

namespace VeterinerKlinik.Models; // Domain varlık (Entity) modellerinin ad alanı

/// <summary>
/// Randevunun yaşam döngüsü durumları.
/// Yeni randevu her zaman Bekliyor durumunda başlar; Admin veya ilgili Veteriner onaylar/reddeder.
/// </summary>
public enum RandevuDurumu
{
    [Display(Name = "Bekliyor")] // Arayüzde görünecek Türkçe durum etiketi
    Bekliyor = 0, // Randevu oluşturuldu, henüz onay/red işlemi yapılmadı (çakışma hesabına dahil)

    [Display(Name = "Onaylandı")] // Arayüzde görünecek Türkçe durum etiketi
    Onaylandi = 1, // Veteriner veya Admin tarafından onaylandı (çakışma hesabına dahil)

    [Display(Name = "Reddedildi")] // Arayüzde görünecek Türkçe durum etiketi
    Reddedildi = 2, // Randevu talebi reddedildi (saat dilimi tekrar boşa çıkar)

    [Display(Name = "Tamamlandı")] // Arayüzde görünecek Türkçe durum etiketi
    Tamamlandi = 3, // Muayene/hizmet gerçekleştirildi ve tamamlandı (ciro raporuna dahil)

    [Display(Name = "İptal Edildi")] // Arayüzde görünecek Türkçe durum etiketi
    IptalEdildi = 4 // Hayvan sahibi veya yetkili tarafından iptal edildi (saat dilimi tekrar boşa çıkar)
}

/// <summary>
/// Evcil hayvan, hizmet ve veteriner hekimi belirli bir zaman aralığında buluşturan randevu varlığı.
/// Hizmetin o anki süresi (SureDakika) ve ücreti (Ucret) randevu üzerine kopyalanır (snapshot);
/// böylece ileride hizmet fiyatı değişse bile geçmiş randevu ve ciro raporları bozulmaz.
/// </summary>
public class Randevu
{
    public int Id { get; set; } // Randevunun birincil anahtar (Primary Key) kimliği

    [Required(ErrorMessage = "Evcil hayvan seçimi zorunludur.")] // Randevunun bir evcil hayvana bağlı olmasını zorunlu kılar
    [Display(Name = "Evcil Hayvan")] // Arayüzdeki etiket adı
    public int EvcilHayvanId { get; set; } // Randevunun alındığı evcil hayvanın yabancı anahtar (FK) kimliği

    [Required(ErrorMessage = "Hizmet seçimi zorunludur.")] // Randevunun bir hizmete bağlı olmasını zorunlu kılar
    [Display(Name = "Hizmet")] // Arayüzdeki etiket adı
    public int HizmetId { get; set; } // Alınacak hizmetin yabancı anahtar (FK) kimliği

    [Required(ErrorMessage = "Veteriner hekim seçimi zorunludur.")] // Randevunun bir veteriner hekime atanmasını zorunlu kılar
    [Display(Name = "Veteriner Hekim")] // Arayüzdeki etiket adı
    public int VeterinerId { get; set; } // Randevuyu gerçekleştirecek veteriner hekimin yabancı anahtar (FK) kimliği

    [Required(ErrorMessage = "Randevu tarihi ve saati zorunludur.")] // Randevu başlangıç zamanının boş olmamasını zorunlu kılar
    [Display(Name = "Başlangıç Zamanı")] // Arayüzdeki etiket adı
    public DateTime BaslangicZamani { get; set; } // Randevunun başlayacağı tarih ve saat

    /// <summary>Servis katmanında BaslangicZamani + SureDakika olarak hesaplanır; çakışma sorgularında kullanılır.</summary>
    [Display(Name = "Bitiş Zamanı")] // Arayüzdeki etiket adı
    public DateTime BitisZamani { get; set; } // Randevunun biteceği tarih ve saat (çakışma kontrolü üst sınırı)

    [Display(Name = "Süre (Dakika)")] // Arayüzdeki etiket adı
    public int SureDakika { get; set; } // Randevu oluşturulduğu andaki hizmet süresinin anlık kopyası (snapshot)

    [Column(TypeName = "decimal(10,2)")] // Veritabanında 10 basamaklı, 2 ondalıklı parasal sütun olarak saklanır
    [Display(Name = "Ücret (₺)")] // Arayüzdeki etiket adı
    public decimal Ucret { get; set; } // Randevu oluşturulduğu andaki hizmet ücretinin anlık kopyası (snapshot)

    [Display(Name = "Durum")] // Arayüzdeki etiket adı
    public RandevuDurumu Durum { get; set; } = RandevuDurumu.Bekliyor; // Randevunun güncel yaşam döngüsü durumu (varsayılan Bekliyor)

    [StringLength(500, ErrorMessage = "Not en fazla 500 karakter olabilir.")] // Sahip notunu en fazla 500 karakterle sınırlar
    [Display(Name = "Hayvan Sahibi Notu")] // Arayüzdeki etiket adı
    public string? SahipNotu { get; set; } // Hayvan sahibinin randevu alırken eklediği şikayet veya açıklama notu

    /// <summary>Randevu tamamlandığında ilgili veteriner hekimin kaydettiği klinik muayene bulguları.</summary>
    [StringLength(1500, ErrorMessage = "Muayene notu en fazla 1500 karakter olabilir.")] // Muayene notunu en fazla 1500 karakterle sınırlar
    [Display(Name = "Muayene Notu")] // Arayüzdeki etiket adı
    public string? MuayeneNotu { get; set; } // Veteriner hekimin muayene sırasında/sonrasında girdiği tıbbi notlar

    [Display(Name = "Oluşturulma Tarihi")] // Arayüzdeki etiket adı
    public DateTime OlusturulmaTarihi { get; set; } = DateTime.UtcNow; // Randevu kaydının sisteme eklendiği UTC zaman damgası

    // --- Navigation Properties ---
    public EvcilHayvan? EvcilHayvan { get; set; } // İlişkili EvcilHayvan varlığına erişim sağlar
    public Hizmet? Hizmet { get; set; } // İlişkili Hizmet varlığına erişim sağlar
    public Veteriner? Veteriner { get; set; } // İlişkili Veteriner varlığına erişim sağlar
}
