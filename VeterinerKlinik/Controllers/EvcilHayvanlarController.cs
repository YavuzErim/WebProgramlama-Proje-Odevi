// Oturum açmış kullanıcının kimlik (ClaimTypes) bilgilerini okumak için ad alanı
using System.Security.Claims;
// Yetkilendirme ([Authorize]) özniteliği için ad alanı
using Microsoft.AspNetCore.Authorization;
// MVC Controller taban sınıfı ve HTTP/CSRF öznitelikleri için ad alanı
using Microsoft.AspNetCore.Mvc;
// EvcilHayvan varlık sınıfı için ad alanı
using VeterinerKlinik.Models;
// Rol sabitleri (Roles.Admin) için güvenlik ad alanı
using VeterinerKlinik.Security;
// Evcil hayvan iş mantığı servis arayüzü (IEvcilHayvanService) için ad alanı
using VeterinerKlinik.Services.Interfaces;
// Evcil hayvan form ViewModel'i için ad alanı
using VeterinerKlinik.ViewModels;

// Ana MVC denetleyicilerinin bulunduğu ad alanı
namespace VeterinerKlinik.Controllers;

/// <summary>
/// Üyelerin kendi evcil hayvanlarını yönettiği tam CRUD denetleyicisi.
/// Fotoğraf yükleme güvenliği (uzantı + 5 MB boyut sınırı + rastgele GUID dosya adı) ve
/// IDOR koruması (IEvcilHayvanService üzerinden) tüm aksiyonlarda uygulanır.
/// </summary>
// Bu controller'daki tüm aksiyonlar için kullanıcının oturum açmış olmasını zorunlu kılar
[Authorize]
// Primary constructor ile evcil hayvan servisini ve web kök dizinine (wwwroot) erişim için IWebHostEnvironment'ı enjekte eder
public class EvcilHayvanlarController(
    // Evcil hayvan CRUD ve sahiplik (IDOR) kontrollerini yürüten servis
    IEvcilHayvanService hayvanService,
    // Yüklenen fotoğrafları wwwroot dizinine kaydetmek için sunucu ortam bilgisi
    IWebHostEnvironment env) : Controller
{
    // Fotoğraf yüklemede izin verilen güvenli resim uzantılarının beyaz listesi (whitelist)
    private static readonly string[] AllowedExtensions = [".jpg", ".jpeg", ".png", ".webp", ".gif"];
    // Tek bir fotoğraf için izin verilen azami dosya boyutu: 5 MB (byte cinsinden)
    private const long MaxFileSizeBytes = 5 * 1024 * 1024; // 5 MB yükleme sınırı

    // Oturum açmış kullanıcının benzersiz kimliğini claim'lerden okuyan kısayol özellik
    private string CurrentUserId => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;
    // Oturum açmış kullanıcının Admin rolünde olup olmadığını dönen kısayol özellik
    private bool IsAdmin => User.IsInRole(Roles.Admin);

    // Kullanıcının kendi evcil hayvanlarını (Admin ise tüm hayvanları) listeleyen aksiyon
    public async Task<IActionResult> Index()
    {
        // Servis katmanından kullanıcıya yetkili evcil hayvan listesini çeker
        var liste = await hayvanService.KullanicininHayvanlariniGetirAsync(CurrentUserId, IsAdmin);
        // Hayvan listesini Index.cshtml görünümüne gönderir
        return View(liste);
    }

    /// <summary>
    /// IDOR korumalı detay sayfası: Başka üyenin hayvan ID'si girilirse 403 Forbid döner.
    /// </summary>
    // Belirli bir evcil hayvanın tüm bilgilerini ve ilişkili kayıtlarını gösteren aksiyon
    public async Task<IActionResult> Details(int id)
    {
        // Servis üzerinden sahiplik (IDOR) kontrolü yaparak ilgili evcil hayvanı getirir
        var result = await hayvanService.IdIleGetirYetkiliAsync(id, CurrentUserId, IsAdmin);
        // Başarısızsa durum koduna göre HTTP 403 Forbid veya HTTP 404 NotFound döner
        if (!result.Succeeded)
        {
            // Başkasının hayvanıysa Forbid (403), kayıt yoksa NotFound (404) döndürür
            return result.StatusCode == 403 ? Forbid() : NotFound();
        }
        // Yetkili kullanıcıya evcil hayvan detay görünümünü döndürür
        return View(result.Data);
    }

    // HTTP GET ile yeni evcil hayvan ekleme formunu açar
    [HttpGet]
    // Boş EvcilHayvanFormViewModel ile oluşturma sayfasını gösteren aksiyon
    public IActionResult Create()
    {
        // Yeni boş bir ViewModel ile Create.cshtml görünümünü döndürür
        return View(new EvcilHayvanFormViewModel());
    }

    // HTTP POST ile gönderilen yeni evcil hayvan formunu (ve varsa fotoğraf dosyasını) işler
    [HttpPost]
    // CSRF saldırılarına karşı formun anti-forgery token doğrulamasını uygular
    [ValidateAntiForgeryToken]
    // Yeni evcil hayvan kaydını oluşturan aksiyon metodu
    public async Task<IActionResult> Create(EvcilHayvanFormViewModel model)
    {
        // Form alanlarının doğrulama kurallarına (Required, Range vb.) uyup uymadığını kontrol eder
        if (!ModelState.IsValid)
        {
            // Doğrulama hatası varsa formu hatalarla birlikte geri gösterir
            return View(model);
        }

        // İsteğe bağlı fotoğraf yüklendiyse güvenli biçimde wwwroot/uploads/pets altına kaydet
        // Kaydedilecek fotoğrafın web göreceli yolunu tutacak değişken
        string? fotoYolu = null;
        // Kullanıcı bir fotoğraf dosyası seçtiyse ve dosya boş değilse yükleme işlemini başlatır
        if (model.FotografDosyasi is { Length: > 0 })
        {
            // Boyut, uzantı ve GUID isimlendirme kontrolleriyle fotoğrafı diske kaydeder
            var uploadResult = await SavePetPhotoAsync(model.FotografDosyasi);
            // Dosya boyutu veya uzantı kontrolü başarısız olduysa fotoğraf alanına özel hata ekler
            if (!uploadResult.Succeeded)
            {
                // Hata mesajını doğrudan FotografDosyasi form alanına bağlar
                ModelState.AddModelError(nameof(model.FotografDosyasi), uploadResult.Error!);
                // Hata mesajıyla birlikte oluşturma formunu yeniden gösterir
                return View(model);
            }
            // Yükleme başarılıysa üretilen göreceli URL yolunu değişkene atar
            fotoYolu = uploadResult.Path;
        }

        // Form girdilerinden veritabanına eklenecek EvcilHayvan varlığını oluşturur
        var entity = new EvcilHayvan
        {
            // Hayvan adının baş/son boşluklarını temizleyerek atar
            Ad = model.Ad.Trim(),
            // Hayvan türünün (Kedi, Köpek vb.) boşluklarını temizleyerek atar
            Tur = model.Tur.Trim(),
            // Hayvan ırkının boşluklarını temizleyerek atar
            Irk = model.Irk.Trim(),
            // Doğum tarihini atar
            DogumTarihi = model.DogumTarihi,
            // Kilogram cinsinden ağırlık bilgisini atar
            KiloKg = model.KiloKg,
            // Cinsiyet bilgisini atar
            Cinsiyet = model.Cinsiyet,
            // İsteğe bağlı notların baş/son boşluklarını temizleyerek atar
            Notlar = model.Notlar?.Trim(),
            // Yüklendiyse fotoğrafın sunucu üzerindeki web yolunu atar
            FotografYolu = fotoYolu
        };

        // Servis üzerinden hayvanı aktif kullanıcıya (SahipId = CurrentUserId) bağlayarak kaydeder
        var result = await hayvanService.OlusturAsync(entity, CurrentUserId);
        // Kayıt sırasında bir iş kuralı hatası oluştuysa ModelState'e ekleyip formu tekrar gösterir
        if (!result.Succeeded)
        {
            // Servisten dönen hata mesajını formun doğrulama özetine ekler
            ModelState.AddModelError(string.Empty, result.ErrorMessage!);
            // Formu hata mesajıyla birlikte yeniden döndürür
            return View(model);
        }

        // Başarılı kayıt mesajını tek seferlik gösterim için TempData'ya ekler
        TempData["Success"] = $"'{entity.Ad}' başarıyla kaydedildi.";
        // Evcil hayvanlar listesine yönlendirir
        return RedirectToAction(nameof(Index));
    }

    // HTTP GET ile mevcut evcil hayvanı düzenleme formunu açar
    [HttpGet]
    // Belirtilen ID'deki hayvanın mevcut bilgilerini düzenleme formuna dolduran aksiyon
    public async Task<IActionResult> Edit(int id)
    {
        // Hayvan kaydını IDOR kontrolüyle servis katmanından getirir
        var result = await hayvanService.IdIleGetirYetkiliAsync(id, CurrentUserId, IsAdmin);
        // Kayıt yoksa 404 NotFound, yetkisiz erişimse 403 Forbid döner
        if (!result.Succeeded)
        {
            // Durum koduna göre 403 Forbid veya 404 NotFound sonucu üretir
            return result.StatusCode == 403 ? Forbid() : NotFound();
        }

        // Bulunan evcil hayvan varlığını kısa değişkene alır
        var h = result.Data!;
        // Varlığın mevcut alanlarını düzenleme formu ViewModel'ine aktarır
        var vm = new EvcilHayvanFormViewModel
        {
            // Güncellenecek hayvanın kimliği
            Id = h.Id,
            // Mevcut hayvan adı
            Ad = h.Ad,
            // Mevcut hayvan türü
            Tur = h.Tur,
            // Mevcut hayvan ırkı
            Irk = h.Irk,
            // Mevcut doğum tarihi
            DogumTarihi = h.DogumTarihi,
            // Mevcut kilo bilgisi
            KiloKg = h.KiloKg,
            // Mevcut cinsiyet bilgisi
            Cinsiyet = h.Cinsiyet,
            // Mevcut notlar
            Notlar = h.Notlar,
            // Formda mevcut fotoğrafı önizlemek için kayıtlı fotoğraf yolu
            MevcutFotografYolu = h.FotografYolu
        };

        // Hazırlanan ViewModel ile Edit.cshtml görünümünü döndürür
        return View(vm);
    }

    // HTTP POST ile gönderilen evcil hayvan güncelleme formunu işler
    [HttpPost]
    // CSRF saldırılarına karşı anti-forgery token doğrulaması yapar
    [ValidateAntiForgeryToken]
    // Mevcut evcil hayvan kaydını ve isteğe bağlı yeni fotoğrafını güncelleyen aksiyon
    public async Task<IActionResult> Edit(int id, EvcilHayvanFormViewModel model)
    {
        // URL'deki id parametresi ile formdaki gizli model.Id uyuşmuyorsa HTTP 400 Bad Request döner
        if (id != model.Id) return BadRequest();

        // Model doğrulaması başarısızsa formu doğrulama hatalarıyla yeniden gösterir
        if (!ModelState.IsValid)
        {
            // Düzenleme görünümünü mevcut modelle geri döndürür
            return View(model);
        }

        // Yeni bir fotoğraf yüklendiyse yolunu tutacak değişken (yüklenmezse null kalır ve servis eski fotoğrafı korur)
        string? yeniFoto = null;
        // Kullanıcı yeni bir fotoğraf dosyası seçtiyse güvenlik kontrolleriyle diske kaydeder
        if (model.FotografDosyasi is { Length: > 0 })
        {
            // Dosya boyutu, uzantı beyaz listesi ve GUID isimlendirme kontrolünü çalıştırır
            var uploadResult = await SavePetPhotoAsync(model.FotografDosyasi);
            // Yükleme kontrolü başarısızsa hatayı FotografDosyasi alanına ekler
            if (!uploadResult.Succeeded)
            {
                // Fotoğraf yükleme hatasını ilgili form alanına bağlar
                ModelState.AddModelError(nameof(model.FotografDosyasi), uploadResult.Error!);
                // Hata mesajıyla düzenleme formunu geri gösterir
                return View(model);
            }
            // Yeni kaydedilen fotoğrafın göreceli URL yolunu atar
            yeniFoto = uploadResult.Path;
        }

        // Güncellenmiş form alanlarından EvcilHayvan varlığını oluşturur
        var entity = new EvcilHayvan
        {
            // Güncellenecek kaydın kimliği
            Id = model.Id,
            // Temizlenmiş hayvan adı
            Ad = model.Ad.Trim(),
            // Temizlenmiş hayvan türü
            Tur = model.Tur.Trim(),
            // Temizlenmiş hayvan ırkı
            Irk = model.Irk.Trim(),
            // Güncellenmiş doğum tarihi
            DogumTarihi = model.DogumTarihi,
            // Güncellenmiş kilo değeri
            KiloKg = model.KiloKg,
            // Güncellenmiş cinsiyet değeri
            Cinsiyet = model.Cinsiyet,
            // Temizlenmiş notlar
            Notlar = model.Notlar?.Trim(),
            // Varsa yeni fotoğrafın yolu (yoksa null gider)
            FotografYolu = yeniFoto
        };

        // Servis katmanında IDOR kontrolü ile güncelleme işlemini yürütür
        var result = await hayvanService.GuncelleAsync(entity, CurrentUserId, IsAdmin);
        // Güncelleme başarısızsa durum koduna göre 403/404 veya doğrulama hatası döner
        if (!result.Succeeded)
        {
            // Yetkisiz güncelleme girişiminde HTTP 403 Forbid döner
            if (result.StatusCode == 403) return Forbid();
            // Hayvan bulunamadıysa HTTP 404 Not Found döner
            if (result.StatusCode == 404) return NotFound();
            // Diğer iş kuralı hatalarını ModelState'e ekleyip formu yeniden gösterir
            ModelState.AddModelError(string.Empty, result.ErrorMessage!);
            // Düzenleme görünümünü geri döndürür
            return View(model);
        }

        // Başarılı güncelleme mesajını TempData'ya kaydeder
        TempData["Success"] = "Evcil hayvan bilgileri güncellendi.";
        // Güncellenen hayvanın detay sayfasına yönlendirir
        return RedirectToAction(nameof(Details), new { id = model.Id });
    }

    // HTTP GET ile evcil hayvan silme onay sayfasını açar
    [HttpGet]
    // Silinecek hayvanın bilgilerini onay ekranında gösteren aksiyon
    public async Task<IActionResult> Delete(int id)
    {
        // Hayvan kaydını IDOR kontrolüyle getirir
        var result = await hayvanService.IdIleGetirYetkiliAsync(id, CurrentUserId, IsAdmin);
        // Yetkisizse HTTP 403 Forbid, kayıt yoksa HTTP 404 NotFound döner
        if (!result.Succeeded)
        {
            // Servis durum koduna göre uygun hata sonucunu üretir
            return result.StatusCode == 403 ? Forbid() : NotFound();
        }
        // Onay görünümüne (Delete.cshtml) hayvan verisini gönderir
        return View(result.Data);
    }

    // Silme onay formunun HTTP POST isteğini "Delete" aksiyon adıyla eşler
    [HttpPost, ActionName("Delete")]
    // CSRF saldırılarına karşı anti-forgery token doğrulaması uygular
    [ValidateAntiForgeryToken]
    // Onaylanmış evcil hayvan kaydını veritabanından silen aksiyon metodu
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        // Servis katmanında sahiplik (IDOR) kontrolü yaparak hayvanı siler
        var result = await hayvanService.SilAsync(id, CurrentUserId, IsAdmin);
        // Silme işlemi başarısızsa durum koduna göre tepki verir
        if (!result.Succeeded)
        {
            // Yetkisiz silme girişiminde HTTP 403 Forbid döner
            if (result.StatusCode == 403) return Forbid();
            // Kayıt bulunamadıysa HTTP 404 Not Found döner
            if (result.StatusCode == 404) return NotFound();
            // Diğer hataları (ör. aktif randevu engeli) TempData["Error"] ile kullanıcıya iletir
            TempData["Error"] = result.ErrorMessage;
            // Hata mesajıyla liste ekranına yönlendirir
            return RedirectToAction(nameof(Index));
        }

        // Başarılı silme mesajını TempData'ya kaydeder
        TempData["Success"] = "Evcil hayvan kaydı silindi.";
        // Evcil hayvanlar listesine yönlendirir
        return RedirectToAction(nameof(Index));
    }

    /// <summary>
    /// Dosya boyutu ve uzantı beyaz listesi (whitelist) kontrolü yaparak fotoğrafı benzersiz GUID adıyla kaydeder.
    /// Path traversal ve kötü amaçlı dosya yükleme risklerini engeller.
    /// </summary>
    // Yüklenen fotoğrafı güvenlik denetimlerinden geçirip diske yazan özel yardımcı metot
    private async Task<(bool Succeeded, string? Path, string? Error)> SavePetPhotoAsync(IFormFile file)
    {
        // Dosya boyutunun belirlenen 5 MB üst sınırını aşıp aşmadığını kontrol eder (DoS/disk dolumu koruması)
        if (file.Length > MaxFileSizeBytes)
        {
            // Boyut aşıldıysa başarısız sonuç ve açıklayıcı hata mesajı döner
            return (false, null, "Fotoğraf boyutu en fazla 5 MB olabilir.");
        }

        // Yüklenen dosyanın uzantısını küçük harfe çevirerek güvenli şekilde ayıklar
        var ext = System.IO.Path.GetExtension(file.FileName).ToLowerInvariant();
        // Uzantının yalnızca izin verilen resim uzantıları beyaz listesinde olup olmadığını denetler
        if (!AllowedExtensions.Contains(ext))
        {
            // İzin verilmeyen uzantı (ör. .exe, .cshtml, .svg) yüklenmeye çalışıldıysa reddeder
            return (false, null, "Yalnızca .jpg, .jpeg, .png, .webp veya .gif dosyaları yüklenebilir.");
        }

        // Hedef yükleme klasör yolunu (wwwroot/uploads/pets) güvenli şekilde birleştirir
        var uploadsDir = System.IO.Path.Combine(env.WebRootPath, "uploads", "pets");
        // Hedef klasör henüz mevcut değilse otomatik olarak oluşturur
        Directory.CreateDirectory(uploadsDir);

        // Kullanıcıdan gelen dosya adını kullanmak yerine çakışmayı ve path traversal'ı önleyen rastgele GUID dosya adı üretir
        var fileName = $"{Guid.NewGuid():N}{ext}";
        // Klasör yolu ile benzersiz dosya adını birleştirerek tam disk yolunu oluşturur
        var fullPath = System.IO.Path.Combine(uploadsDir, fileName);

        // Hedef dosyayı oluşturmak için asenkron temizlenen bir FileStream açar
        await using var stream = new FileStream(fullPath, FileMode.Create);
        // Yüklenen form dosyasının içeriğini asenkron olarak diskteki dosyaya kopyalar
        await file.CopyToAsync(stream);

        // Başarılı yükleme durumunu ve tarayıcıdan erişilebilecek göreceli URL yolunu döner
        return (true, $"/uploads/pets/{fileName}", null);
    }
}