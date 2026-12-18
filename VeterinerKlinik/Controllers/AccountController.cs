// Oturum açmış kullanıcının kimlik (ClaimTypes) bilgilerini okumak için ad alanı
using System.Security.Claims;
// Yetkilendirme ([Authorize]) özniteliği için ad alanı
using Microsoft.AspNetCore.Authorization;
// ASP.NET Core Identity kullanıcı ve oturum yönetimi (UserManager, SignInManager) için ad alanı
using Microsoft.AspNetCore.Identity;
// MVC Controller taban sınıfı ve HTTP/CSRF öznitelikleri için ad alanı
using Microsoft.AspNetCore.Mvc;
// ApplicationUser model sınıfı için ad alanı
using VeterinerKlinik.Models;
// Rol sabitleri (Roles.Admin, Roles.Veteriner, Roles.Uye) için güvenlik ad alanı
using VeterinerKlinik.Security;
// MCP token üretim ve iptal servisi arayüzü (IMcpTokenService) için ad alanı
using VeterinerKlinik.Services.Interfaces;
// Giriş, kayıt ve MCP token görünüm modelleri (ViewModel) için ad alanı
using VeterinerKlinik.ViewModels;

// Ana MVC denetleyicilerinin bulunduğu ad alanı
namespace VeterinerKlinik.Controllers;

/// <summary>
/// Kullanıcı girişi (Login), üye kaydı (Register), çıkış (Logout), yetkisiz erişim (AccessDenied)
/// ve kişisel MCP Bearer Token yönetim sayfalarını sunan denetleyici.
/// </summary>
// Primary constructor ile Identity yöneticileri ve MCP token servisi enjekte edilir; Controller'dan türetilir
public class AccountController(
    // Kullanıcı bulma, oluşturma ve rol atama işlemlerini yöneten Identity servisi
    UserManager<ApplicationUser> userManager,
    // Parola doğrulama, oturum açma ve çıkış işlemlerini yöneten Identity servisi
    SignInManager<ApplicationUser> signInManager,
    // Kullanıcıya özel MCP Bearer Token üretme ve iptal etme servisi
    IMcpTokenService mcpTokenService) : Controller
{
    // HTTP GET istekleriyle giriş (Login) formunu ekrana getirir
    [HttpGet]
    // İsteğe bağlı returnUrl parametresiyle giriş sayfasını açan aksiyon metodu
    public IActionResult Login(string? returnUrl = null)
    {
        // Kullanıcı zaten oturum açmışsa tekrar giriş ekranını göstermek yerine ana sayfaya yönlendirir
        if (User.Identity?.IsAuthenticated == true)
        {
            // Ana sayfa (HomeController.Index) aksiyonuna yönlendirme yapar
            return RedirectToAction("Index", "Home");
        }
        // Giriş sonrası geri dönülecek hedef URL bilgisini görünümde (formda) saklanmak üzere ViewData'ya koyar
        ViewData["ReturnUrl"] = returnUrl;
        // Boş giriş formunu (Login.cshtml) ekrana döndürür
        return View();
    }

    /// <summary>
    /// E-posta ve şifre ile Identity oturumu açar; kullanıcıyı rolüne uygun panele yönlendirir
    /// (Admin -> Admin Paneli, Veteriner -> Hekim Paneli, Üye -> Evcil Hayvanlarım).
    /// </summary>
    // HTTP POST ile gönderilen giriş formu verilerini işler
    [HttpPost]
    // CSRF (Cross-Site Request Forgery) saldırılarına karşı formdaki gizli anti-forgery token'ını doğrular
    [ValidateAntiForgeryToken] // CSRF (Cross-Site Request Forgery) saldırılarına karşı koruma
    // Kullanıcının e-posta/şifre bilgilerini doğrulayarak oturum açan aksiyon metodu
    public async Task<IActionResult> Login(LoginViewModel model, string? returnUrl = null)
    {
        // Hata durumunda form tekrar çizilirken ReturnUrl değerinin kaybolmaması için ViewData'ya aktarır
        ViewData["ReturnUrl"] = returnUrl;
        // Form alanlarının (e-posta, şifre) doğrulama kurallarını geçip geçmediğini kontrol eder
        if (!ModelState.IsValid)
        {
            // Doğrulama hataları varsa mevcut girdiyle birlikte giriş formunu yeniden gösterir
            return View(model);
        }

        // Girilen e-posta adresine karşılık gelen kullanıcı kaydını veritabanında arar
        var user = await userManager.FindByEmailAsync(model.Email);
        // E-posta sistemde kayıtlı değilse giriş işlemini başarısız sayar
        if (user is null)
        {
            // Güvenlik: Kullanıcı var mı yok mu bilgisini sızdırmamak için genel hata mesajı verilir
            // ModelState'e genel bir doğrulama hatası ekler (kullanıcı numaralandırma saldırısını önler)
            ModelState.AddModelError(string.Empty, "E-posta veya şifre hatalı.");
            // Hata mesajıyla birlikte giriş formunu yeniden döndürür
            return View(model);
        }

        // Kullanıcının parolasını kontrol eder ve doğruysa kimlik doğrulama çerezini (cookie) oluşturur
        var result = await signInManager.PasswordSignInAsync(
            user.UserName!, model.Password, model.RememberMe, lockoutOnFailure: false);

        // Parola yanlışsa veya oturum açılamadıysa genel hata mesajı gösterir
        if (!result.Succeeded)
        {
            // Genel kimlik doğrulama hatasını ModelState'e ekler
            ModelState.AddModelError(string.Empty, "E-posta veya şifre hatalı.");
            // Giriş ekranını hata ile yeniden gösterir
            return View(model);
        }

        // Open Redirect saldırısını önlemek için yalnızca yerel (local) URL'lere yönlendir
        // returnUrl doluysa ve uygulama içi güvenli bir yolsa kullanıcıyı oraya gönderir
        if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl))
        {
            // Güvenli yerel adrese HTTP 302 yönlendirmesi yapar
            return Redirect(returnUrl);
        }

        // Kullanıcının Admin rolüne sahip olup olmadığını kontrol eder
        if (await userManager.IsInRoleAsync(user, Roles.Admin))
        {
            // Admin kullanıcısını doğrudan Admin alanındaki Dashboard sayfasına yönlendirir
            return RedirectToAction("Index", "Dashboard", new { area = "Admin" });
        }

        // Kullanıcının Veteriner rolüne sahip olup olmadığını kontrol eder
        if (await userManager.IsInRoleAsync(user, Roles.Veteriner))
        {
            // Veteriner hekimi kendi çalışma paneline yönlendirir
            return RedirectToAction("Index", "VeterinerPanel");
        }

        // Standart üyeyi kendi evcil hayvanlarını yöneteceği sayfaya yönlendirir
        return RedirectToAction("Index", "EvcilHayvanlar");
    }

    // HTTP GET istekleriyle yeni üye kayıt (Register) formunu gösterir
    [HttpGet]
    // Kayıt sayfasını açan aksiyon metodu
    public IActionResult Register()
    {
        // Zaten giriş yapmış bir kullanıcı kayıt sayfasına gelirse ana sayfaya yönlendirilir
        if (User.Identity?.IsAuthenticated == true)
        {
            // Ana sayfaya yönlendirir
            return RedirectToAction("Index", "Home");
        }
        // Boş kayıt formunu (Register.cshtml) döndürür
        return View();
    }

    /// <summary>
    /// Yeni hayvan sahibi hesabı oluşturur, otomatik olarak 'Uye' rolünü atar ve oturumu açar.
    /// </summary>
    // HTTP POST ile gönderilen yeni üye kayıt formunu işler
    [HttpPost]
    // CSRF saldırılarına karşı formun anti-forgery token doğrulamasını zorunlu kılar
    [ValidateAntiForgeryToken]
    // Yeni kullanıcı kaydını oluşturan aksiyon metodu
    public async Task<IActionResult> Register(RegisterViewModel model)
    {
        // Kayıt formundaki tüm doğrulama özniteliklerinin (Required, EmailAddress, Compare vb.) geçerliliğini denetler
        if (!ModelState.IsValid)
        {
            // Geçersiz alanlar varsa doğrulama mesajlarıyla formu yeniden gösterir
            return View(model);
        }

        // Form verilerinden yeni bir ApplicationUser varlığı oluşturur
        var user = new ApplicationUser
        {
            // Identity kullanıcı adı olarak e-posta adresini atar
            UserName = model.Email,
            // Kullanıcının e-posta adresini atar
            Email = model.Email,
            // E-posta doğrulama adımı olmadan doğrudan aktif hesap olarak işaretler
            EmailConfirmed = true,
            // Ad soyad bilgisinin başındaki ve sonundaki boşlukları temizleyerek atar
            AdSoyad = model.AdSoyad.Trim(),
            // Telefon numarası girildiyse baş/son boşluklarını temizleyerek atar
            Telefon = model.Telefon?.Trim(),
            // Hesabın oluşturulma zamanını UTC saat diliminde kaydeder
            KayitTarihi = DateTime.UtcNow
        };

        // Kullanıcıyı parolasını hash'leyerek Identity veritabanına kaydeder
        var result = await userManager.CreateAsync(user, model.Password);
        // Parola politikası veya mükerrer e-posta nedeniyle kayıt başarısız olduysa hataları forma ekler
        if (!result.Succeeded)
        {
            // Identity tarafından döndürülen her bir hatayı dolaşır
            foreach (var error in result.Errors)
            {
                // İlgili hata açıklamasını ModelState özetine ekler
                ModelState.AddModelError(string.Empty, error.Description);
            }
            // Hatalarla birlikte kayıt sayfasını yeniden gösterir
            return View(model);
        }

        // Yeni kayıt olan her kullanıcıya varsayılan olarak "Uye" (hayvan sahibi) rolünü atar
        await userManager.AddToRoleAsync(user, Roles.Uye);
        // Kullanıcıyı kalıcı olmayan (tarayıcı oturumu süresince) çerez ile otomatik giriş yaptırır
        await signInManager.SignInAsync(user, isPersistent: false);

        // Yönlendirme sonrası tek seferlik gösterilecek başarı bildirimini TempData'ya yazar
        TempData["Success"] = "Kaydınız başarıyla oluşturuldu. Hoş geldiniz!";
        // Yeni üyeyi evcil hayvanlarını ekleyebileceği sayfaya yönlendirir
        return RedirectToAction("Index", "EvcilHayvanlar");
    }

    // Çıkış işleminin durum değiştirmesi nedeniyle yalnızca HTTP POST ile çağrılmasını zorunlu kılar
    [HttpPost]
    // CSRF kaynaklı zorla çıkış (logout CSRF) saldırılarını engeller
    [ValidateAntiForgeryToken]
    // Yalnızca oturum açmış kullanıcıların çıkış aksiyonunu çağırabilmesini sağlar
    [Authorize]
    // Kullanıcının oturum çerezini sonlandıran aksiyon metodu
    public async Task<IActionResult> Logout()
    {
        // Identity oturumunu kapatarak kimlik doğrulama çerezini temizler
        await signInManager.SignOutAsync();
        // Çıkış sonrası kullanıcıyı ana sayfaya yönlendirir
        return RedirectToAction("Index", "Home");
    }

    // HTTP GET ile yetkisiz erişim (403) bilgilendirme sayfasını gösterir
    [HttpGet]
    // Rol veya politika yetersizliği durumunda yönlendirilen erişim reddedildi aksiyonu
    public IActionResult AccessDenied()
    {
        // AccessDenied.cshtml görünümünü ekrana döndürür
        return View();
    }

    /// <summary>
    /// Oturumu açık kullanıcının MCP erişim belirteci durumunu ve MCP Inspector bağlantı kılavuzunu gösterir.
    /// </summary>
    // HTTP GET ile kişisel MCP Token yönetim ekranını açar
    [HttpGet]
    // Sadece giriş yapmış kullanıcıların kendi MCP token ekranını görmesini sağlar
    [Authorize]
    // Kullanıcının mevcut MCP token durumunu ve bağlantı bilgilerini hazırlayan aksiyon metodu
    public async Task<IActionResult> McpToken()
    {
        // Aktif kullanıcının benzersiz kimliğini claim'lerden okur
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        // Kullanıcı kaydını veritabanından getirir
        var user = await userManager.FindByIdAsync(userId);
        // Kullanıcı kaydı bulunamazsa HTTP 404 Not Found döner
        if (user is null) return NotFound();

        // Görünümün ihtiyaç duyduğu token durumu ve uç nokta bilgilerini ViewModel'e doldurur
        var vm = new McpTokenViewModel
        {
            // Veritabanında hash'lenmiş bir MCP token varsa token mevcut olarak işaretler
            TokenMevcut = !string.IsNullOrWhiteSpace(user.McpTokenHash),
            // Token'ın en son üretilme zamanını aktarır
            OlusturmaTarihi = user.McpTokenOlusturmaTarihi,
            // Yeni üretilen düz metin token'ı TempData üzerinden yalnızca tek bir istekte gösterilmek üzere okur
            YeniUretilenToken = TempData["YeniMcpToken"] as string, // Yalnızca üretim sonrası 1 kez gösterilir
            // Aktif sunucu şeması ve alan adına göre tam /mcp uç nokta adresini dinamik üretir
            McpEndpointUrl = $"{Request.Scheme}://{Request.Host}/mcp",
            // Kullanıcının e-posta adresini bağlantı örneklerinde göstermek üzere aktarır
            KullaniciEmail = user.Email ?? string.Empty
        };

        // Hazırlanan ViewModel ile McpToken.cshtml görünümünü döndürür
        return View(vm);
    }

    // Yeni MCP token üretimi veri değiştirdiği için yalnızca HTTP POST ile çalışır
    [HttpPost]
    // CSRF saldırılarına karşı anti-forgery token doğrulaması uygular
    [ValidateAntiForgeryToken]
    // Yalnızca oturum açmış kullanıcıların kendi adlarına token üretebilmesini sağlar
    [Authorize]
    // Oturum açmış kullanıcı için yeni bir kişisel MCP Bearer Token üreten aksiyon metodu
    public async Task<IActionResult> McpTokenUret()
    {
        // Aktif kullanıcının kimlik bilgisini claim'lerden okur
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        // Servis katmanı üzerinden kriptografik yeni bir token üretip hash'ini veritabanına kaydeder
        var result = await mcpTokenService.KullaniciIcinTokenUretAsync(userId);
        // Token üretimi başarısız olduysa hata mesajını TempData'ya yazar
        if (!result.Succeeded)
        {
            // Bir sonraki sayfada gösterilmek üzere hata mesajını TempData["Error"] içine koyar
            TempData["Error"] = result.ErrorMessage;
        }
        else
        {
            // Ham token yalnızca bu seferlik ekranda gösterilmek üzere TempData'ya aktarılır
            TempData["YeniMcpToken"] = result.Data!.Token;
            // Kullanıcıya token'ı kopyalamasını hatırlatan başarı mesajını TempData'ya yazar
            TempData["Success"] = "Yeni MCP erişim belirteciniz üretildi. Güvenlik gereği yalnızca bu ekranda görüntülenir, lütfen kopyalayın.";
        }

        // PRG (Post-Redirect-Get) deseniyle McpToken ekranına yönlendirir
        return RedirectToAction(nameof(McpToken));
    }

    // Mevcut MCP token iptali durum değiştirdiği için yalnızca HTTP POST ile çalışır
    [HttpPost]
    // CSRF saldırılarına karşı anti-forgery token doğrulaması uygular
    [ValidateAntiForgeryToken]
    // Yalnızca oturum açmış kullanıcıların kendi token'larını iptal edebilmesini sağlar
    [Authorize]
    // Kullanıcının aktif MCP Bearer Token'ını geçersiz kılan aksiyon metodu
    public async Task<IActionResult> McpTokenIptal()
    {
        // Aktif kullanıcının kimliğini claim'lerden okur
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        // Servis üzerinden kullanıcının token hash'ini silerek mevcut token'ı geçersiz kılar
        await mcpTokenService.TokenIptalEtAsync(userId);
        // İptal işleminin tamamlandığını bildiren mesajı TempData'ya yazar
        TempData["Success"] = "MCP erişim belirteciniz iptal edildi.";
        // PRG deseniyle McpToken sayfasına geri yönlendirir
        return RedirectToAction(nameof(McpToken));
    }
}