using System.ComponentModel.DataAnnotations; // Veri doğrulama ve görünüm öznitelikleri ([Required], [StringLength], [Display]) için

namespace VeterinerKlinik.Models; // Domain varlık (Entity) modellerinin ad alanı

/// <summary>
/// Bir evcil hayvana yapılan aşı ve planlanan sonraki doz (rapel) bilgisini tutan varlık.
/// Aşı takvimi sayfası, REST API (/api/hayvanlar/{id}/asilar) ve MCP (asi_takvimi) bu tabloyu kullanır.
/// </summary>
public class AsiKaydi
{
    public int Id { get; set; } // Aşı kaydının birincil anahtar (Primary Key) kimliği

    [Required(ErrorMessage = "Evcil hayvan seçimi zorunludur.")] // Aşı kaydının mutlaka bir evcil hayvana bağlı olmasını zorunlu kılar
    [Display(Name = "Evcil Hayvan")] // Form ve tablolarda görünecek etiket adı
    public int EvcilHayvanId { get; set; } // Aşının uygulandığı evcil hayvanın yabancı anahtar (Foreign Key) kimliği

    [Required(ErrorMessage = "Aşı adı zorunludur.")] // Aşı adının boş bırakılmasını engeller
    [StringLength(120, MinimumLength = 2, ErrorMessage = "Aşı adı 2-120 karakter arasında olmalıdır.")] // Aşı adının 2 ile 120 karakter arasında olmasını doğrular
    [Display(Name = "Aşı Adı")] // Arayüzdeki etiket adı
    public string AsiAdi { get; set; } = string.Empty; // Uygulanan aşının adı (ör. Kuduz Aşısı, Karma Aşı)

    [Required(ErrorMessage = "Yapıldığı tarih zorunludur.")] // Aşının yapıldığı tarihin girilmesini zorunlu tutar
    [Display(Name = "Yapıldığı Tarih")] // Arayüzdeki etiket adı
    public DateOnly YapildigiTarih { get; set; } // Aşının hayvana uygulandığı gün (saat olmadan sadece tarih)

    /// <summary>Tekrar (rapel) dozu gerekiyorsa hedeflenen tarih; kalan gün/gecikme hesabında kullanılır.</summary>
    [Display(Name = "Sonraki Doz Tarihi")] // Arayüzdeki etiket adı
    public DateOnly? SonrakiDozTarihi { get; set; } // Opsiyonel sonraki doz/hatırlatma tarihi (tek dozluk aşılarda null olabilir)

    [StringLength(120, ErrorMessage = "Veteriner adı en fazla 120 karakter olabilir.")] // Uygulayan veteriner adının en fazla 120 karakter olmasını sağlar
    [Display(Name = "Uygulayan Veteriner")] // Arayüzdeki etiket adı
    public string? VeterinerAdi { get; set; } // Aşıyı uygulayan veteriner hekimin adı (opsiyonel serbest metin)

    [StringLength(500, ErrorMessage = "Notlar en fazla 500 karakter olabilir.")] // Ek not alanını en fazla 500 karakterle sınırlar
    [Display(Name = "Notlar")] // Arayüzdeki etiket adı
    public string? Notlar { get; set; } // Aşı sonrası gözlem veya ek klinik notlar

    public EvcilHayvan? EvcilHayvan { get; set; } // İlişkili EvcilHayvan varlığına erişim sağlayan navigation property
}
