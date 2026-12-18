using System.ComponentModel.DataAnnotations; // [Required] ve [StringLength] model doğrulama öznitelikleri için
using VeterinerKlinik.Models; // RandevuDurumu enum tipine erişim için

namespace VeterinerKlinik.DTOs; // Veri aktarım nesneleri (DTO) ad alanı

// Randevu bilgilerini ilişkili hayvan, sahip, hizmet, veteriner ve klinik adlarıyla düzleştirilmiş olarak sunan DTO
public class RandevuDto
{
    public int Id { get; set; } // Randevunun benzersiz kimliği
    public int EvcilHayvanId { get; set; } // Randevunun ait olduğu evcil hayvanın kimliği
    public string EvcilHayvanAdi { get; set; } = string.Empty; // Evcil hayvanın adı
    public string EvcilHayvanTuru { get; set; } = string.Empty; // Evcil hayvanın türü (Kedi, Köpek vb.)
    public string HayvanSahibiId { get; set; } = string.Empty; // Hayvan sahibinin Identity kullanıcı kimliği
    public string HayvanSahibiAdi { get; set; } = string.Empty; // Hayvan sahibinin adı soyadı
    public int HizmetId { get; set; } // Seçilen hizmetin kimliği
    public string HizmetAdi { get; set; } = string.Empty; // Seçilen hizmetin adı
    public int VeterinerId { get; set; } // Atanan veteriner hekimin kimliği
    public string VeterinerTamAd { get; set; } = string.Empty; // Veteriner hekimin unvan + ad soyad biçimindeki tam adı
    public string KlinikAdi { get; set; } = string.Empty; // Randevunun gerçekleşeceği kliniğin adı
    public DateTime BaslangicZamani { get; set; } // Randevunun başlangıç tarih ve saati
    public DateTime BitisZamani { get; set; } // Randevunun hizmet süresine göre hesaplanan bitiş tarih ve saati
    public int SureDakika { get; set; } // Randevu süresi (dakika)
    public decimal Ucret { get; set; } // Randevu anında sabitlenen ücret (TL)
    public RandevuDurumu Durum { get; set; } // Randevunun enum durum kodu
    public string DurumMetni { get; set; } = string.Empty; // Randevu durumunun kullanıcı dostu Türkçe metni
    public string? SahipNotu { get; set; } // Hayvan sahibinin randevuya eklediği not
    public string? MuayeneNotu { get; set; } // Veteriner hekimin girdiği muayene notu
    public DateTime OlusturulmaTarihi { get; set; } // Randevunun oluşturulduğu UTC tarih/saat
}

// Yeni randevu oluşturma isteklerinde (MVC, REST API, MCP) servis katmanına gönderilen girdi DTO'su
public class RandevuOlusturDto
{
    [Required(ErrorMessage = "Evcil hayvan seçimi zorunludur.")] // Randevu alınacak evcil hayvan Id'sini zorunlu kılar
    public int EvcilHayvanId { get; set; } // Randevu alınacak evcil hayvanın kimliği

    [Required(ErrorMessage = "Hizmet seçimi zorunludur.")] // Alınacak hizmet Id'sini zorunlu kılar
    public int HizmetId { get; set; } // Talep edilen hizmetin kimliği

    [Required(ErrorMessage = "Veteriner hekim seçimi zorunludur.")] // Randevu alınacak veteriner Id'sini zorunlu kılar
    public int VeterinerId { get; set; } // Seçilen veteriner hekimin kimliği

    [Required(ErrorMessage = "Randevu tarihi ve saati zorunludur.")] // Başlangıç tarih ve saatinin girilmesini zorunlu kılar
    public DateTime BaslangicZamani { get; set; } // Talep edilen randevu başlangıç tarih ve saati

    [StringLength(500, ErrorMessage = "Not en fazla 500 karakter olabilir.")] // Sahip notu uzunluğunu 500 karakterle sınırlar
    public string? SahipNotu { get; set; } // Hayvan sahibinin isteğe bağlı şikayet/açıklama notu
}

// Mevcut bir randevuyu güncelleme (tarih/saat/hekim/hizmet değiştirme) isteklerinde kullanılan DTO
public class RandevuGuncelleDto
{
    [Required] // Güncellenecek randevunun kimliğini zorunlu kılar
    public int Id { get; set; } // Güncellenecek randevunun birincil anahtar kimliği

    [Required(ErrorMessage = "Hizmet seçimi zorunludur.")] // Yeni veya mevcut hizmet Id'sini zorunlu kılar
    public int HizmetId { get; set; } // Güncel hizmet kimliği

    [Required(ErrorMessage = "Veteriner hekim seçimi zorunludur.")] // Yeni veya mevcut veteriner Id'sini zorunlu kılar
    public int VeterinerId { get; set; } // Güncel veteriner hekim kimliği

    [Required(ErrorMessage = "Randevu tarihi ve saati zorunludur.")] // Yeni başlangıç tarih/saatini zorunlu kılar
    public DateTime BaslangicZamani { get; set; } // Güncel randevu başlangıç tarih ve saati

    [StringLength(500, ErrorMessage = "Not en fazla 500 karakter olabilir.")] // Sahip notunu 500 karakterle sınırlar
    public string? SahipNotu { get; set; } // Güncel hayvan sahibi notu
}
