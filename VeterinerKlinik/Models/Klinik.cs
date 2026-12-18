using System.ComponentModel.DataAnnotations; // [Required], [StringLength], [EmailAddress], [Display] öznitelikleri için

namespace VeterinerKlinik.Models; // Domain varlık (Entity) modellerinin ad alanı

/// <summary>
/// Veteriner kliniği şube/kurum varlığı.
/// Birden fazla klinik tanımlanabilir; çalışma saatleri randevu ve müsaitlik kontrollerinde üst sınır olarak kullanılır.
/// </summary>
public class Klinik
{
    public int Id { get; set; } // Kliniğin birincil anahtar (Primary Key) kimliği

    [Required(ErrorMessage = "Klinik adı zorunludur.")] // Klinik adının boş geçilmesini engeller
    [StringLength(150, MinimumLength = 2, ErrorMessage = "Klinik adı 2-150 karakter arasında olmalıdır.")] // Klinik adının 2-150 karakter aralığında olmasını doğrular
    [Display(Name = "Klinik Adı")] // Form ve tablolardaki etiket adı
    public string Ad { get; set; } = string.Empty; // Kliniğin veya şubenin adı

    [Required(ErrorMessage = "Adres zorunludur.")] // Adres bilgisinin girilmesini zorunlu kılar
    [StringLength(300, ErrorMessage = "Adres en fazla 300 karakter olabilir.")] // Adres uzunluğunu en fazla 300 karakterle sınırlar
    [Display(Name = "Adres")] // Form ve detay sayfalarındaki etiket adı
    public string Adres { get; set; } = string.Empty; // Kliniğin açık fiziksel adresi

    [Required(ErrorMessage = "Telefon numarası zorunludur.")] // İletişim telefonunun boş bırakılmasını engeller
    [StringLength(25, ErrorMessage = "Telefon en fazla 25 karakter olabilir.")] // Telefon metnini en fazla 25 karakterle sınırlar
    [Display(Name = "Telefon")] // Formlardaki etiket adı
    public string Telefon { get; set; } = string.Empty; // Kliniğin iletişim telefon numarası

    [EmailAddress(ErrorMessage = "Geçerli bir e-posta adresi giriniz.")] // Girildiyse geçerli e-posta biçiminde olmasını doğrular
    [StringLength(100)] // E-posta alanını en fazla 100 karakterle sınırlar
    [Display(Name = "E-Posta")] // Formlardaki etiket adı
    public string? Eposta { get; set; } // Kliniğin opsiyonel iletişim e-posta adresi

    /// <summary>Kliniğin günlük açılış saati (randevular bu saatten önce başlayamaz).</summary>
    [Required(ErrorMessage = "Açılış saati zorunludur.")] // Açılış saatinin belirtilmesini zorunlu kılar
    [Display(Name = "Açılış Saati")] // Formlardaki etiket adı
    public TimeOnly AcilisSaati { get; set; } = new(9, 0); // Varsayılanı 09:00 olan günlük açılış saati

    /// <summary>Kliniğin günlük kapanış saati (randevu başlangıç + hizmet süresi bu saati aşamaz).</summary>
    [Required(ErrorMessage = "Kapanış saati zorunludur.")] // Kapanış saatinin belirtilmesini zorunlu kılar
    [Display(Name = "Kapanış Saati")] // Formlardaki etiket adı
    public TimeOnly KapanisSaati { get; set; } = new(18, 0); // Varsayılanı 18:00 olan günlük kapanış saati

    [StringLength(500, ErrorMessage = "Açıklama en fazla 500 karakter olabilir.")] // Açıklama alanını en fazla 500 karakterle sınırlar
    [Display(Name = "Açıklama")] // Formlardaki etiket adı
    public string? Aciklama { get; set; } // Klinik hakkında opsiyonel tanıtım veya bilgi metni

    /// <summary>Pasif klinikler yeni randevu seçimlerinde gizlenir, geçmiş veriler korunur.</summary>
    [Display(Name = "Aktif")] // Formlardaki onay kutusu etiketi
    public bool AktifMi { get; set; } = true; // Kliniğin aktif hizmet verip vermediğini gösterir

    // --- Navigation Properties ---
    public ICollection<Hizmet> Hizmetler { get; set; } = new List<Hizmet>(); // Bu klinikte sunulan tüm hizmetlerin listesi (1-N)
    public ICollection<Veteriner> Veterinerler { get; set; } = new List<Veteriner>(); // Bu klinikte görev yapan tüm veterinerlerin listesi (1-N)
}
