// Oturum açmış kullanıcının kimlik (ClaimTypes) bilgilerine erişmek için ad alanı
using System.Security.Claims;
// Yetkilendirme ([Authorize]) özniteliği için ad alanı
using Microsoft.AspNetCore.Authorization;
// MVC Controller taban sınıfı ve HTTP/CSRF öznitelikleri için ad alanı
using Microsoft.AspNetCore.Mvc;
// HTML <select> açılır listeleri için SelectList sınıfını barındıran ad alanı
using Microsoft.AspNetCore.Mvc.Rendering;
// AsiKaydi veritabanı varlığı (entity) için ad alanı
using VeterinerKlinik.Models;
// Rol sabitleri (Roles.Admin, Roles.Veteriner) için güvenlik ad alanı
using VeterinerKlinik.Security;
// Aşı ve evcil hayvan iş mantığı servis arayüzleri için ad alanı
using VeterinerKlinik.Services.Interfaces;
// Aşı formu görünüm modeli (AsiKaydiFormViewModel) için ad alanı
using VeterinerKlinik.ViewModels;

// Ana MVC denetleyicilerinin bulunduğu ad alanı
namespace VeterinerKlinik.Controllers;

/// <summary>
/// Evcil hayvanların aşı kayıtları için tam CRUD ve hayvan bazlı filtreleme denetleyicisi.
/// Tüm sahiplik (IDOR) ve tarih kuralları ortak IAsiService katmanında doğrulanır.
/// </summary>
// Bu controller'daki tüm aksiyonlara yalnızca kimlik doğrulaması yapmış (giriş yapmış) kullanıcıların erişmesine izin verir
[Authorize]
// Primary constructor ile aşı ve evcil hayvan servislerini enjekte eder ve Controller'dan türetir
public class AsilarController(
    // Aşı kayıtlarının CRUD ve yetki işlemlerini yürüten servis
    IAsiService asiService,
    // Kullanıcının evcil hayvanlarını açılır listelerde göstermek için kullanılan servis
    IEvcilHayvanService hayvanService) : Controller
{
    // Aktif oturumdaki kullanıcının benzersiz kimliğini claim'lerden okuyan kısayol özellik
    private string CurrentUserId => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;
    // Aktif kullanıcının Admin rolüne sahip olup olmadığını döndüren kısayol özellik
    private bool IsAdmin => User.IsInRole(Roles.Admin);
    // Aktif kullanıcının Veteriner rolüne sahip olup olmadığını döndüren kısayol özellik
    private bool IsVeteriner => User.IsInRole(Roles.Veteriner);

    // Kullanıcının aşı kayıtlarını (isteğe bağlı olarak belirli bir hayvana göre filtreleyerek) listeleyen aksiyon
    public async Task<IActionResult> Index(int? hayvanId = null)
    {
        // Filtre açılır listesi yalnızca kullanıcının kendi evcil hayvanlarını içerir
        // Kullanıcının sahip olduğu (veya Admin ise tüm) evcil hayvanları veritabanından çeker
        var hayvanlar = await hayvanService.KullanicininHayvanlariniGetirAsync(CurrentUserId, IsAdmin);
        // Filtreleme dropdown'ı için hayvan ID'si ve adını SelectList nesnesine dönüştürüp ViewBag'e atar
        ViewBag.Hayvanlar = new SelectList(hayvanlar, "Id", "Ad", hayvanId);
        // Görünümde seçili filtre durumunu korumak için hayvanId bilgisini ViewBag'e aktarır
        ViewBag.SeciliHayvanId = hayvanId;

        // Kullanıcının yetkili olduğu aşı kayıtlarını (varsa hayvanId filtresiyle) getirir
        var asilar = await asiService.KullanicininAsilariniGetirAsync(CurrentUserId, IsAdmin, hayvanId);
        // Aşı listesini Index.cshtml görünümüne gönderir
        return View(asilar);
    }

    // Tek bir aşı kaydının ayrıntılarını IDOR kontrolüyle gösteren aksiyon
    public async Task<IActionResult> Details(int id)
    {
        // İlgili aşı kaydını kullanıcının erişim yetkisini doğrulayarak getirir
        var result = await asiService.IdIleGetirYetkiliAsync(id, CurrentUserId, IsAdmin);
        // Kayıt bulunamazsa veya kullanıcı bu kaydın sahibi değilse uygun HTTP hata sonucunu döner
        if (!result.Succeeded)
        {
            // Durum kodu 403 ise HTTP 403 Forbidden (Forbid), aksi halde HTTP 404 Not Found döner
            return result.StatusCode == 403 ? Forbid() : NotFound();
        }
        // Yetkili kullanıcıya aşı kaydının detay görünümünü döndürür
        return View(result.Data);
    }

    // HTTP GET ile yeni aşı kaydı ekleme formunu açar
    [HttpGet]
    // İsteğe bağlı ön-seçili hayvanId ile oluşturma formunu hazırlayan aksiyon
    public async Task<IActionResult> Create(int? hayvanId = null)
    {
        // Form için yeni bir ViewModel örneği oluşturur ve varsa seçili hayvan ID'sini atar
        var vm = new AsiKaydiFormViewModel
        {
            // Parametre gelmediyse 0, geldiyse ilgili hayvanın ID'sini ön-seçim olarak atar
            EvcilHayvanId = hayvanId ?? 0
        };
        // Formdaki evcil hayvan açılır listesini (SelectList) doldurur
        await PopulateHayvanlarAsync(vm);
        // Hazırlanan ViewModel ile Create.cshtml formunu döndürür
        return View(vm);
    }

    // HTTP POST ile gönderilen yeni aşı kaydı formunu işler
    [HttpPost]
    // CSRF saldırılarına karşı anti-forgery token doğrulaması uygular
    [ValidateAntiForgeryToken]
    // Yeni aşı kaydını doğrulayıp veritabanına kaydeden aksiyon metodu
    public async Task<IActionResult> Create(AsiKaydiFormViewModel model)
    {
        // Form verilerinin doğrulama kurallarına (Required, StringLength vb.) uyup uymadığını kontrol eder
        if (!ModelState.IsValid)
        {
            // Hata nedeniyle form tekrar gösterileceğinden evcil hayvan SelectList'ini yeniden doldurur
            await PopulateHayvanlarAsync(model);
            // Doğrulama hatalarıyla birlikte formu yeniden ekrana döndürür
            return View(model);
        }

        // ViewModel alanlarından veritabanına kaydedilecek AsiKaydi varlığını oluşturur
        var entity = new AsiKaydi
        {
            // Aşının uygulanacağı evcil hayvanın ID'si
            EvcilHayvanId = model.EvcilHayvanId,
            // Aşı adının baş/son boşluklarını temizleyerek atar
            AsiAdi = model.AsiAdi.Trim(),
            // Aşının yapıldığı tarih
            YapildigiTarih = model.YapildigiTarih,
            // İsteğe bağlı sonraki doz/hatırlatma tarihi
            SonrakiDozTarihi = model.SonrakiDozTarihi,
            // Aşıyı yapan veteriner adı girildiyse boşluklarını temizleyerek atar
            VeterinerAdi = model.VeterinerAdi?.Trim(),
            // Ek notlar girildiyse boşluklarını temizleyerek atar
            Notlar = model.Notlar?.Trim()
        };

        // Servis katmanında sahiplik (IDOR) ve tarih tutarlılığı kontrolleriyle kaydı oluşturur
        var result = await asiService.OlusturAsync(entity, CurrentUserId, IsAdmin, IsVeteriner);
        // Kayıt oluşturma başarısız olduysa yetki veya iş kuralı hatasını ele alır
        if (!result.Succeeded)
        {
            // Başka kullanıcının hayvanına aşı eklenmeye çalışıldıysa HTTP 403 Forbid döner
            if (result.StatusCode == 403) return Forbid();
            // İş kuralı hatasını (ör. sonraki doz tarihi yapıldığı tarihten önce) ModelState'e ekler
            ModelState.AddModelError(string.Empty, result.ErrorMessage!);
            // Form tekrar gösterileceği için hayvan açılır listesini yeniden doldurur
            await PopulateHayvanlarAsync(model);
            // Hata mesajıyla birlikte oluşturma formunu yeniden döndürür
            return View(model);
        }

        // Yönlendirme sonrası kullanıcıya gösterilecek başarı bildirimini TempData'ya kaydeder
        TempData["Success"] = "Aşı kaydı eklendi.";
        // İlgili hayvanın filtrelenmiş aşı listesine yönlendirir
        return RedirectToAction(nameof(Index), new { hayvanId = model.EvcilHayvanId });
    }

    // HTTP GET ile mevcut aşı kaydını düzenleme formunu açar
    [HttpGet]
    // Belirtilen ID'deki aşı kaydını düzenlemek üzere forma yükleyen aksiyon
    public async Task<IActionResult> Edit(int id)
    {
        // Aşı kaydını yetki kontrolü (IDOR) ile servis katmanından getirir
        var result = await asiService.IdIleGetirYetkiliAsync(id, CurrentUserId, IsAdmin);
        // Kayıt yoksa 404 NotFound, yetkisiz erişimse 403 Forbid döner
        if (!result.Succeeded)
        {
            // Servis durum koduna göre 403 Forbid veya 404 NotFound sonucu üretir
            return result.StatusCode == 403 ? Forbid() : NotFound();
        }

        // Bulunan aşı varlığını kısa bir değişkene alır
        var a = result.Data!;
        // Varlığın mevcut değerlerini düzenleme formuna aktarmak için ViewModel'i doldurur
        var vm = new AsiKaydiFormViewModel
        {
            // Güncellenecek aşı kaydının kimliği
            Id = a.Id,
            // Aşının bağlı olduğu evcil hayvan kimliği
            EvcilHayvanId = a.EvcilHayvanId,
            // Mevcut aşı adı
            AsiAdi = a.AsiAdi,
            // Aşının yapıldığı tarih
            YapildigiTarih = a.YapildigiTarih,
            // Varsa sonraki doz tarihi
            SonrakiDozTarihi = a.SonrakiDozTarihi,
            // Varsa uygulayan veteriner adı
            VeterinerAdi = a.VeterinerAdi,
            // Varsa aşı notları
            Notlar = a.Notlar
        };
        // Düzenleme formundaki evcil hayvan SelectList'ini doldurur
        await PopulateHayvanlarAsync(vm);
        // Dolu ViewModel ile Edit.cshtml görünümünü döndürür
        return View(vm);
    }

    // HTTP POST ile gönderilen aşı kaydı güncelleme formunu işler
    [HttpPost]
    // CSRF saldırılarına karşı anti-forgery token doğrulaması yapar
    [ValidateAntiForgeryToken]
    // Mevcut aşı kaydını doğrulayıp güncelleyen aksiyon metodu
    public async Task<IActionResult> Edit(int id, AsiKaydiFormViewModel model)
    {
        // Route üzerindeki id ile form gövdesindeki model.Id uyuşmuyorsa HTTP 400 Bad Request döner
        if (id != model.Id) return BadRequest();

        // Model doğrulaması geçersizse açılır listeyi yenileyip formu hatalarla geri gösterir
        if (!ModelState.IsValid)
        {
            // Dropdown verisini kaybetmemek için evcil hayvan listesini yeniden doldurur
            await PopulateHayvanlarAsync(model);
            // Düzenleme formunu doğrulama hatalarıyla döndürür
            return View(model);
        }

        // Güncellenmiş form alanlarından AsiKaydi varlığını hazırlar
        var entity = new AsiKaydi
        {
            // Güncellenecek kaydın kimliği
            Id = model.Id,
            // Aşının bağlı olduğu evcil hayvan kimliği
            EvcilHayvanId = model.EvcilHayvanId,
            // Temizlenmiş aşı adı
            AsiAdi = model.AsiAdi.Trim(),
            // Güncellenmiş uygulama tarihi
            YapildigiTarih = model.YapildigiTarih,
            // Güncellenmiş sonraki doz tarihi
            SonrakiDozTarihi = model.SonrakiDozTarihi,
            // Temizlenmiş veteriner adı
            VeterinerAdi = model.VeterinerAdi?.Trim(),
            // Temizlenmiş aşı notları
            Notlar = model.Notlar?.Trim()
        };

        // Servis üzerinden sahiplik (IDOR) ve tarih kontrolleriyle güncellemeyi gerçekleştirir
        var result = await asiService.GuncelleAsync(entity, CurrentUserId, IsAdmin);
        // Güncelleme başarısız olduysa durum koduna göre uygun yanıtı döner
        if (!result.Succeeded)
        {
            // Yetkisiz erişimde HTTP 403 Forbid döner
            if (result.StatusCode == 403) return Forbid();
            // Kayıt bulunamadıysa HTTP 404 Not Found döner
            if (result.StatusCode == 404) return NotFound();
            // Diğer iş kuralı hatalarını ModelState'e ekleyip formu yeniden gösterir
            ModelState.AddModelError(string.Empty, result.ErrorMessage!);
            // Dropdown listesini yeniden doldurur
            await PopulateHayvanlarAsync(model);
            // Düzenleme görünümünü hata mesajıyla döndürür
            return View(model);
        }

        // Başarılı güncelleme bildirimini TempData üzerinden bir sonraki sayfaya taşır
        TempData["Success"] = "Aşı kaydı güncellendi.";
        // Aşı listesi sayfasına yönlendirir
        return RedirectToAction(nameof(Index));
    }

    // HTTP GET ile aşı kaydı silme onay ekranını açar
    [HttpGet]
    // Silinecek aşı kaydının özetini onay ekranında gösteren aksiyon
    public async Task<IActionResult> Delete(int id)
    {
        // Kaydı yetki kontrolü (IDOR) ile servis katmanından getirir
        var result = await asiService.IdIleGetirYetkiliAsync(id, CurrentUserId, IsAdmin);
        // Yetkisizse 403 Forbid, kayıt yoksa 404 NotFound döner
        if (!result.Succeeded)
        {
            // Servis durum koduna göre 403 Forbid veya 404 NotFound sonucunu döndürür
            return result.StatusCode == 403 ? Forbid() : NotFound();
        }
        // Silme onay sayfasına (Delete.cshtml) aşı kaydı verisini gönderir
        return View(result.Data);
    }

    // Silme onay formunun POST isteğini "Delete" aksiyon adıyla eşler
    [HttpPost, ActionName("Delete")]
    // CSRF saldırılarına karşı anti-forgery token doğrulaması uygular
    [ValidateAntiForgeryToken]
    // Onaylanmış aşı kaydını veritabanından silen aksiyon metodu
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        // Servis katmanı aracılığıyla yetki kontrolü yaparak aşı kaydını siler
        var result = await asiService.SilAsync(id, CurrentUserId, IsAdmin);
        // Silme işlemi başarısız olduysa durum koduna göre tepki verir
        if (!result.Succeeded)
        {
            // Başkasının kaydını silme girişiminde HTTP 403 Forbid döner
            if (result.StatusCode == 403) return Forbid();
            // Silinecek kayıt yoksa HTTP 404 Not Found döner
            if (result.StatusCode == 404) return NotFound();
            // Başka bir hata varsa mesajı TempData["Error"] içine yazar
            TempData["Error"] = result.ErrorMessage;
            // Hata mesajıyla liste ekranına yönlendirir
            return RedirectToAction(nameof(Index));
        }

        // Silme işleminin başarılı olduğunu TempData üzerinden kullanıcıya bildirir
        TempData["Success"] = "Aşı kaydı silindi.";
        // Aşılar listesine geri yönlendirir
        return RedirectToAction(nameof(Index));
    }

    // Create ve Edit formlarındaki evcil hayvan açılır listesini (SelectList) dolduran yardımcı metot
    private async Task PopulateHayvanlarAsync(AsiKaydiFormViewModel vm)
    {
        // Yalnızca aktif kullanıcının (veya Admin ise tüm) evcil hayvanlarını çeker
        var hayvanlar = await hayvanService.KullanicininHayvanlariniGetirAsync(CurrentUserId, IsAdmin);
        // Value alanı "Id", görünen metni "Ad" olacak şekilde seçili öğeli SelectList oluşturur
        vm.EvcilHayvanlar = new SelectList(hayvanlar, "Id", "Ad", vm.EvcilHayvanId);
    }
}