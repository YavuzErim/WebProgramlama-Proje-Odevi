using System.ComponentModel.DataAnnotations; // [Required], [StringLength], [Range], [Display] öznitelikleri için
using System.ComponentModel.DataAnnotations.Schema; // [Column] veritabanı tip eşleme özniteliği için

namespace VeterinerKlinik.Models; // Domain varlık (Entity) modellerinin ad alanı

/// <summary>
/// Bir kliniğin sunduğu veterinerlik hizmeti (ör. Muayene, Aşı, Kısırlaştırma, Diş Temizliği).
/// SureDakika alanı randevu bitiş zamanı ve çakışma hesabında doğrudan kullanılır.
/// </summary>
public class Hizmet
{
    public int Id { get; set; } // Hizmet kaydının birincil anahtar (Primary Key) kimliği

    [Required(ErrorMessage = "Klinik seçimi zorunludur.")] // Hizmetin mutlaka bir kliniğe bağlı olmasını zorunlu kılar
    [Display(Name = "Klinik")] // Form ve tablolarda görünecek etiket adı
    public int KlinikId { get; set; } // Hizmetin sunulduğu kliniğin yabancı anahtar (Foreign Key) kimliği

    [Required(ErrorMessage = "Hizmet adı zorunludur.")] // Hizmet adının boş bırakılmasını engeller
    [StringLength(120, MinimumLength = 2, ErrorMessage = "Hizmet adı 2-120 karakter arasında olmalıdır.")] // Hizmet adının 2-120 karakter arasında olmasını doğrular
    [Display(Name = "Hizmet Adı")] // Form ve tablolardaki etiket adı
    public string Ad { get; set; } = string.Empty; // Hizmetin adı (ör. Genel Muayene)

    [StringLength(500, ErrorMessage = "Açıklama en fazla 500 karakter olabilir.")] // Açıklama metnini en fazla 500 karakterle sınırlar
    [Display(Name = "Açıklama")] // Formlardaki etiket adı
    public string? Aciklama { get; set; } // Hizmet kapsamını anlatan opsiyonel açıklama

    /// <summary>Hizmetin tahmini süresi (dakika). Çakışma kontrolünde BitisZamani = Baslangic + SureDakika olarak hesaplanır.</summary>
    [Required(ErrorMessage = "Süre zorunludur.")] // Hizmet süresinin girilmesini zorunlu kılar
    [Range(10, 480, ErrorMessage = "Hizmet süresi 10 ile 480 dakika arasında olmalıdır.")] // Süreyi 10 dakika ile 8 saat (480 dk) aralığında sınırlar
    [Display(Name = "Süre (Dakika)")] // Arayüzdeki etiket adı
    public int SureDakika { get; set; } = 30; // Varsayılanı 30 dakika olan tahmini hizmet süresi

    /// <summary>Hizmetin güncel ücreti (TL). Randevu oluştuğunda o anki ücret randevuya kopyalanır.</summary>
    [Required(ErrorMessage = "Ücret zorunludur.")] // Ücret alanının girilmesini zorunlu kılar
    [Range(0, 100000, ErrorMessage = "Ücret 0 ile 100.000 TL arasında olmalıdır.")] // Ücretin negatif olmamasını ve üst sınırı aşmamasını doğrular
    [Column(TypeName = "decimal(10,2)")] // Veritabanında toplam 10 hane, 2 ondalık basamaklı decimal sütun tipi kullanır
    [Display(Name = "Ücret (₺)")] // Arayüzdeki etiket adı
    public decimal Ucret { get; set; } // Hizmetin Türk Lirası cinsinden güncel fiyatı

    [Display(Name = "Aktif")] // Formlarda onay kutusu (checkbox) etiketi
    public bool AktifMi { get; set; } = true; // Hizmetin yeni randevularda seçilebilir olup olmadığını belirtir

    // --- Navigation Properties ---
    public Klinik? Klinik { get; set; } // Hizmetin ait olduğu Klinik nesnesine erişim sağlar
    public ICollection<VeterinerHizmet> VeterinerHizmetler { get; set; } = new List<VeterinerHizmet>(); // Bu hizmeti verebilen veteriner eşleşmeleri (N-N)
    public ICollection<Randevu> Randevular { get; set; } = new List<Randevu>(); // Bu hizmet için oluşturulmuş tüm randevular (1-N)
}
