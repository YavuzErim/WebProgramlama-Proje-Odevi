using System.ComponentModel.DataAnnotations; // [Required], [StringLength], [Display] gibi doğrulama ve görünüm öznitelikleri için
using Microsoft.AspNetCore.Identity; // ASP.NET Core Identity'nin temel IdentityUser sınıfından kalıtım almak için

namespace VeterinerKlinik.Models; // Veritabanı varlık (Entity) modellerinin ad alanı

/// <summary>
/// ASP.NET Core Identity'nin varsayılan IdentityUser sınıfını genişleten kullanıcı varlığı.
/// Admin, Veteriner ve Üye (Hayvan Sahibi) kullanıcılarının tamamı AspNetUsers tablosunda bu modelle tutulur.
/// </summary>
public class ApplicationUser : IdentityUser
{
    [Required(ErrorMessage = "Ad Soyad zorunludur.")] // Ad Soyad alanının boş geçilmesini engeller
    [StringLength(100, MinimumLength = 2, ErrorMessage = "Ad Soyad 2-100 karakter arasında olmalıdır.")] // En az 2, en fazla 100 karakter uzunluk kuralı koyar
    [Display(Name = "Ad Soyad")] // Razor View ve doğrulama mesajlarında görünen etiket adını belirler
    public string AdSoyad { get; set; } = string.Empty; // Kullanıcının tam adı ve soyadı

    [StringLength(20, ErrorMessage = "Telefon numarası en fazla 20 karakter olabilir.")] // Telefon numarasını en fazla 20 karakterle sınırlar
    [Display(Name = "Telefon")] // Formlarda "Telefon" etiketiyle gösterilir
    public string? Telefon { get; set; } // İsteğe bağlı iletişim telefon numarası

    [Display(Name = "Kayıt Tarihi")] // Arayüzde "Kayıt Tarihi" etiketiyle gösterilir
    public DateTime KayitTarihi { get; set; } = DateTime.UtcNow; // Hesabın sisteme kaydedildiği UTC tarih/saat bilgisi

    /// <summary>
    /// Kullanıcının kişisel MCP erişim belirtecinin tek yönlü SHA-256 özeti.
    /// Güvenlik gereği ham (açık metin) token asla veritabanında saklanmaz.
    /// </summary>
    [StringLength(128)] // Veritabanı sütun uzunluğunu 128 karakterle sınırlar (64 karakterlik SHA-256 hex için fazlasıyla yeterli)
    public string? McpTokenHash { get; set; } // Kişisel MCP Bearer token'ının SHA-256 özet (hash) değeri

    /// <summary>
    /// MCP belirtecinin en son ne zaman üretildiğini izlemek için tarih damgası.
    /// </summary>
    public DateTime? McpTokenOlusturmaTarihi { get; set; } // Token oluşturulmuşsa son üretim zamanı (yoksa null)

    // --- İlişki (Navigation) Özellikleri ---
    /// <summary>Üyenin sahip olduğu evcil hayvanların listesi (1-N ilişki).</summary>
    public ICollection<EvcilHayvan> EvcilHayvanlar { get; set; } = new List<EvcilHayvan>(); // Kullanıcının sahip olduğu evcil hayvan koleksiyonu

    /// <summary>Kullanıcı bir veteriner hekimse bağlı olduğu Veteriner profil kaydı (1-0..1 ilişki).</summary>
    public Veteriner? VeterinerProfil { get; set; } // Veteriner rolündeki kullanıcının bağlı hekim profili
}
