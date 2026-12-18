// Rol bazlı yetkilendirme ([Authorize]) özniteliği için ad alanı
using Microsoft.AspNetCore.Authorization;
// Identity kullanıcı ve rol yönetimi (UserManager) için ad alanı
using Microsoft.AspNetCore.Identity;
// MVC Controller taban sınıfı, [Area] ve HTTP/CSRF öznitelikleri için ad alanı
using Microsoft.AspNetCore.Mvc;
// Klinik ve kullanıcı açılır listeleri için SelectList sınıfını barındıran ad alanı
using Microsoft.AspNetCore.Mvc.Rendering;
// Veteriner, VeterinerMusaitlik ve ApplicationUser model sınıfları için ad alanı
using VeterinerKlinik.Models;
// Rol sabitleri (Roles.Admin, Roles.Veteriner) için güvenlik ad alanı
using VeterinerKlinik.Security;
// Veteriner, klinik ve hizmet servis arayüzleri için ad alanı
using VeterinerKlinik.Services.Interfaces;
// Veteriner ve müsaitlik form görünüm modelleri (ViewModel) için ad alanı
using VeterinerKlinik.ViewModels;

// Admin alanındaki denetleyicilerin bulunduğu ad alanı
namespace VeterinerKlinik.Areas.Admin.Controllers;

/// <summary>
/// Admin panelinde Veteriner hekimlerin tam CRUD, hizmet eşleştirme (N-N) ve
/// haftalık müsaitlik saatleri yönetimi aksiyonlarını barındırır.
/// </summary>
// Bu denetleyiciyi "Admin" MVC alanına (/Admin/Veterinerler) bağlar
[Area("Admin")]
// Yalnızca Admin rolündeki kullanıcıların veteriner hekim ve müsaitlik yönetimi yapmasını zorunlu kılar
[Authorize(Roles = Roles.Admin)]
// Primary constructor ile veteriner, klinik, hizmet servisleri ve UserManager enjekte edilir
public class VeterinerlerController(
    // Veteriner CRUD, N-N hizmet eşleme ve müsaitlik yönetimi servisi
    IVeterinerService veterinerService,
    // Klinik açılır listesini doldurmak için kullanılan servis
    IKlinikService klinikService,
    // Hekimin verebileceği hizmetlerin çoklu seçim listesini doldurmak için kullanılan servis
    IHizmetService hizmetService,
    // Hekim profiline bağlanan Identity kullanıcılarını sorgulamak ve rol atamak için UserManager
    UserManager<ApplicationUser> userManager) : Controller
{
    // Sistemdeki tüm veteriner hekimleri (aktif/pasif) listeleyip Index görünümüne gönderen aksiyon
    public async Task<IActionResult> Index() => View(await veterinerService.TumVeterinerleriGetirAsync());

    // Belirtilen ID'deki veteriner hekimin profil, hizmet ve müsaitlik detaylarını gösteren aksiyon
    public async Task<IActionResult> Details(int id)
    {
        // Veteriner kaydını ilişkili verileriyle servis katmanından getirir
        var vet = await veterinerService.IdIleGetirAsync(id);
        // Veteriner bulunamazsa HTTP 404 NotFound, bulunursa Details görünümünü döndürür
        return vet is null ? NotFound() : View(vet);
    }

    // HTTP GET ile yeni veteriner hekim ekleme formunu açar
    [HttpGet]
    // Boş VeterinerFormViewModel ve açılır/seçim listeleriyle oluşturma formunu hazırlayan aksiyon
    public async Task<IActionResult> Create()
    {
        // Yeni boş bir form ViewModel'i oluşturur
        var vm = new VeterinerFormViewModel();
        // Formdaki klinikler, tüm hizmetler ve Veteriner rolündeki kullanıcı listelerini doldurur
        await PopulateFormAsync(vm);
        // Hazırlanan ViewModel ile Create.cshtml görünümünü döndürür
        return View(vm);
    }

    // HTTP POST ile gönderilen yeni veteriner hekim ekleme formunu işler
    [HttpPost]
    // CSRF saldırılarına karşı anti-forgery token doğrulaması uygular
    [ValidateAntiForgeryToken]
    // Yeni veteriner hekimi ve seçili hizmet eşleştirmelerini (N-N) kaydeden aksiyon metodu
    public async Task<IActionResult> Create(VeterinerFormViewModel model)
    {
        // Form üzerindeki doğrulama özniteliklerinin geçerli olup olmadığını denetler
        if (!ModelState.IsValid)
        {
            // Hata nedeniyle form tekrar gösterileceğinden tüm seçim listelerini yeniden doldurur
            await PopulateFormAsync(model);
            // Doğrulama hatalarıyla formu geri gösterir
            return View(model);
        }

        // Form girdilerinden veritabanına kaydedilecek Veteriner varlığını oluşturur
        var entity = new Veteriner
        {
            // Hekimin bağlı olduğu klinik ID'si
            KlinikId = model.KlinikId,
            // Opsiyonel olarak bağlanan Identity kullanıcı kimliği (boşsa null atanır)
            UserId = string.IsNullOrWhiteSpace(model.UserId) ? null : model.UserId,
            // Ad soyad bilgisinin baş/son boşluklarını temizleyerek atar
            AdSoyad = model.AdSoyad.Trim(),
            // Ünvan bilgisinin (Vet. Hek. vb.) boşluklarını temizleyerek atar
            Unvan = model.Unvan.Trim(),
            // Uzmanlık alanının boşluklarını temizleyerek atar
            UzmanlikAlani = model.UzmanlikAlani.Trim(),
            // İsteğe bağlı biyografinin baş/son boşluklarını temizleyerek atar
            Biyografi = model.Biyografi?.Trim(),
            // Hekimin sistemde aktif olup olmadığını atar
            AktifMi = model.AktifMi
        };

        // Servis katmanında hekimi ve seçili hizmet ID'leriyle N-N VeterinerHizmet ilişkilerini oluşturur
        var result = await veterinerService.OlusturAsync(entity, model.SeciliHizmetIds);
        // Servis iş kuralı hatası döndüyse ModelState'e ekleyip formu yeniden gösterir
        if (!result.Succeeded)
        {
            // Hata mesajını doğrulama özetine ekler
            ModelState.AddModelError(string.Empty, result.ErrorMessage!);
            // Seçim listelerini yeniden doldurur
            await PopulateFormAsync(model);
            // Hata mesajıyla birlikte oluşturma görünümünü döndürür
            return View(model);
        }

        // Bağlanan sistem kullanıcısında Veteriner rolü yoksa otomatik olarak eklenir
        // Profil bir kullanıcı hesabıyla eşleştirildiyse rol tutarlılığını garanti eder
        if (!string.IsNullOrWhiteSpace(entity.UserId))
        {
            // İlgili Identity kullanıcısını kimliğine göre bulur
            var user = await userManager.FindByIdAsync(entity.UserId);
            // Kullanıcı mevcutsa ve henüz Veteriner rolüne sahip değilse rolü ekler
            if (user is not null && !await userManager.IsInRoleAsync(user, Roles.Veteriner))
            {
                // Kullanıcıya Roles.Veteriner rolünü veritabanında atar
                await userManager.AddToRoleAsync(user, Roles.Veteriner);
            }
        }

        // Başarılı kayıt mesajını ve sıradaki adım bilgisini TempData'ya yazar
        TempData["Success"] = $"'{entity.Unvan} {entity.AdSoyad}' eklendi. Şimdi haftalık müsaitlik saatlerini tanımlayabilirsiniz.";
        // Yeni oluşturulan hekimin haftalık müsaitlik yönetim ekranına yönlendirir
        return RedirectToAction(nameof(Musaitlikler), new { id = result.Data!.Id });
    }

    // HTTP GET ile mevcut veteriner hekimi düzenleme formunu açar
    [HttpGet]
    // Düzenlenecek hekimin bilgilerini ve mevcut N-N hizmet seçimlerini forma yükleyen aksiyon
    public async Task<IActionResult> Edit(int id)
    {
        // Veteriner hekimi ilişkili hizmet kayıtlarıyla getirir
        var vet = await veterinerService.IdIleGetirAsync(id);
        // Veteriner bulunamazsa HTTP 404 NotFound döner
        if (vet is null) return NotFound();

        // Varlıktaki mevcut değerleri düzenleme formu ViewModel'ine aktarır
        var vm = new VeterinerFormViewModel
        {
            // Güncellenecek veteriner ID'si
            Id = vet.Id,
            // Mevcut klinik ID'si
            KlinikId = vet.KlinikId,
            // Varsa bağlı kullanıcı hesabının ID'si
            UserId = vet.UserId,
            // Mevcut ad soyad
            AdSoyad = vet.AdSoyad,
            // Mevcut ünvan
            Unvan = vet.Unvan,
            // Mevcut uzmanlık alanı
            UzmanlikAlani = vet.UzmanlikAlani,
            // Mevcut biyografi metni
            Biyografi = vet.Biyografi,
            // Mevcut aktiflik durumu
            AktifMi = vet.AktifMi,
            // N-N ara tablodaki mevcut hizmet ID'lerini checkbox ön-seçimi için listeye dönüştürür
            SeciliHizmetIds = vet.VeterinerHizmetler.Select(vh => vh.HizmetId).ToList()
        };

        // Formdaki SelectList ve hizmet koleksiyonlarını doldurur
        await PopulateFormAsync(vm);
        // Dolu ViewModel ile Edit.cshtml görünümünü döndürür
        return View(vm);
    }

    // HTTP POST ile gönderilen veteriner hekim güncelleme formunu işler
    [HttpPost]
    // CSRF saldırılarına karşı anti-forgery token doğrulaması uygular
    [ValidateAntiForgeryToken]
    // Mevcut veteriner hekimi ve N-N hizmet eşleştirmelerini güncelleyen aksiyon metodu
    public async Task<IActionResult> Edit(int id, VeterinerFormViewModel model)
    {
        // Route üzerindeki id ile form gövdesindeki model.Id uyuşmuyorsa HTTP 400 BadRequest döner
        if (id != model.Id) return BadRequest();

        // Form doğrulaması geçersizse seçim listelerini yeniden doldurup formu geri gösterir
        if (!ModelState.IsValid)
        {
            // Formdaki listeleri yeniden doldurur
            await PopulateFormAsync(model);
            // Doğrulama hatalarıyla formu döndürür
            return View(model);
        }

        // Güncellenmiş form alanlarından Veteriner varlığını hazırlar
        var entity = new Veteriner
        {
            // Güncellenecek veteriner kimliği
            Id = model.Id,
            // Güncellenen klinik kimliği
            KlinikId = model.KlinikId,
            // Bağlanan kullanıcı kimliği (boşsa null olarak temizlenir)
            UserId = string.IsNullOrWhiteSpace(model.UserId) ? null : model.UserId,
            // Temizlenmiş ad soyad
            AdSoyad = model.AdSoyad.Trim(),
            // Temizlenmiş ünvan
            Unvan = model.Unvan.Trim(),
            // Temizlenmiş uzmanlık alanı
            UzmanlikAlani = model.UzmanlikAlani.Trim(),
            // Temizlenmiş biyografi
            Biyografi = model.Biyografi?.Trim(),
            // Güncellenen aktiflik durumu
            AktifMi = model.AktifMi
        };

        // Servis üzerinden hekim bilgilerini ve N-N hizmet eşleştirmelerini günceller
        var result = await veterinerService.GuncelleAsync(entity, model.SeciliHizmetIds);
        // Güncelleme başarısızsa hata mesajını ModelState'e ekleyip formu geri gösterir
        if (!result.Succeeded)
        {
            // Hata mesajını doğrulama özetine ekler
            ModelState.AddModelError(string.Empty, result.ErrorMessage!);
            // Seçim listelerini yeniden doldurur
            await PopulateFormAsync(model);
            // Düzenleme görünümünü hata mesajıyla döndürür
            return View(model);
        }

        // Güncelleme sırasında bir kullanıcı hesabı bağlandıysa Veteriner rolüne sahip olduğundan emin olur
        if (!string.IsNullOrWhiteSpace(entity.UserId))
        {
            // Bağlanan Identity kullanıcısını veritabanından bulur
            var user = await userManager.FindByIdAsync(entity.UserId);
            // Kullanıcı varsa ve Veteriner rolü eksikse rolü otomatik ekler
            if (user is not null && !await userManager.IsInRoleAsync(user, Roles.Veteriner))
            {
                // Kullanıcıya Roles.Veteriner rolünü atar
                await userManager.AddToRoleAsync(user, Roles.Veteriner);
            }
        }

        // Başarılı güncelleme mesajını TempData["Success"] içine yazar
        TempData["Success"] = "Veteriner hekim bilgileri güncellendi.";
        // Veteriner hekimler listesine yönlendirir
        return RedirectToAction(nameof(Index));
    }

    // HTTP GET ile veteriner hekim silme onay sayfasını açar
    [HttpGet]
    // Silinecek veteriner hekimin bilgilerini onay ekranında gösteren aksiyon
    public async Task<IActionResult> Delete(int id)
    {
        // Veteriner hekimi ID değerine göre getirir
        var vet = await veterinerService.IdIleGetirAsync(id);
        // Hekim bulunamazsa HTTP 404 NotFound, bulunursa Delete onay görünümünü döndürür
        return vet is null ? NotFound() : View(vet);
    }

    // Silme onay formunun HTTP POST isteğini "Delete" aksiyon adıyla eşler
    [HttpPost, ActionName("Delete")]
    // CSRF saldırılarına karşı anti-forgery token doğrulaması uygular
    [ValidateAntiForgeryToken]
    // Onaylanmış veteriner hekim kaydını veritabanından silen aksiyon metodu
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        // Servis üzerinden hekimin silinmesini (bağlı randevu kontrolüyle) yürütür
        var result = await veterinerService.SilAsync(id);
        // Silme başarısızsa hata mesajını TempData["Error"] içine yazar
        if (!result.Succeeded)
        {
            // Hata mesajını bir sonraki sayfada göstermek üzere TempData'ya aktarır
            TempData["Error"] = result.ErrorMessage;
            // Veterinerler listesine geri yönlendirir
            return RedirectToAction(nameof(Index));
        }

        // Başarılı silme bildirimini TempData["Success"] içine kaydeder
        TempData["Success"] = "Veteriner hekim silindi.";
        // Veterinerler listesine yönlendirir
        return RedirectToAction(nameof(Index));
    }

    /// <summary>Seçilen veteriner hekimin haftalık çalışma gün ve saatlerini listeler.</summary>
    // HTTP GET ile hekimin haftalık müsaitlik takvimi yönetim sayfasını açar
    [HttpGet]
    // Belirtilen veteriner hekimin mevcut müsaitlik bloklarını listeleyen aksiyon
    public async Task<IActionResult> Musaitlikler(int id)
    {
        // İlgili veteriner hekimi servis katmanından getirir
        var vet = await veterinerService.IdIleGetirAsync(id);
        // Hekim bulunamazsa HTTP 404 NotFound döner
        if (vet is null) return NotFound();

        // Müsaitlik yönetim sayfası için hekim bilgisini ve mevcut saat bloklarını ViewModel'e doldurur
        var vm = new VeterinerMusaitlikViewModel
        {
            // Başlıkta göstermek için veteriner varlığı
            Veteriner = vet,
            // Yeni müsaitlik ekleme formundaki gizli veteriner kimliği
            VeterinerId = vet.Id,
            // Hekimin kayıtlı tüm haftalık müsaitlik saat blokları
            Musaitlikler = await veterinerService.MusaitlikleriGetirAsync(id)
        };
        // Hazırlanan ViewModel ile Musaitlikler.cshtml görünümünü döndürür
        return View(vm);
    }

    /// <summary>Hekime yeni bir gün/saat müsaitlik bloğu ekler (klinik saati ve çakışma servisçe doğrulanır).</summary>
    // Yeni müsaitlik bloğu ekleme işlemi veri oluşturduğu için yalnızca HTTP POST ile çalışır
    [HttpPost]
    // CSRF saldırılarına karşı anti-forgery token doğrulaması uygular
    [ValidateAntiForgeryToken]
    // Hekime yeni bir haftalık çalışma günü ve saat aralığı ekleyen aksiyon metodu
    public async Task<IActionResult> MusaitlikEkle(VeterinerMusaitlikViewModel model)
    {
        // Servis katmanında klinik mesai sınırları ve çakışma kontrolleriyle yeni müsaitlik kaydını ekler
        var result = await veterinerService.MusaitlikEkleAsync(new VeterinerMusaitlik
        {
            // Müsaitliğin ekleneceği veteriner kimliği
            VeterinerId = model.VeterinerId,
            // Haftanın günü (DayOfWeek)
            Gun = model.Gun,
            // Mesai başlangıç saati
            BaslangicSaati = model.BaslangicSaati,
            // Mesai bitiş saati
            BitisSaati = model.BitisSaati,
            // Yeni eklenen müsaitlik bloğunu varsayılan olarak aktif işaretler
            AktifMi = true
        });

        // Servis katmanında kural ihlali (ör. bitiş <= başlangıç, çakışma, klinik saati dışı) varsa hatayı bildirir
        if (!result.Succeeded)
        {
            // Hata mesajını TempData["Error"] içine yazar
            TempData["Error"] = result.ErrorMessage;
        }
        else
        {
            // Başarılı ekleme bildirimini TempData["Success"] içine yazar
            TempData["Success"] = "Müsaitlik saat aralığı eklendi.";
        }

        // PRG deseniyle ilgili hekimin Musaitlikler sayfasına geri yönlendirir
        return RedirectToAction(nameof(Musaitlikler), new { id = model.VeterinerId });
    }

    // Mevcut müsaitlik bloğu silme işlemi durum değiştirdiği için yalnızca HTTP POST ile çalışır
    [HttpPost]
    // CSRF saldırılarına karşı anti-forgery token doğrulaması uygular
    [ValidateAntiForgeryToken]
    // Belirtilen müsaitlik kaydını hekimin programından silen aksiyon metodu
    public async Task<IActionResult> MusaitlikSil(int musaitlikId, int veterinerId)
    {
        // Servis üzerinden müsaitlik kaydını hekim ID doğrulamasıyla birlikte siler
        var result = await veterinerService.MusaitlikSilAsync(musaitlikId, veterinerId);
        // Silme başarısızsa hata mesajını TempData["Error"] içine yazar
        if (!result.Succeeded)
        {
            // Hata mesajını TempData'ya aktarır
            TempData["Error"] = result.ErrorMessage;
        }
        else
        {
            // Başarılı silme mesajını TempData["Success"] içine yazar
            TempData["Success"] = "Müsaitlik kaydı silindi.";
        }
        // PRG deseniyle aynı hekimin Musaitlikler ekranına yönlendirir
        return RedirectToAction(nameof(Musaitlikler), new { id = veterinerId });
    }

    // Create ve Edit formlarında kullanılan klinik, hizmet ve kullanıcı listelerini dolduran yardımcı metot
    private async Task PopulateFormAsync(VeterinerFormViewModel vm)
    {
        // Sistemdeki tüm klinikleri açılır liste için çeker
        var klinikler = await klinikService.TumKlinikleriGetirAsync();
        // Hekimle N-N eşleştirilebilecek tüm hizmetleri çeker
        var hizmetler = await hizmetService.TumHizmetleriGetirAsync();
        // Profile bağlanabilecek Veteriner rolündeki Identity kullanıcılarını getirir
        var vetUsers = await userManager.GetUsersInRoleAsync(Roles.Veteriner);

        // Klinik seçim listesini Value="Id", Text="Ad" ve seçili değerle oluşturur
        vm.Klinikler = new SelectList(klinikler, "Id", "Ad", vm.KlinikId);
        // Checkbox listesinde gösterilmek üzere tüm hizmetleri ViewModel'e atar
        vm.TumHizmetler = hizmetler;
        // Kullanıcı açılır listesini "AdSoyad (Email)" formatındaki etiketle oluşturur
        vm.Kullanicilar = new SelectList(
            vetUsers.Select(u => new { u.Id, Label = $"{u.AdSoyad} ({u.Email})" }),
            "Id", "Label", vm.UserId);
    }
}