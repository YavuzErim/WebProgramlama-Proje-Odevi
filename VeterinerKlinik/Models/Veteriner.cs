using System.ComponentModel.DataAnnotations; // [Required], [StringLength], [Display] doğrulama ve görünüm öznitelikleri için

namespace VeterinerKlinik.Models; // Domain varlık (Entity) modellerinin ad alanı

/// <summary>
/// Klinikte görev yapan veteriner hekim varlığı.
/// İsteğe bağlı olarak bir ApplicationUser (UserId) hesabına bağlanarak Veteriner Paneli'ne giriş yapabilir.
/// </summary>
public class Veteriner
{
    public int Id { get; set; } // Veteriner hekimin birincil anahtar (Primary Key) kimliği

    [Required(ErrorMessage = "Klinik seçimi zorunludur.")] // Veterinerin mutlaka bir kliniğe bağlı olmasını zorunlu kılar
    [Display(Name = "Klinik")] // Form ve tablolardaki etiket adı
    public int KlinikId { get; set; } // Hekimin görev yaptığı kliniğin yabancı anahtar (FK) kimliği

    /// <summary>Hekimin sisteme giriş yaptığı Identity kullanıcı kimliği (IDOR kontrolü bu alanla yapılır).</summary>
    [Display(Name = "Sistem Hesabı")] // Admin formundaki kullanıcı eşleştirme etiketi
    public string? UserId { get; set; } // İsteğe bağlı bağlı ApplicationUser.Id (yabancı anahtar, benzersiz indeksli)

    [Required(ErrorMessage = "Ad Soyad zorunludur.")] // Ad Soyad alanının boş geçilmesini engeller
    [StringLength(120, MinimumLength = 2, ErrorMessage = "Ad Soyad 2-120 karakter arasında olmalıdır.")] // 2 ile 120 karakter uzunluk kuralı
    [Display(Name = "Ad Soyad")] // Formlardaki etiket adı
    public string AdSoyad { get; set; } = string.Empty; // Veteriner hekimin adı ve soyadı

    [Required(ErrorMessage = "Unvan zorunludur.")] // Unvan alanının boş geçilmesini engeller
    [StringLength(80)] // Unvan uzunluğunu en fazla 80 karakterle sınırlar
    [Display(Name = "Unvan")] // Formlardaki etiket adı
    public string Unvan { get; set; } = "Vet. Hek."; // Varsayılanı "Vet. Hek." olan mesleki unvan (ör. Uzm. Vet. Hek., Op. Vet. Hek.)

    [Required(ErrorMessage = "Uzmanlık alanı zorunludur.")] // Uzmanlık alanının girilmesini zorunlu kılar
    [StringLength(150, MinimumLength = 2, ErrorMessage = "Uzmanlık alanı 2-150 karakter arasında olmalıdır.")] // 2 ile 150 karakter aralığında uzunluk kuralı
    [Display(Name = "Uzmanlık Alanı")] // Form ve listelerdeki etiket adı
    public string UzmanlikAlani { get; set; } = string.Empty; // Hekimin uzmanlaştığı alanlar (ör. Cerrahi & Diş Sağlığı)

    [StringLength(600, ErrorMessage = "Biyografi en fazla 600 karakter olabilir.")] // Biyografi metnini en fazla 600 karakterle sınırlar
    [Display(Name = "Biyografi")] // Form ve detay sayfasındaki etiket adı
    public string? Biyografi { get; set; } // Hekim hakkında opsiyonel özgeçmiş/tanıtım metni

    [Display(Name = "Aktif")] // Formlardaki onay kutusu etiketi
    public bool AktifMi { get; set; } = true; // Hekimin aktif görevde olup olmadığını ve yeni randevu alıp alamayacağını belirtir

    // --- Navigation Properties ---
    public Klinik? Klinik { get; set; } // Hekimin bağlı olduğu Klinik varlığına erişim sağlar
    public ApplicationUser? User { get; set; } // Varsa bağlı Identity kullanıcı hesabına erişim sağlar
    public ICollection<VeterinerHizmet> VeterinerHizmetler { get; set; } = new List<VeterinerHizmet>(); // Hekimin verebildiği hizmet eşleşmeleri (N-N)
    public ICollection<VeterinerMusaitlik> Musaitlikler { get; set; } = new List<VeterinerMusaitlik>(); // Hekimin haftalık çalışma gün ve saatleri (1-N)
    public ICollection<Randevu> Randevular { get; set; } = new List<Randevu>(); // Hekime atanmış tüm randevular (1-N)
}

/// <summary>
/// Veteriner ve Hizmet arasındaki Çoka-Çok (N-N) ilişkiyi temsil eden ara tablo varlığı.
/// Bir hekim birden fazla hizmet verebilir, bir hizmet birden fazla hekim tarafından verilebilir.
/// </summary>
public class VeterinerHizmet
{
    public int VeterinerId { get; set; } // Bileşik anahtarın ilk parçası: Veteriner yabancı anahtarı
    public Veteriner? Veteriner { get; set; } // İlişkili Veteriner varlığı (navigation property)

    public int HizmetId { get; set; } // Bileşik anahtarın ikinci parçası: Hizmet yabancı anahtarı
    public Hizmet? Hizmet { get; set; } // İlişkili Hizmet varlığı (navigation property)
}

/// <summary>
/// Bir veteriner hekimin haftanın belirli bir günündeki çalışma (müsaitlik) saat aralığı.
/// Hayvan sahipleri yalnızca bu aralıklar içine düşen saatlere randevu alabilir.
/// </summary>
public class VeterinerMusaitlik
{
    public int Id { get; set; } // Müsaitlik kaydının birincil anahtar (Primary Key) kimliği

    [Required] // Müsaitliğin mutlaka bir veterinere ait olmasını zorunlu kılar
    public int VeterinerId { get; set; } // İlgili veterinerin yabancı anahtar (FK) kimliği

    [Required(ErrorMessage = "Gün seçimi zorunludur.")] // Haftanın gününün seçilmesini zorunlu kılar
    [Display(Name = "Gün")] // Formlardaki etiket adı
    public DayOfWeek Gun { get; set; } // Çalışılan haftanın günü (Monday, Tuesday vb.)

    [Required(ErrorMessage = "Başlangıç saati zorunludur.")] // Mesai başlangıç saatinin girilmesini zorunlu kılar
    [Display(Name = "Başlangıç Saati")] // Formlardaki etiket adı
    public TimeOnly BaslangicSaati { get; set; } = new(9, 0); // Varsayılanı 09:00 olan günlük mesai başlangıcı

    [Required(ErrorMessage = "Bitiş saati zorunludur.")] // Mesai bitiş saatinin girilmesini zorunlu kılar
    [Display(Name = "Bitiş Saati")] // Formlardaki etiket adı
    public TimeOnly BitisSaati { get; set; } = new(17, 0); // Varsayılanı 17:00 olan günlük mesai bitişi

    [Display(Name = "Aktif")] // Formlardaki onay kutusu etiketi
    public bool AktifMi { get; set; } = true; // Bu gün/saat diliminin randevu için geçerli olup olmadığını belirtir

    public Veteriner? Veteriner { get; set; } // İlişkili Veteriner varlığına erişim sağlayan navigation property
}
