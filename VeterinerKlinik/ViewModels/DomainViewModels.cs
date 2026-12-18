using System.ComponentModel.DataAnnotations; // [Required], [StringLength], [Range], [DataType], [RegularExpression], [Display] için
using Microsoft.AspNetCore.Mvc.Rendering; // Razor dropdown listeleri için SelectList sınıfı
using VeterinerKlinik.Models; // Klinik, Hizmet, Veteriner, VeterinerMusaitlik domain modelleri için

namespace VeterinerKlinik.ViewModels; // MVC View katmanı için form ve sayfa görünüm modellerinin ad alanı

// Evcil hayvan ekleme ve düzenleme formlarında (/EvcilHayvanlar/Create, Edit) kullanılan ViewModel
public class EvcilHayvanFormViewModel
{
    public int Id { get; set; } // Düzenleme işleminde mevcut evcil hayvanın kimliği (yeni kayıtta 0)

    [Required(ErrorMessage = "Evcil hayvan adı zorunludur.")] // Hayvan adının boş geçilmesini engeller
    [StringLength(80, MinimumLength = 1, ErrorMessage = "Ad 1-80 karakter arasında olmalıdır.")] // 1-80 karakter aralığında uzunluk kontrolü
    [Display(Name = "Hayvan Adı")] // Form etiketi
    public string Ad { get; set; } = string.Empty; // Evcil hayvanın adı

    [Required(ErrorMessage = "Tür zorunludur.")] // Hayvan türünü zorunlu kılar
    [StringLength(50)] // Tür alanını en fazla 50 karakterle sınırlar
    [Display(Name = "Tür")] // Form etiketi
    public string Tur { get; set; } = string.Empty; // Hayvan türü (Kedi, Köpek vb.)

    [Required(ErrorMessage = "Irk zorunludur.")] // Hayvan ırkını zorunlu kılar
    [StringLength(80)] // Irk alanını en fazla 80 karakterle sınırlar
    [Display(Name = "Irk")] // Form etiketi
    public string Irk { get; set; } = string.Empty; // Hayvan ırkı

    [Required(ErrorMessage = "Doğum tarihi zorunludur.")] // Doğum tarihini zorunlu kılar
    [DataType(DataType.Date)] // HTML5 tarih seçici (<input type="date">) oluşturulmasını sağlar
    [Display(Name = "Doğum Tarihi")] // Form etiketi
    public DateOnly DogumTarihi { get; set; } = DateOnly.FromDateTime(DateTime.Today.AddYears(-1)); // Varsayılan olarak bugünden 1 yıl öncesi atanır

    [Required(ErrorMessage = "Kilo zorunludur.")] // Kilo girişini zorunlu kılar
    [Range(0.05, 200, ErrorMessage = "Kilo 0.05 ile 200 kg arasında olmalıdır.")] // Geçerli ağırlık aralığını doğrular
    [Display(Name = "Kilo (kg)")] // Form etiketi
    public decimal KiloKg { get; set; } = 3.5m; // Varsayılan başlangıç değeri 3.5 kg olan ağırlık

    [StringLength(20)] // Cinsiyet alanını en fazla 20 karakterle sınırlar
    [Display(Name = "Cinsiyet")] // Form etiketi
    public string? Cinsiyet { get; set; } // Opsiyonel cinsiyet bilgisi

    [StringLength(500)] // Notlar alanını en fazla 500 karakterle sınırlar
    [Display(Name = "Notlar")] // Form etiketi
    public string? Notlar { get; set; } // Opsiyonel sağlık/mizaç notları

    [Display(Name = "Fotoğraf (İsteğe Bağlı)")] // Dosya yükleme alanı etiketi
    public IFormFile? FotografDosyasi { get; set; } // Formdan yüklenen isteğe bağlı profil fotoğrafı dosyası

    public string? MevcutFotografYolu { get; set; } // Düzenleme ekranında hayvanın halihazırda yüklü fotoğrafını göstermek için mevcut yol
}

// Aşı kaydı ekleme ve düzenleme formlarında (/Asilar/Create, Edit) kullanılan ViewModel
public class AsiKaydiFormViewModel
{
    public int Id { get; set; } // Düzenlenecek aşı kaydının kimliği (yeni kayıtta 0)

    [Required(ErrorMessage = "Evcil hayvan seçimi zorunludur.")] // Aşının hangi hayvana yapıldığının seçilmesini zorunlu kılar
    [Display(Name = "Evcil Hayvan")] // Dropdown etiketi
    public int EvcilHayvanId { get; set; } // Seçilen evcil hayvanın kimliği

    [Required(ErrorMessage = "Aşı adı zorunludur.")] // Aşı adının girilmesini zorunlu kılar
    [StringLength(120, MinimumLength = 2, ErrorMessage = "Aşı adı 2-120 karakter arasında olmalıdır.")] // 2-120 karakter uzunluk kontrolü
    [Display(Name = "Aşı Adı")] // Form etiketi
    public string AsiAdi { get; set; } = string.Empty; // Uygulanan aşının adı

    [Required(ErrorMessage = "Yapıldığı tarih zorunludur.")] // Aşı uygulama tarihini zorunlu kılar
    [DataType(DataType.Date)] // HTML5 tarih seçici üretir
    [Display(Name = "Yapıldığı Tarih")] // Form etiketi
    public DateOnly YapildigiTarih { get; set; } = DateOnly.FromDateTime(DateTime.Today); // Varsayılan olarak bugünün tarihi atanır

    [DataType(DataType.Date)] // HTML5 tarih seçici üretir
    [Display(Name = "Sonraki Doz Tarihi")] // Form etiketi
    public DateOnly? SonrakiDozTarihi { get; set; } // Opsiyonel sonraki doz (rapel) tarihi

    [StringLength(120)] // Veteriner adını en fazla 120 karakterle sınırlar
    [Display(Name = "Uygulayan Veteriner")] // Form etiketi
    public string? VeterinerAdi { get; set; } // Opsiyonel uygulayan veteriner hekim adı

    [StringLength(500)] // Not alanını en fazla 500 karakterle sınırlar
    [Display(Name = "Notlar")] // Form etiketi
    public string? Notlar { get; set; } // Aşıya ilişkin opsiyonel notlar

    public SelectList? EvcilHayvanlar { get; set; } // Kullanıcının kendi evcil hayvanlarını listeleyen dropdown kaynağı
}

// Randevu oluşturma ve düzenleme formlarında (/Randevular/Create, Edit) kullanılan ViewModel
public class RandevuFormViewModel
{
    public int Id { get; set; } // Düzenleme işleminde mevcut randevunun kimliği (yeni randevuda 0)

    [Required(ErrorMessage = "Evcil hayvan seçimi zorunludur.")] // Evcil hayvan seçimini zorunlu kılar
    [Display(Name = "Evcil Hayvan")] // Dropdown etiketi
    public int EvcilHayvanId { get; set; } // Seçilen evcil hayvanın kimliği

    [Required(ErrorMessage = "Hizmet seçimi zorunludur.")] // Hizmet seçimini zorunlu kılar
    [Display(Name = "Hizmet")] // Dropdown etiketi
    public int HizmetId { get; set; } // Seçilen hizmetin kimliği

    [Required(ErrorMessage = "Veteriner hekim seçimi zorunludur.")] // Veteriner hekim seçimini zorunlu kılar
    [Display(Name = "Veteriner Hekim")] // Dropdown etiketi
    public int VeterinerId { get; set; } // Seçilen veteriner hekimin kimliği

    [Required(ErrorMessage = "Randevu tarihi zorunludur.")] // Randevu gününün seçilmesini zorunlu kılar
    [DataType(DataType.Date)] // HTML5 tarih seçici üretir
    [Display(Name = "Tarih")] // Form etiketi
    public DateOnly Tarih { get; set; } = DateOnly.FromDateTime(DateTime.Today.AddDays(1)); // Varsayılan olarak yarının tarihi atanır

    [Required(ErrorMessage = "Randevu saati zorunludur.")] // Randevu saatinin girilmesini zorunlu kılar
    [RegularExpression(@"^\d{2}:\d{2}$", ErrorMessage = "Saat formatı SS:DD olmalıdır (ör. 10:30).")] // İki haneli saat ve dakika (HH:mm) formatını doğrular
    [Display(Name = "Saat")] // Form etiketi
    public string Saat { get; set; } = "10:00"; // Varsayılanı "10:00" olan başlangıç saati metni

    [StringLength(500, ErrorMessage = "Not en fazla 500 karakter olabilir.")] // Not alanını en fazla 500 karakterle sınırlar
    [Display(Name = "Notlarınız")] // Form etiketi
    public string? SahipNotu { get; set; } // Hayvan sahibinin isteğe bağlı randevu notu

    public SelectList? EvcilHayvanlar { get; set; } // Hayvan seçimi dropdown veri kaynağı
    public SelectList? Hizmetler { get; set; } // Aktif hizmetler dropdown veri kaynağı
    public SelectList? Veterinerler { get; set; } // Aktif veteriner hekimler dropdown veri kaynağı
}

// Admin panelinde veteriner ekleme ve düzenleme (/Admin/Veterinerler/Create, Edit) için ViewModel
public class VeterinerFormViewModel
{
    public int Id { get; set; } // Düzenlenen veterinerin kimliği (yeni kayıtta 0)

    [Required(ErrorMessage = "Klinik seçimi zorunludur.")] // Veterinerin bağlanacağı kliniği zorunlu kılar
    [Display(Name = "Klinik")] // Dropdown etiketi
    public int KlinikId { get; set; } // Seçilen kliniğin kimliği

    [Display(Name = "Bağlı Sistem Hesabı (Opsiyonel)")] // Identity hesabı eşleştirme dropdown etiketi
    public string? UserId { get; set; } // Hekimin Veteriner Paneli'ne giriş yapmasını sağlayacak opsiyonel ApplicationUser.Id

    [Required(ErrorMessage = "Ad Soyad zorunludur.")] // Ad Soyad alanını zorunlu kılar
    [StringLength(120, MinimumLength = 2)] // 2 ile 120 karakter uzunluk kuralı
    [Display(Name = "Ad Soyad")] // Form etiketi
    public string AdSoyad { get; set; } = string.Empty; // Veterinerin adı soyadı

    [Required(ErrorMessage = "Unvan zorunludur.")] // Unvan alanını zorunlu kılar
    [StringLength(80)] // En fazla 80 karakter uzunluk sınırı
    [Display(Name = "Unvan")] // Form etiketi
    public string Unvan { get; set; } = "Vet. Hek."; // Varsayılanı "Vet. Hek." olan mesleki unvan

    [Required(ErrorMessage = "Uzmanlık alanı zorunludur.")] // Uzmanlık alanını zorunlu kılar
    [StringLength(150, MinimumLength = 2)] // 2 ile 150 karakter uzunluk sınırı
    [Display(Name = "Uzmanlık Alanı")] // Form etiketi
    public string UzmanlikAlani { get; set; } = string.Empty; // Hekimin uzmanlık alanı

    [StringLength(600)] // Biyografi alanını en fazla 600 karakterle sınırlar
    [Display(Name = "Biyografi")] // Form etiketi
    public string? Biyografi { get; set; } // Hekimin opsiyonel özgeçmiş metni

    [Display(Name = "Aktif")] // Onay kutusu etiketi
    public bool AktifMi { get; set; } = true; // Hekimin aktif görevde olup olmadığı

    [Display(Name = "Verebildiği Hizmetler")] // Çoklu seçim (checkbox) grubu etiketi
    public List<int> SeciliHizmetIds { get; set; } = []; // Hekime atanacak hizmetlerin seçili Id listesi

    public SelectList? Klinikler { get; set; } // Klinik seçimi dropdown kaynağı
    public SelectList? Kullanicilar { get; set; } // Eşleştirilebilecek kullanıcı hesapları dropdown kaynağı
    public List<Hizmet> TumHizmetler { get; set; } = []; // Formda checkbox olarak listelenecek tüm hizmetler
}

// Admin panelinde bir veterinerin haftalık çalışma saatlerini yönetme sayfası için ViewModel
public class VeterinerMusaitlikViewModel
{
    public Veteriner Veteriner { get; set; } = null!; // Müsaitlikleri düzenlenen veteriner hekim profili
    public List<VeterinerMusaitlik> Musaitlikler { get; set; } = []; // Hekimin mevcut haftalık müsaitlik kayıtları listesi

    [Required] // Yeni müsaitlik eklenecek veterinerin Id'sini zorunlu kılar
    public int VeterinerId { get; set; } // Hedef veteriner kimliği

    [Required(ErrorMessage = "Gün seçimi zorunludur.")] // Haftanın gününün seçilmesini zorunlu kılar
    [Display(Name = "Gün")] // Form etiketi
    public DayOfWeek Gun { get; set; } = DayOfWeek.Monday; // Varsayılanı Pazartesi olan çalışma günü

    [Required(ErrorMessage = "Başlangıç saati zorunludur.")] // Mesai başlangıç saatini zorunlu kılar
    [Display(Name = "Başlangıç Saati")] // Form etiketi
    public TimeOnly BaslangicSaati { get; set; } = new(9, 0); // Varsayılanı 09:00 olan mesai başlangıç saati

    [Required(ErrorMessage = "Bitiş saati zorunludur.")] // Mesai bitiş saatini zorunlu kılar
    [Display(Name = "Bitiş Saati")] // Form etiketi
    public TimeOnly BitisSaati { get; set; } = new(17, 0); // Varsayılanı 17:00 olan mesai bitiş saati
}

// Ana sayfa (/Home/Index) vitrin görünümüne aktif klinikleri, hizmetleri ve hekimleri taşıyan ViewModel
public class HomeIndexViewModel
{
    public List<Klinik> Klinikler { get; set; } = []; // Ana sayfada tanıtılacak aktif klinikler listesi
    public List<Hizmet> Hizmetler { get; set; } = []; // Ana sayfada sergilenecek aktif hizmetler listesi
    public List<Veteriner> Veterinerler { get; set; } = []; // Ana sayfada tanıtılacak aktif veteriner hekimler listesi
}
