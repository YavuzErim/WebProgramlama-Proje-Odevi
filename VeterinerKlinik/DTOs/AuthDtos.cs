using System.ComponentModel.DataAnnotations; // [Required] ve [EmailAddress] doğrulama öznitelikleri için

namespace VeterinerKlinik.DTOs; // Veri aktarım nesneleri (DTO) ad alanı

// REST API üzerinden e-posta ve parola ile yeni MCP erişim belirteci talep etmek için kullanılan istek DTO'su
public class McpTokenRequestDto
{
    [Required(ErrorMessage = "E-posta zorunludur.")] // E-posta alanının boş gönderilmesini engeller
    [EmailAddress(ErrorMessage = "Geçerli bir e-posta giriniz.")] // Geçerli bir e-posta formatı zorunlu kılar
    public string Email { get; set; } = string.Empty; // Kullanıcının kayıtlı e-posta adresi

    [Required(ErrorMessage = "Şifre zorunludur.")] // Parola alanının boş gönderilmesini engeller
    public string Password { get; set; } = string.Empty; // Kullanıcının hesap parolası
}

// Kişisel MCP erişim belirteci üretildiğinde istemciye tek seferlik döndürülen yanıt DTO'su
public class McpTokenResponseDto
{
    public string Token { get; set; } = string.Empty; // Yeni üretilen açık metin MCP Bearer token (yalnızca bu yanıtta gösterilir)
    public DateTime OlusturmaTarihi { get; set; } // Token'ın üretildiği UTC tarih/saat bilgisi
    public string KullaniciEmail { get; set; } = string.Empty; // Token sahibinin e-posta adresi
    public string AdSoyad { get; set; } = string.Empty; // Token sahibinin adı soyadı
    public List<string> Roller { get; set; } = []; // Kullanıcının sahip olduğu Identity rollerinin listesi
}
