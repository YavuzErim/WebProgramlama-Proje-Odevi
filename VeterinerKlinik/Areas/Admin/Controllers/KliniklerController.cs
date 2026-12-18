// Rol bazlı yetkilendirme ([Authorize]) özniteliği için ad alanı
using Microsoft.AspNetCore.Authorization;
// MVC Controller taban sınıfı, [Area] ve HTTP/CSRF öznitelikleri için ad alanı
using Microsoft.AspNetCore.Mvc;
// Klinik veritabanı varlığı (entity) için ad alanı
using VeterinerKlinik.Models;
// Rol sabitleri (Roles.Admin) için güvenlik ad alanı
using VeterinerKlinik.Security;
// Klinik iş mantığı servis arayüzü (IKlinikService) için ad alanı
using VeterinerKlinik.Services.Interfaces;

// Admin alanındaki denetleyicilerin bulunduğu ad alanı
namespace VeterinerKlinik.Areas.Admin.Controllers;

/// <summary>
/// Admin panelinde Klinik varlığı için tam CRUD (Create, Read, Update, Delete) işlemlerini yönetir.
/// </summary>
// Bu denetleyiciyi "Admin" MVC alanına (/Admin/Klinikler) bağlar
[Area("Admin")]
// Yalnızca Admin rolündeki kullanıcıların klinik yönetimi yapmasına izin verir
[Authorize(Roles = Roles.Admin)]
// Primary constructor ile IKlinikService bağımlılığını enjekte eder ve Controller'dan türetir
public class KliniklerController(IKlinikService klinikService) : Controller
{
    // Sistemdeki tüm klinikleri (aktif/pasif) getirip Index.cshtml görünümüne gönderen aksiyon
    public async Task<IActionResult> Index() => View(await klinikService.TumKlinikleriGetirAsync());

    // Belirtilen ID'deki kliniğin detay bilgilerini gösteren aksiyon
    public async Task<IActionResult> Details(int id)
    {
        // Kliniği servis katmanından kimliğine göre getirir
        var klinik = await klinikService.IdIleGetirAsync(id);
        // Klinik bulunamazsa HTTP 404 NotFound, bulunursa Details görünümünü döndürür
        return klinik is null ? NotFound() : View(klinik);
    }

    // HTTP GET ile yeni klinik ekleme formunu açar
    [HttpGet]
    // Boş Klinik nesnesiyle Create.cshtml görünümünü döndüren aksiyon
    public IActionResult Create() => View(new Klinik());

    // HTTP POST ile gönderilen yeni klinik ekleme formunu işler
    [HttpPost]
    // CSRF saldırılarına karşı anti-forgery token doğrulaması uygular
    [ValidateAntiForgeryToken]
    // Yeni klinik kaydını doğrulayıp veritabanına ekleyen aksiyon metodu
    public async Task<IActionResult> Create(Klinik model)
    {
        // Model üzerindeki doğrulama kuralları geçersizse formu hatalarla birlikte geri gösterir
        if (!ModelState.IsValid) return View(model);

        // Servis katmanında iş kuralları (ör. açılış < kapanış saati) kontrolüyle kliniği oluşturur
        var result = await klinikService.OlusturAsync(model);
        // Servis başarısız dönerse hata mesajını ModelState'e ekleyip formu yeniden gösterir
        if (!result.Succeeded)
        {
            // Hata mesajını doğrulama özetine ekler
            ModelState.AddModelError(string.Empty, result.ErrorMessage!);
            // Oluşturma formunu hata mesajıyla döndürür
            return View(model);
        }

        // Başarılı oluşturma bildirimini TempData üzerinden bir sonraki sayfaya taşır
        TempData["Success"] = $"'{model.Ad}' kliniği oluşturuldu.";
        // Klinikler listesi sayfasına yönlendirir
        return RedirectToAction(nameof(Index));
    }

    // HTTP GET ile mevcut kliniği düzenleme formunu açar
    [HttpGet]
    // Düzenlenecek kliniğin bilgilerini forma yükleyen aksiyon
    public async Task<IActionResult> Edit(int id)
    {
        // Kliniği ID değerine göre servis katmanından getirir
        var klinik = await klinikService.IdIleGetirAsync(id);
        // Klinik yoksa HTTP 404 NotFound, varsa Edit görünümünü döndürür
        return klinik is null ? NotFound() : View(klinik);
    }

    // HTTP POST ile gönderilen klinik güncelleme formunu işler
    [HttpPost]
    // CSRF saldırılarına karşı anti-forgery token doğrulaması uygular
    [ValidateAntiForgeryToken]
    // Mevcut klinik bilgilerini doğrulayıp güncelleyen aksiyon metodu
    public async Task<IActionResult> Edit(int id, Klinik model)
    {
        // URL'deki id parametresi ile formdaki model.Id uyuşmuyorsa HTTP 400 BadRequest döner
        if (id != model.Id) return BadRequest();
        // Model doğrulama kuralları geçersizse düzenleme formunu hatalarla geri gösterir
        if (!ModelState.IsValid) return View(model);

        // Servis katmanında iş kuralları denetimiyle kliniği günceller
        var result = await klinikService.GuncelleAsync(model);
        // Güncelleme başarısızsa hata mesajını ModelState'e ekleyip formu yeniden gösterir
        if (!result.Succeeded)
        {
            // Servisten dönen hata açıklamasını doğrulama özetine ekler
            ModelState.AddModelError(string.Empty, result.ErrorMessage!);
            // Düzenleme görünümünü hata mesajıyla döndürür
            return View(model);
        }

        // Başarılı güncelleme bildirimini TempData["Success"] içine kaydeder
        TempData["Success"] = "Klinik bilgileri güncellendi.";
        // Klinikler listesine yönlendirir
        return RedirectToAction(nameof(Index));
    }

    // HTTP GET ile klinik silme onay sayfasını açar
    [HttpGet]
    // Silinecek kliniğin özetini onay ekranında gösteren aksiyon
    public async Task<IActionResult> Delete(int id)
    {
        // Silinecek kliniği ID değerine göre getirir
        var klinik = await klinikService.IdIleGetirAsync(id);
        // Klinik bulunamazsa HTTP 404 NotFound, bulunursa Delete onay görünümünü döndürür
        return klinik is null ? NotFound() : View(klinik);
    }

    // Silme onay formunun HTTP POST isteğini "Delete" aksiyon adıyla eşler
    [HttpPost, ActionName("Delete")]
    // CSRF saldırılarına karşı anti-forgery token doğrulaması uygular
    [ValidateAntiForgeryToken]
    // Onaylanmış klinik kaydını veritabanından silen aksiyon metodu
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        // Servis katmanı aracılığıyla kliniği (bağlı hekim/hizmet kontrolleriyle) siler
        var result = await klinikService.SilAsync(id);
        // İlişkili kayıtlar sebebiyle silme engellendiyse hatayı TempData'ya yazar
        if (!result.Succeeded)
        {
            // Hata mesajını TempData["Error"] ile kullanıcıya göstermek üzere saklar
            TempData["Error"] = result.ErrorMessage;
            // Klinikler listesine geri yönlendirir
            return RedirectToAction(nameof(Index));
        }

        // Başarılı silme bildirimini TempData["Success"] içine kaydeder
        TempData["Success"] = "Klinik silindi.";
        // Klinikler listesine yönlendirir
        return RedirectToAction(nameof(Index));
    }
}