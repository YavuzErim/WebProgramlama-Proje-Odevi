using System.ComponentModel.DataAnnotations; // [Required], [StringLength], [Range], [Display] doğrulama öznitelikleri için
using System.ComponentModel.DataAnnotations.Schema; // Veritabanı sütun tipini belirtmek için [Column] özniteliği

namespace VeterinerKlinik.Models; // Domain varlık (Entity) modellerinin ad alanı

/// <summary>
/// Üyenin (hayvan sahibinin) sisteme kaydettiği evcil hayvan (hasta) varlığı.
/// SahipId alanı tüm erişimlerde IDOR (yetkisiz erişim) koruması için doğrulanır.
/// </summary>
public class EvcilHayvan
{
    public int Id { get; set; } // Evcil hayvan kaydının birincil anahtar (Primary Key) kimliği

    /// <summary>Hayvanın sahibi olan ApplicationUser kaydının kimliği (FK).</summary>
    [Required] // Her evcil hayvanın mutlaka bir kullanıcı sahibine bağlı olmasını zorunlu kılar
    public string SahipId { get; set; } = string.Empty; // Sahip ApplicationUser.Id yabancı anahtarı

    [Required(ErrorMessage = "Evcil hayvan adı zorunludur.")] // Hayvan adının boş bırakılmasını engeller
    [StringLength(80, MinimumLength = 1, ErrorMessage = "Ad 1-80 karakter arasında olmalıdır.")] // Ad uzunluğunu 1 ile 80 karakter aralığında sınırlar
    [Display(Name = "Hayvan Adı")] // Form ve tablolardaki etiket adı
    public string Ad { get; set; } = string.Empty; // Evcil hayvanın adı (ör. Pamuk, Karabaş)

    [Required(ErrorMessage = "Tür zorunludur.")] // Tür alanının girilmesini zorunlu kılar
    [StringLength(50, ErrorMessage = "Tür en fazla 50 karakter olabilir.")] // Tür bilgisini en fazla 50 karakterle sınırlar
    [Display(Name = "Tür")] // Form ve tablolardaki etiket adı
    public string Tur { get; set; } = string.Empty; // Hayvan türü (ör. Kedi, Köpek, Kuş)

    [Required(ErrorMessage = "Irk zorunludur.")] // Irk alanının girilmesini zorunlu kılar
    [StringLength(80, ErrorMessage = "Irk en fazla 80 karakter olabilir.")] // Irk bilgisini en fazla 80 karakterle sınırlar
    [Display(Name = "Irk")] // Form ve tablolardaki etiket adı
    public string Irk { get; set; } = string.Empty; // Hayvan ırkı (ör. British Shorthair, Golden Retriever)

    [Required(ErrorMessage = "Doğum tarihi zorunludur.")] // Doğum tarihinin girilmesini zorunlu kılar
    [Display(Name = "Doğum Tarihi")] // Formlardaki etiket adı
    public DateOnly DogumTarihi { get; set; } // Evcil hayvanın doğum tarihi (yalnızca gün/ay/yıl)

    [Required(ErrorMessage = "Kilo zorunludur.")] // Kilo değerinin girilmesini zorunlu kılar
    [Range(0.05, 200, ErrorMessage = "Kilo 0.05 kg ile 200 kg arasında olmalıdır.")] // Fiziksel olarak geçerli ağırlık aralığını (0.05 - 200 kg) doğrular
    [Column(TypeName = "decimal(5,2)")] // Veritabanında toplam 5 haneli, 2 ondalıklı decimal sütunu olarak saklar
    [Display(Name = "Kilo (kg)")] // Form ve tablolardaki etiket adı
    public decimal KiloKg { get; set; } // Evcil hayvanın kilogram cinsinden ağırlığı

    [StringLength(20)] // Cinsiyet alanını en fazla 20 karakterle sınırlar
    [Display(Name = "Cinsiyet")] // Form ve tablolardaki etiket adı
    public string? Cinsiyet { get; set; } // Opsiyonel cinsiyet bilgisi (ör. Dişi, Erkek)

    /// <summary>İsteğe bağlı yüklenen fotoğrafın web yolu (ör. /uploads/pets/abc123.jpg).</summary>
    [StringLength(300)] // Dosya yolu uzunluğunu 300 karakterle sınırlar
    [Display(Name = "Fotoğraf")] // Arayüzdeki etiket adı
    public string? FotografYolu { get; set; } // Sunucuya yüklenen fotoğrafın göreli web URL yolu (opsiyonel)

    [StringLength(500, ErrorMessage = "Notlar en fazla 500 karakter olabilir.")] // Not alanını en fazla 500 karakterle sınırlar
    [Display(Name = "Notlar")] // Form ve detay sayfasındaki etiket adı
    public string? Notlar { get; set; } // Alerji, mizaç veya sağlık geçmişi gibi serbest metin notlar

    // --- Navigation Properties ---
    public ApplicationUser? Sahip { get; set; } // Hayvanın sahibi olan ApplicationUser nesnesine erişim sağlar
    public ICollection<AsiKaydi> AsiKayitlari { get; set; } = new List<AsiKaydi>(); // Hayvana ait tüm aşı kayıtları listesi (1-N)
    public ICollection<Randevu> Randevular { get; set; } = new List<Randevu>(); // Hayvana ait tüm randevu kayıtları listesi (1-N)
}
