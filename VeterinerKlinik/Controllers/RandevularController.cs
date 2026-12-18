// Oturum açmış kullanıcının kimlik (ClaimTypes) bilgilerini okumak için ad alanı
using System.Security.Claims;
// Yetkilendirme ([Authorize]) özniteliği için ad alanı
using Microsoft.AspNetCore.Authorization;
// MVC Controller taban sınıfı ve HTTP/CSRF öznitelikleri için ad alanı
using Microsoft.AspNetCore.Mvc;
// Form açılır listeleri için SelectList sınıfını barındıran ad alanı
using Microsoft.AspNetCore.Mvc.Rendering;
// Randevu oluşturma ve güncelleme DTO sınıfları için ad alanı
using VeterinerKlinik.DTOs;
// Rol sabitleri (Roles.Admin, Roles.Veteriner) için güvenlik ad alanı
using VeterinerKlinik.Security;
// Randevu, hayvan, hizmet ve veteriner servis arayüzleri için ad alanı
using VeterinerKlinik.Services.Interfaces;
// Randevu formu görünüm modeli (RandevuFormViewModel) için ad alanı
using VeterinerKlinik.ViewModels;

// Ana MVC denetleyicilerinin bulunduğu ad alanı
namespace VeterinerKlinik.Controllers;

/// <summary>
/// Üyelerin kendi evcil hayvanları için randevu oluşturma, düzenleme, iptal etme ve silme işlemlerini yönetir.
/// Çakışma kontrolü ve IDOR koruması ortak IRandevuService üzerinden yürütülür.
/// </summary>
// Bu controller'daki tüm aksiyonlara yalnızca giriş yapmış kullanıcıların erişmesini zorunlu kılar
[Authorize]
// Primary constructor ile randevu, evcil hayvan, hizmet ve veteriner servisleri enjekte edilir
public class RandevularController(
    // Randevu CRUD, çakışma, iptal ve IDOR kontrollerini yürüten servis
    IRandevuService randevuService,
    // Kullanıcının evcil hayvanlarını form açılır listesine doldurmak için kullanılan servis
    IEvcilHayvanService hayvanService,
    // Aktif hizmetleri form açılır listesine doldurmak için kullanılan servis
    IHizmetService hizmetService,
    // Aktif veteriner hekimleri form açılır listesine doldurmak için kullanılan servis
    IVeterinerService veterinerService) : Controller
{
    // Oturum açmış kullanıcının benzersiz kimliğini claim'lerden okuyan kısayol özellik
    private string CurrentUserId => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;
    // Kullanıcının Admin rolüne sahip olup olmadığını döndüren kısayol özellik
    private bool IsAdmin => User.IsInRole(Roles.Admin);
    // Kullanıcının Veteriner rolüne sahip olup olmadığını döndüren kısayol özellik
    private bool IsVeteriner => User.IsInRole(Roles.Veteriner);

    // Oturum açmış kullanıcının randevularını (Admin ise tüm randevuları) listeleyen aksiyon
    public async Task<IActionResult> Index()
    {
        // Servis katmanından kullanıcının görmeye yetkili olduğu randevuları çeker
        var liste = await randevuService.KullanicininRandevulariniGetirAsync(CurrentUserId, IsAdmin);
        // Randevu listesini Index.cshtml görünümüne gönderir
        return View(liste);
    }

    // Tek bir randevunun ayrıntılarını IDOR kontrolüyle gösteren aksiyon
    public async Task<IActionResult> Details(int id)
    {
        // İlgili randevuyu kullanıcının sahip/veteriner/admin yetkisini doğrulayarak getirir
        var result = await randevuService.IdIleGetirYetkiliAsync(id, CurrentUserId, IsAdmin, IsVeteriner);
        // Yetkisiz erişimse HTTP 403 Forbid, kayıt yoksa HTTP 404 NotFound döner
        if (!result.Succeeded)
        {
            // Durum kodu 403 ise Forbid(), aksi halde NotFound() sonucunu döndürür
            return result.StatusCode == 403 ? Forbid() : NotFound();
        }
        // Randevu detayını Details.cshtml görünümüne gönderir
        return View(result.Data);
    }

    // HTTP GET ile yeni randevu alma formunu açar
    [HttpGet]
    // İsteğe bağlı hayvanId ve hizmetId ön-seçimleriyle randevu oluşturma formunu hazırlayan aksiyon
    public async Task<IActionResult> Create(int? hayvanId = null, int? hizmetId = null)
    {
        // Ön-seçili hayvan ve hizmet bilgileriyle yeni bir RandevuFormViewModel oluşturur
        var vm = new RandevuFormViewModel
        {
            // Parametre varsa ilgili hayvan ID'sini, yoksa 0 değerini atar
            EvcilHayvanId = hayvanId ?? 0,
            // Parametre varsa ilgili hizmet ID'sini, yoksa 0 değerini atar
            HizmetId = hizmetId ?? 0
        };
        // Formdaki hayvan, hizmet ve veteriner açılır listelerini (SelectList) doldurur
        await PopulateSelectListsAsync(vm);
        // Hazırlanan ViewModel ile Create.cshtml görünümünü döndürür
        return View(vm);
    }

    /// <summary>
    /// Formdan gelen Tarih + Saat bilgisini birleştirip ortak RandevuOlusturAsync metoduna iletir.
    /// Çakışma veya mesai dışı saat hatası dönerse kullanıcıya ModelState üzerinden net mesaj gösterilir.
    /// </summary>
    // HTTP POST ile gönderilen yeni randevu formunu işler
    [HttpPost]
    // CSRF saldırılarına karşı anti-forgery token doğrulaması uygular
    [ValidateAntiForgeryToken]
    // Yeni randevu kaydını oluşturan aksiyon metodu
    public async Task<IActionResult> Create(RandevuFormViewModel model)
    {
        // Form üzerindeki tüm doğrulama özniteliklerinin geçerli olup olmadığını kontrol eder
        if (!ModelState.IsValid)
        {
            // Form yeniden gösterileceği için tüm SelectList'leri tekrar doldurur
            await PopulateSelectListsAsync(model);
            // Doğrulama hatalarıyla birlikte oluşturma formunu geri döndürür
            return View(model);
        }

        // Formdan metin olarak gelen saat bilgisini TimeOnly tipine güvenli şekilde dönüştürür
        if (!TimeOnly.TryParse(model.Saat, out var saat))
        {
            // Geçersiz saat formatı girildiyse doğrudan Saat alanına doğrulama hatası ekler
            ModelState.AddModelError(nameof(model.Saat), "Geçerli bir saat giriniz (ör. 10:30).");
            // Açılır listeleri yeniden doldurur
            await PopulateSelectListsAsync(model);
            // Hata mesajıyla formu geri döndürür
            return View(model);
        }

        // Ayrı girilen tarih (DateOnly) ve saat (TimeOnly) değerlerini tek bir DateTime değerinde birleştirir
        var baslangic = model.Tarih.ToDateTime(saat);
        // Ortak randevu servisini çağırarak sahiplik, mesai, müsaitlik ve çakışma kontrolleriyle randevu oluşturur
        var result = await randevuService.RandevuOlusturAsync(new RandevuOlusturDto
        {
            // Seçilen evcil hayvanın ID'si
            EvcilHayvanId = model.EvcilHayvanId,
            // Seçilen hizmetin ID'si
            HizmetId = model.HizmetId,
            // Seçilen veteriner hekimin ID'si
            VeterinerId = model.VeterinerId,
            // Birleştirilmiş randevu başlangıç tarih ve saati
            BaslangicZamani = baslangic,
            // İsteğe bağlı hayvan sahibi notu
            SahipNotu = model.SahipNotu
        }, CurrentUserId, IsAdmin);

        // Servis katmanında bir yetki veya iş kuralı (çakışma, mesai dışı vb.) hatası oluştuysa ele alır
        if (!result.Succeeded)
        {
            // Başkasının hayvanı adına randevu alınmaya çalışıldıysa HTTP 403 Forbid döner
            if (result.StatusCode == 403) return Forbid();
            // Çakışma veya kural ihlali mesajını ModelState özetine ekler
            ModelState.AddModelError(string.Empty, result.ErrorMessage!);
            // Dropdown listelerini yeniden doldurur
            await PopulateSelectListsAsync(model);
            // Hata mesajıyla birlikte formu tekrar ekrana gösterir
            return View(model);
        }

        // Randevunun 'Bekliyor' durumunda oluşturulduğunu bildiren mesajı TempData'ya ekler
        TempData["Success"] = "Randevunuz 'Bekliyor' durumunda oluşturuldu. Veteriner veya klinik onayı sonrası kesinleşecektir.";
        // Oluşturulan randevunun detay sayfasına yönlendirir
        return RedirectToAction(nameof(Details), new { id = result.Data!.Id });
    }

    // HTTP GET ile mevcut randevuyu düzenleme formunu açar
    [HttpGet]
    // Belirtilen ID'deki randevuyu düzenlemek üzere forma yükleyen aksiyon
    public async Task<IActionResult> Edit(int id)
    {
        // Randevuyu IDOR kontrolüyle servis katmanından getirir
        var result = await randevuService.IdIleGetirYetkiliAsync(id, CurrentUserId, IsAdmin, IsVeteriner);
        // Başarısızsa durum koduna göre HTTP 403 Forbid veya HTTP 404 NotFound döner
        if (!result.Succeeded)
        {
            // Yetkisiz erişimde Forbid (403), kayıt yoksa NotFound (404) döndürür
            return result.StatusCode == 403 ? Forbid() : NotFound();
        }

        // Dönen randevu DTO'sunu kısa değişkene alır
        var r = result.Data!;
        // Admin dışındaki kullanıcılar yalnızca kendi hayvanına ait randevuyu düzenleyebilir (veteriner düzenleyemez)
        if (!IsAdmin && r.HayvanSahibiId != CurrentUserId)
        {
            // Hayvan sahibi olmayan kullanıcıya HTTP 403 Forbid döner
            return Forbid();
        }

        // Randevunun mevcut bilgilerini düzenleme formu ViewModel'ine aktarır
        var vm = new RandevuFormViewModel
        {
            // Güncellenecek randevunun kimliği
            Id = r.Id,
            // Randevunun bağlı olduğu evcil hayvanın kimliği
            EvcilHayvanId = r.EvcilHayvanId,
            // Mevcut hizmet kimliği
            HizmetId = r.HizmetId,
            // Mevcut veteriner hekim kimliği
            VeterinerId = r.VeterinerId,
            // Başlangıç zamanından yalnızca tarih kısmını ayırır
            Tarih = DateOnly.FromDateTime(r.BaslangicZamani),
            // Başlangıç zamanından "HH:mm" biçiminde saat metnini oluşturur
            Saat = r.BaslangicZamani.ToString("HH:mm"),
            // Mevcut sahip notunu aktarır
            SahipNotu = r.SahipNotu
        };

        // Düzenleme formundaki tüm açılır listeleri (SelectList) doldurur
        await PopulateSelectListsAsync(vm);
        // Hazırlanan ViewModel ile Edit.cshtml görünümünü döndürür
        return View(vm);
    }

    // HTTP POST ile gönderilen randevu güncelleme formunu işler
    [HttpPost]
    // CSRF saldırılarına karşı anti-forgery token doğrulaması uygular
    [ValidateAntiForgeryToken]
    // Mevcut randevunun tarih, saat, hizmet, hekim veya not bilgilerini güncelleyen aksiyon
    public async Task<IActionResult> Edit(int id, RandevuFormViewModel model)
    {
        // URL'deki id ile form gövdesindeki model.Id eşleşmiyorsa HTTP 400 Bad Request döner
        if (id != model.Id) return BadRequest();

        // Form doğrulama kuralları geçersizse SelectList'leri yenileyip formu geri döndürür
        if (!ModelState.IsValid)
        {
            // Açılır listeleri yeniden doldurur
            await PopulateSelectListsAsync(model);
            // Doğrulama hatalarıyla formu geri gösterir
            return View(model);
        }

        // Metin biçimindeki saat girdisini TimeOnly türüne dönüştürür
        if (!TimeOnly.TryParse(model.Saat, out var saat))
        {
            // Geçersiz saat formatı için Saat alanına doğrulama hatası ekler
            ModelState.AddModelError(nameof(model.Saat), "Geçerli bir saat giriniz.");
            // Açılır listeleri yeniden doldurur
            await PopulateSelectListsAsync(model);
            // Formu hata mesajıyla geri döndürür
            return View(model);
        }

        // Servis katmanında IDOR, durum, müsaitlik ve çakışma kontrolleriyle randevuyu günceller
        var result = await randevuService.RandevuGuncelleAsync(new RandevuGuncelleDto
        {
            // Güncellenecek randevu ID'si
            Id = model.Id,
            // Güncellenen hizmet ID'si
            HizmetId = model.HizmetId,
            // Güncellenen veteriner ID'si
            VeterinerId = model.VeterinerId,
            // Birleştirilen yeni başlangıç tarih ve saati
            BaslangicZamani = model.Tarih.ToDateTime(saat),
            // Güncellenen hayvan sahibi notu
            SahipNotu = model.SahipNotu
        }, CurrentUserId, IsAdmin);

        // Güncelleme başarısız olduysa durum koduna göre uygun yanıtı döner
        if (!result.Succeeded)
        {
            // Yetkisiz erişimde HTTP 403 Forbid döner
            if (result.StatusCode == 403) return Forbid();
            // Kayıt bulunamadıysa HTTP 404 Not Found döner
            if (result.StatusCode == 404) return NotFound();
            // Çakışma veya iş kuralı hatasını ModelState'e ekler
            ModelState.AddModelError(string.Empty, result.ErrorMessage!);
            // Dropdown listelerini yeniden doldurur
            await PopulateSelectListsAsync(model);
            // Düzenleme görünümünü hata mesajıyla geri gösterir
            return View(model);
        }

        // Başarılı güncelleme bildirimini TempData'ya yazar
        TempData["Success"] = "Randevu güncellendi.";
        // Güncellenen randevunun detay ekranına yönlendirir
        return RedirectToAction(nameof(Details), new { id = model.Id });
    }

    // Randevu iptali durum değiştirdiği için yalnızca HTTP POST ile çağrılabilir
    [HttpPost]
    // CSRF saldırılarına karşı anti-forgery token doğrulaması uygular
    [ValidateAntiForgeryToken]
    // Kullanıcının mevcut randevusunu iptal durumuna geçiren aksiyon metodu
    public async Task<IActionResult> IptalEt(int id)
    {
        // Servis katmanında sahiplik ve durum kontrolleriyle randevuyu iptal eder
        var result = await randevuService.RandevuIptalEtAsync(id, CurrentUserId, IsAdmin);
        // İptal işlemi başarısız olduysa yetki veya iş kuralı hatasını işler
        if (!result.Succeeded)
        {
            // Başkasının randevusunu iptal etme girişiminde HTTP 403 Forbid döner
            if (result.StatusCode == 403) return Forbid();
            // İş kuralı hatasını (ör. zaten tamamlanmış randevu) TempData["Error"] içine yazar
            TempData["Error"] = result.ErrorMessage;
        }
        else
        {
            // Başarılı iptal bildirimini TempData["Success"] içine yazar
            TempData["Success"] = "Randevu iptal edildi.";
        }
        // Randevular listesine yönlendirir
        return RedirectToAction(nameof(Index));
    }

    // HTTP GET ile randevu silme onay sayfasını açar
    [HttpGet]
    // Silinecek randevunun bilgilerini onay ekranında gösteren aksiyon
    public async Task<IActionResult> Delete(int id)
    {
        // Randevuyu IDOR kontrolüyle servis katmanından getirir
        var result = await randevuService.IdIleGetirYetkiliAsync(id, CurrentUserId, IsAdmin, IsVeteriner);
        // Yetkisizse HTTP 403 Forbid, kayıt yoksa HTTP 404 NotFound döner
        if (!result.Succeeded)
        {
            // Servis durum koduna göre 403 Forbid veya 404 NotFound sonucu döndürür
            return result.StatusCode == 403 ? Forbid() : NotFound();
        }
        // Admin değilse yalnızca randevunun hayvan sahibi silme onay sayfasını görebilir
        if (!IsAdmin && result.Data!.HayvanSahibiId != CurrentUserId)
        {
            // Sahiplik eşleşmediğinden HTTP 403 Forbid döner
            return Forbid();
        }
        // Silme onay görünümüne (Delete.cshtml) randevu verisini gönderir
        return View(result.Data);
    }

    // Silme onay formunun POST isteğini "Delete" aksiyon adıyla eşler
    [HttpPost, ActionName("Delete")]
    // CSRF saldırılarına karşı anti-forgery token doğrulaması uygular
    [ValidateAntiForgeryToken]
    // Onaylanmış randevu kaydını veritabanından silen aksiyon metodu
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        // Servis katmanında IDOR kontrolü yaparak randevu kaydını siler
        var result = await randevuService.RandevuSilAsync(id, CurrentUserId, IsAdmin);
        // Silme başarısızsa yetki veya iş kuralı hatasını bildirir
        if (!result.Succeeded)
        {
            // Yetkisiz silme girişiminde HTTP 403 Forbid döner
            if (result.StatusCode == 403) return Forbid();
            // Diğer hata mesajlarını TempData["Error"] içine yazar
            TempData["Error"] = result.ErrorMessage;
        }
        else
        {
            // Başarılı silme bildirimini TempData["Success"] içine yazar
            TempData["Success"] = "Randevu kaydı silindi.";
        }
        // Randevular listesine geri yönlendirir
        return RedirectToAction(nameof(Index));
    }

    /// <summary>Randevu formundaki açılır listeleri (Hayvanlarım, Aktif Hizmetler, Aktif Hekimler) doldurur.</summary>
    // Create ve Edit formlarında kullanılan SelectList koleksiyonlarını oluşturan yardımcı metot
    private async Task PopulateSelectListsAsync(RandevuFormViewModel vm)
    {
        // Kullanıcının kendi evcil hayvanlarını (Admin ise tümünü) getirir
        var hayvanlar = await hayvanService.KullanicininHayvanlariniGetirAsync(CurrentUserId, IsAdmin);
        // Yalnızca aktif klinik hizmetlerini getirir
        var hizmetler = await hizmetService.TumHizmetleriGetirAsync(sadeceAktif: true);
        // Yalnızca aktif veteriner hekimleri getirir
        var veterinerler = await veterinerService.TumVeterinerleriGetirAsync(sadeceAktif: true);

        // Evcil hayvan açılır listesini Value="Id", Text="Ad" ve seçili değerle oluşturur
        vm.EvcilHayvanlar = new SelectList(hayvanlar, "Id", "Ad", vm.EvcilHayvanId);
        // Hizmet açılır listesini süre, ücret ve klinik adını içeren açıklayıcı etiketle oluşturur
        vm.Hizmetler = new SelectList(
            hizmetler.Select(h => new { h.Id, Label = $"{h.Ad} ({h.SureDakika} dk - {h.Ucret:N0} ₺) - {h.Klinik?.Ad}" }),
            "Id", "Label", vm.HizmetId);
        // Veteriner açılır listesini ünvan, ad soyad ve uzmanlık alanını içeren etiketle oluşturur
        vm.Veterinerler = new SelectList(
            veterinerler.Select(v => new { v.Id, Label = $"{v.Unvan} {v.AdSoyad} ({v.UzmanlikAlani})" }),
            "Id", "Label", vm.VeterinerId);
    }
}