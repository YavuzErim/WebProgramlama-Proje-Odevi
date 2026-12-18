using System.ComponentModel.DataAnnotations; // [Required], [EmailAddress], [StringLength], [DataType], [Compare], [Display] öznitelikleri için

namespace VeterinerKlinik.ViewModels; // MVC View katmanına özel görünüm modellerinin (ViewModel) ad alanı

// Kullanıcı giriş (/Account/Login) formunun verilerini ve doğrulama kurallarını taşıyan ViewModel
public class LoginViewModel
{
    [Required(ErrorMessage = "E-posta adresi zorunludur.")] // E-posta alanının boş bırakılmasını engeller
    [EmailAddress(ErrorMessage = "Geçerli bir e-posta adresi giriniz.")] // Girilen metnin e-posta biçiminde olmasını doğrular
    [Display(Name = "E-Posta")] // Form etiketinde görünecek ad
    public string Email { get; set; } = string.Empty; // Kullanıcının giriş yapacağı e-posta adresi

    [Required(ErrorMessage = "Şifre zorunludur.")] // Parola alanının boş bırakılmasını engeller
    [DataType(DataType.Password)] // Razor view'da <input type="password"> olarak maskelenmesini sağlar
    [Display(Name = "Şifre")] // Form etiketinde görünecek ad
    public string Password { get; set; } = string.Empty; // Kullanıcının parolası

    [Display(Name = "Beni Hatırla")] // Onay kutusunun arayüz etiketi
    public bool RememberMe { get; set; } // Kalıcı oturum çerezi oluşturulup oluşturulmayacağını belirler
}

// Yeni hayvan sahibi kayıt (/Account/Register) formunun verilerini ve doğrulamalarını taşıyan ViewModel
public class RegisterViewModel
{
    [Required(ErrorMessage = "Ad Soyad zorunludur.")] // Ad Soyad alanını zorunlu kılar
    [StringLength(100, MinimumLength = 2, ErrorMessage = "Ad Soyad 2-100 karakter arasında olmalıdır.")] // 2-100 karakter uzunluk sınırı koyar
    [Display(Name = "Ad Soyad")] // Form etiketi
    public string AdSoyad { get; set; } = string.Empty; // Kayıt olan kullanıcının adı soyadı

    [Required(ErrorMessage = "E-posta adresi zorunludur.")] // E-posta alanını zorunlu kılar
    [EmailAddress(ErrorMessage = "Geçerli bir e-posta adresi giriniz.")] // Geçerli e-posta formatı zorunlu kılar
    [Display(Name = "E-Posta")] // Form etiketi
    public string Email { get; set; } = string.Empty; // Kayıt olan kullanıcının e-posta adresi (aynı zamanda UserName)

    [StringLength(20, ErrorMessage = "Telefon numarası en fazla 20 karakter olabilir.")] // Telefon uzunluğunu 20 karakterle sınırlar
    [Display(Name = "Telefon")] // Form etiketi
    public string? Telefon { get; set; } // Opsiyonel telefon numarası

    [Required(ErrorMessage = "Şifre zorunludur.")] // Şifre alanını zorunlu kılar
    [StringLength(100, MinimumLength = 3, ErrorMessage = "Şifre en az 3 karakter olmalıdır.")] // Identity politikasıyla uyumlu en az 3 karakter kuralı
    [DataType(DataType.Password)] // Parola giriş alanı olarak gizli gösterilmesini sağlar
    [Display(Name = "Şifre")] // Form etiketi
    public string Password { get; set; } = string.Empty; // Kullanıcının belirlediği parola

    [Required(ErrorMessage = "Şifre tekrarı zorunludur.")] // Şifre tekrar alanını zorunlu kılar
    [DataType(DataType.Password)] // Parola giriş alanı olarak gizli gösterilmesini sağlar
    [Compare(nameof(Password), ErrorMessage = "Şifreler eşleşmiyor.")] // Password alanı ile birebir eşleşmesini doğrular
    [Display(Name = "Şifre Tekrar")] // Form etiketi
    public string ConfirmPassword { get; set; } = string.Empty; // Hatalı yazımı önlemek için girilen parola tekrarı
}

// Kullanıcının kişisel MCP erişim belirteci yönetim sayfası (/Account/McpToken) için ViewModel
public class McpTokenViewModel
{
    public bool TokenMevcut { get; set; } // Kullanıcının veritabanında aktif bir MCP token hash'i olup olmadığını gösterir
    public DateTime? OlusturmaTarihi { get; set; } // Mevcut token'ın son oluşturulma tarihi (yoksa null)
    public string? YeniUretilenToken { get; set; } // Yeni token üretildiyse yalnızca o sayfa yüklemesinde tek seferlik gösterilen açık token
    public string McpEndpointUrl { get; set; } = string.Empty; // Kullanıcının MCP istemcisine yapıştıracağı tam /mcp sunucu URL'si
    public string KullaniciEmail { get; set; } = string.Empty; // Oturum açmış kullanıcının e-posta adresi
}
