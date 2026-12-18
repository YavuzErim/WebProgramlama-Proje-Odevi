// Rol bazlı yetkilendirme ([Authorize]) özniteliği için ad alanı
using Microsoft.AspNetCore.Authorization;
// MVC Controller taban sınıfı, [Area] ve HTTP/CSRF öznitelikleri için ad alanı
using Microsoft.AspNetCore.Mvc;
// Klinik açılır listesi için SelectList sınıfını barındıran ad alanı
using Microsoft.AspNetCore.Mvc.Rendering;
// Hizmet veritabanı varlığı (entity) için ad alanı
using VeterinerKlinik.Models;
// Rol sabitleri (Roles.Admin) için güvenlik ad alanı
using VeterinerKlinik.Security;
// Hizmet ve klinik servis arayüzlerine erişmek için ad alanı
using VeterinerKlinik.Services.Interfaces;

// Admin alanındaki denetleyicilerin bulunduğu ad alanı
namespace VeterinerKlinik.Areas.Admin.Controllers;

/// <summary>
/// Admin panelinde Hizmet varlığı (süre, ücret, klinik bağı) için tam CRUD işlemlerini yönetir.
/// </summary>
// Bu denetleyiciyi "Admin" MVC alanına (/Admin/Hizmetler) bağlar
[Area("Admin")]
// Yalnızca Admin rolüne sahip kullanıcıların hizmet yönetimi yapabilmesini zorunlu kılar
[Authorize(Roles = Roles.Admin)]
// Primary constructor ile hizmet ve klinik servislerini enjekte eder ve Controller'dan türetir
public class HizmetlerController(
    // Hizmet CRUD ve iş kuralı kontrollerini yürüten servis
    IHizmetService hizmetService,
    // Hizmetlerin bağlı olduğu klinikleri açılır listelere doldurmak için kullanılan servis
    IKlinikService klinikService) : Controller
{
    // Tüm hizmetleri (aktif ve pasif dahil) isteğe bağlı klinik filtresiyle listeleyen aksiyon
    public async Task<IActionResult> Index(int? klinikId = null)
    {
        // Filtreleme dropdown'ı için sistemdeki tüm klinikleri getirir
        var klinikler = await klinikService.TumKlinikleriGetirAsync();
        // Klinik ID ve adlarından oluşan, varsa seçili klinikId'yi koruyan SelectList'i ViewBag'e atar
        ViewBag.Klinikler = new SelectList(klinikler, "Id", "Ad", klinikId);
        // Pasif olanlar da dahil hizmet listesini (varsa klinikId filtresiyle) Index görünümüne döndürür
        return View(await hizmetService.TumHizmetleriGetirAsync(sadeceAktif: false, klinikId: klinikId));
    }

    // Tek bir hizmet kaydının ayrıntılarını gösteren aksiyon
    public async Task<IActionResult> Details(int id)
    {
        // Belirtilen ID'deki hizmeti servis katmanından getirir
        var hizmet = await hizmetService.IdIleGetirAsync(id);
        // Hizmet bulunamazsa HTTP 404 NotFound, bulunursa Details görünümünü döndürür
        return hizmet is null ? NotFound() : View(hizmet);
    }

    // HTTP GET ile yeni hizmet ekleme formunu açar
    [HttpGet]
    // Boş Hizmet modeli ve klinik açılır listesiyle oluşturma sayfasını hazırlayan aksiyon
    public async Task<IActionResult> Create()
    {
        // Formdaki klinik seçim listesini (SelectList) doldurur
        await LoadKliniklerAsync();
        // Yeni boş bir Hizmet nesnesiyle Create.cshtml görünümünü döndürür
        return View(new Hizmet());
    }

    // HTTP POST ile gönderilen yeni hizmet ekleme formunu işler
    [HttpPost]
    // CSRF saldırılarına karşı anti-forgery token doğrulaması uygular
    [ValidateAntiForgeryToken]
    // Yeni hizmet kaydını doğrulayıp veritabanına ekleyen aksiyon metodu
    public async Task<IActionResult> Create(Hizmet model)
    {
        // Form modelinin DataAnnotations doğrulamalarını geçip geçmediğini kontrol eder
        if (!ModelState.IsValid)
        {
            // Hata nedeniyle form tekrar gösterileceğinden klinik SelectList'ini seçili değerle yeniden doldurur
            await LoadKliniklerAsync(model.KlinikId);
            // Doğrulama hatalarıyla birlikte formu yeniden gösterir
            return View(model);
        }

        // Servis katmanı üzerinden iş kurallarını kontrol ederek yeni hizmeti kaydeder
        var result = await hizmetService.OlusturAsync(model);
        // Servis katmanından iş kuralı hatası döndüyse ModelState'e ekleyip formu geri gösterir
        if (!result.Succeeded)
        {
            // Hata mesajını doğrulama özetine ekler
            ModelState.AddModelError(string.Empty, result.ErrorMessage!);
            // Klinik açılır listesini yeniden doldurur
            await LoadKliniklerAsync(model.KlinikId);
            // Hata mesajıyla birlikte oluşturma görünümünü döndürür
            return View(model);
        }

        // Başarılı oluşturma bildirimini yönlendirme sonrası gösterilmek üzere TempData'ya yazar
        TempData["Success"] = $"'{model.Ad}' hizmeti oluşturuldu.";
        // Hizmetler listesi sayfasına yönlendirir
        return RedirectToAction(nameof(Index));
    }

    // HTTP GET ile mevcut hizmeti düzenleme formunu açar
    [HttpGet]
    // Düzenlenecek hizmetin mevcut verilerini forma yükleyen aksiyon
    public async Task<IActionResult> Edit(int id)
    {
        // Belirtilen ID'deki hizmeti veritabanından getirir
        var hizmet = await hizmetService.IdIleGetirAsync(id);
        // Hizmet kaydı bulunamazsa HTTP 404 NotFound döner
        if (hizmet is null) return NotFound();
        // Hizmetin mevcut kliniğini ön-seçili yaparak klinik SelectList'ini doldurur
        await LoadKliniklerAsync(hizmet.KlinikId);
        // Dolu Hizmet modeliyle Edit.cshtml görünümünü döndürür
        return View(hizmet);
    }

    // HTTP POST ile gönderilen hizmet güncelleme formunu işler
    [HttpPost]
    // CSRF saldırılarına karşı anti-forgery token doğrulaması uygular
    [ValidateAntiForgeryToken]
    // Mevcut hizmet kaydını doğrulayıp güncelleyen aksiyon metodu
    public async Task<IActionResult> Edit(int id, Hizmet model)
    {
        // Route üzerindeki id ile formdaki model.Id uyuşmuyorsa HTTP 400 BadRequest döner
        if (id != model.Id) return BadRequest();
        // Model doğrulaması geçersizse klinik listesini yenileyip formu geri döndürür
        if (!ModelState.IsValid)
        {
            // Klinik açılır listesini seçili değerle tekrar doldurur
            await LoadKliniklerAsync(model.KlinikId);
            // Doğrulama hatalarıyla formu geri gösterir
            return View(model);
        }

        // Servis üzerinden hizmet bilgilerini günceller
        var result = await hizmetService.GuncelleAsync(model);
        // Güncelleme başarısızsa hata mesajını ModelState'e ekleyip formu tekrar gösterir
        if (!result.Succeeded)
        {
            // Servisten dönen hata mesajını doğrulama özetine ekler
            ModelState.AddModelError(string.Empty, result.ErrorMessage!);
            // Klinik açılır listesini yeniden doldurur
            await LoadKliniklerAsync(model.KlinikId);
            // Düzenleme görünümünü hata ile döndürür
            return View(model);
        }

        // Başarılı güncelleme bildirimini TempData'ya yazar
        TempData["Success"] = "Hizmet bilgileri güncellendi.";
        // Hizmet listesi sayfasına yönlendirir
        return RedirectToAction(nameof(Index));
    }

    // HTTP GET ile hizmet silme onay sayfasını açar
    [HttpGet]
    // Silinecek hizmetin bilgilerini onay ekranında gösteren aksiyon
    public async Task<IActionResult> Delete(int id)
    {
        // Belirtilen ID'deki hizmeti servis katmanından getirir
        var hizmet = await hizmetService.IdIleGetirAsync(id);
        // Hizmet bulunamazsa HTTP 404 NotFound, bulunursa Delete onay görünümünü döndürür
        return hizmet is null ? NotFound() : View(hizmet);
    }

    // Silme onay formunun HTTP POST isteğini "Delete" aksiyon adıyla eşler
    [HttpPost, ActionName("Delete")]
    // CSRF saldırılarına karşı anti-forgery token doğrulaması uygular
    [ValidateAntiForgeryToken]
    // Onaylanmış hizmet kaydını veritabanından silen aksiyon metodu
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        // Servis üzerinden hizmetin silinmesini (bağlı randevu kontrolüyle birlikte) dener
        var result = await hizmetService.SilAsync(id);
        // İlişkili kayıtlar nedeniyle silinemezse hata mesajını TempData'ya yazar
        if (!result.Succeeded)
        {
            // Hata mesajını TempData["Error"] üzerinden bir sonraki sayfaya taşır
            TempData["Error"] = result.ErrorMessage;
            // Hizmet listesi sayfasına yönlendirir
            return RedirectToAction(nameof(Index));
        }

        // Başarılı silme bildirimini TempData["Success"] içine kaydeder
        TempData["Success"] = "Hizmet silindi.";
        // Hizmet listesi sayfasına yönlendirir
        return RedirectToAction(nameof(Index));
    }

    // Formlardaki klinik açılır listesini (SelectList) yükleyip ViewBag.Klinikler'e atayan yardımcı metot
    private async Task LoadKliniklerAsync(int? selectedId = null)
    {
        // Sistemdeki tüm klinikleri servis katmanından getirir
        var klinikler = await klinikService.TumKlinikleriGetirAsync();
        // Value="Id", Text="Ad" olacak şekilde seçili öğeli SelectList oluşturup ViewBag'e yazar
        ViewBag.Klinikler = new SelectList(klinikler, "Id", "Ad", selectedId);
    }
}