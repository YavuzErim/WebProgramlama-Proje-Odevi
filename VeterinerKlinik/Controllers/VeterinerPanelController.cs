// Oturum açmış kullanıcının kimlik (ClaimTypes) bilgilerini okumak için ad alanı
using System.Security.Claims;
// Rol bazlı yetkilendirme ([Authorize]) özniteliği için ad alanı
using Microsoft.AspNetCore.Authorization;
// MVC Controller taban sınıfı ve HTTP/CSRF öznitelikleri için ad alanı
using Microsoft.AspNetCore.Mvc;
// RandevuDurumu enum'ı ve model sınıfları için ad alanı
using VeterinerKlinik.Models;
// Rol sabitleri (Roles.Veteriner, Roles.Admin) için güvenlik ad alanı
using VeterinerKlinik.Security;
// Randevu, veteriner ve aşı servis arayüzlerine erişmek için ad alanı
using VeterinerKlinik.Services.Interfaces;

// Ana MVC denetleyicilerinin bulunduğu ad alanı
namespace VeterinerKlinik.Controllers;

/// <summary>
/// Veteriner hekimlerin yalnızca kendilerine atanan randevuları görebildiği,
/// onaylayıp/reddedebildiği ve muayene notu girebildiği çalışma paneli denetleyicisi.
/// </summary>
// Bu panele yalnızca Veteriner veya Admin rolüne sahip kullanıcıların erişmesine izin verir
[Authorize(Roles = $"{Roles.Veteriner},{Roles.Admin}")]
// Primary constructor ile randevu, veteriner ve aşı servisleri enjekte edilir; Controller'dan türetilir
public class VeterinerPanelController(
    // Randevu listeleme, durum güncelleme ve muayene notu kaydetme servisi
    IRandevuService randevuService,
    // Aktif kullanıcının veteriner profilini getiren servis
    IVeterinerService veterinerService,
    // Muayene edilen hastanın aşı geçmişini getiren servis
    IAsiService asiService) : Controller
{
    // Aktif kullanıcının benzersiz kimliğini claim'lerden okuyan kısayol özellik
    private string CurrentUserId => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;
    // Aktif kullanıcının Admin rolüne sahip olup olmadığını döndüren kısayol özellik
    private bool IsAdmin => User.IsInRole(Roles.Admin);
    // Aktif kullanıcının Veteriner rolüne sahip olup olmadığını döndüren kısayol özellik
    private bool IsVeteriner => User.IsInRole(Roles.Veteriner);

    /// <summary>Hekime yalnızca kendi profiline bağlı randevuları listeler.</summary>
    // Veteriner çalışma panelinin ana listeleme sayfasını yükleyen aksiyon
    public async Task<IActionResult> Index()
    {
        // Oturum açmış kullanıcıya bağlı Veteriner hekim profil kaydını veritabanından getirir
        var vet = await veterinerService.UserIdIleGetirAsync(CurrentUserId);
        // Görünümde hekimin ünvan, uzmanlık ve klinik bilgilerini göstermek için ViewBag'e aktarır
        ViewBag.VeterinerProfil = vet;

        // Sadece Veteriner ise kendi randevularını; Admin ise varsa kendi hekim profilinin, yoksa tüm randevuları getirir
        var randevular = IsVeteriner && !IsAdmin
            // Sadece Veteriner rolündeki kullanıcıya yalnızca kendine atanmış randevuları getirir
            ? await randevuService.VeterinerinRandevulariniGetirAsync(CurrentUserId)
            // Admin kullanıcısının ayrıca bağlı bir veteriner profili varsa onun randevularını çeker
            : vet != null
                ? await randevuService.VeterinerinRandevulariniGetirAsync(CurrentUserId)
                // Bağlı hekim profili olmayan Admin için tüm randevuları listeler
                : await randevuService.TumRandevulariGetirAsync();

        // Randevu listesini Index.cshtml görünümüne gönderir
        return View(randevular);
    }

    /// <summary>
    /// Randevu detayını ve ilgili hastanın aşı geçmişini gösterir (IDOR korumalı: başka hekimin randevusu 403 döner).
    /// </summary>
    // Belirli bir randevunun detayını ve ilgili hastanın aşı takvimini gösteren aksiyon
    public async Task<IActionResult> Detay(int id)
    {
        // Servis üzerinden IDOR kontrolü yaparak (yalnızca ilgili hekim veya Admin) randevuyu getirir
        var result = await randevuService.IdIleGetirYetkiliAsync(id, CurrentUserId, IsAdmin, IsVeteriner);
        // Başka hekimin randevusuna erişilmeye çalışıldıysa 403 Forbid, kayıt yoksa 404 NotFound döner
        if (!result.Succeeded)
        {
            // Durum kodu 403 ise Forbid(), değilse NotFound() döndürür
            return result.StatusCode == 403 ? Forbid() : NotFound();
        }

        // Randevudaki evcil hayvanın geçmiş, yaklaşan ve gecikmiş aşı takvimini hekim yetkisiyle getirir
        var asiTakvimi = await asiService.HayvanIdIleAsiTakvimiGetirAsync(
            result.Data!.EvcilHayvanId, CurrentUserId, IsAdmin, IsVeteriner);

        // Aşı takvimi başarıyla alındıysa görünümde göstermek üzere ViewBag'e aktarır
        ViewBag.AsiTakvimi = asiTakvimi.Succeeded ? asiTakvimi.Data : null;
        // Randevu detay verisini Detay.cshtml görünümüne gönderir
        return View(result.Data);
    }

    // Randevu onaylama işlemi veri değiştirdiği için yalnızca HTTP POST ile çağrılabilir
    [HttpPost]
    // CSRF saldırılarına karşı anti-forgery token doğrulaması uygular
    [ValidateAntiForgeryToken]
    // İlgili randevuyu 'Onaylandi' durumuna geçiren aksiyon metodu
    public async Task<IActionResult> Onayla(int id)
    {
        // Servis katmanında hekim sahipliği kontrolüyle randevu durumunu Onaylandi olarak günceller
        var result = await randevuService.DurumGuncelleAsync(id, RandevuDurumu.Onaylandi, CurrentUserId, IsAdmin, IsVeteriner);
        // İşlem başarısızsa yetki hatasında 403 Forbid döner, diğer hataları TempData'ya yazar
        if (!result.Succeeded)
        {
            // Başka hekimin randevusunu onaylama girişiminde HTTP 403 Forbid döner
            if (result.StatusCode == 403) return Forbid();
            // İş kuralı hatasını TempData["Error"] içine kaydeder
            TempData["Error"] = result.ErrorMessage;
        }
        else
        {
            // Onay işleminin başarılı olduğunu TempData["Success"] üzerinden bildirir
            TempData["Success"] = "Randevu onaylandı.";
        }
        // PRG deseniyle aynı randevunun Detay sayfasına yönlendirir
        return RedirectToAction(nameof(Detay), new { id });
    }

    // Randevu reddetme işlemi veri değiştirdiği için yalnızca HTTP POST ile çağrılabilir
    [HttpPost]
    // CSRF saldırılarına karşı anti-forgery token doğrulaması uygular
    [ValidateAntiForgeryToken]
    // İlgili randevuyu 'Reddedildi' durumuna geçiren aksiyon metodu
    public async Task<IActionResult> Reddet(int id)
    {
        // Servis katmanında yetki kontrolüyle randevu durumunu Reddedildi olarak günceller
        var result = await randevuService.DurumGuncelleAsync(id, RandevuDurumu.Reddedildi, CurrentUserId, IsAdmin, IsVeteriner);
        // İşlem başarısızsa 403 Forbid döner veya hata mesajını TempData'ya aktarır
        if (!result.Succeeded)
        {
            // Başka hekimin randevusunu reddetme girişiminde HTTP 403 Forbid döner
            if (result.StatusCode == 403) return Forbid();
            // İş kuralı hatasını TempData["Error"] içine kaydeder
            TempData["Error"] = result.ErrorMessage;
        }
        else
        {
            // Reddetme işleminin tamamlandığını TempData["Success"] üzerinden bildirir
            TempData["Success"] = "Randevu reddedildi.";
        }
        // PRG deseniyle aynı randevunun Detay sayfasına yönlendirir
        return RedirectToAction(nameof(Detay), new { id });
    }

    /// <summary>Muayene bulgularını kaydeder ve randevuyu 'Tamamlandı' durumuna geçirir.</summary>
    // Muayene notu kaydetme işlemi veri değiştirdiği için yalnızca HTTP POST ile çalışır
    [HttpPost]
    // CSRF saldırılarına karşı anti-forgery token doğrulaması uygular
    [ValidateAntiForgeryToken]
    // Hekimin girdiği muayene notunu kaydedip randevuyu tamamlayan aksiyon metodu
    public async Task<IActionResult> MuayeneNotuKaydet(int id, string muayeneNotu)
    {
        // Muayene notunun boş veya yalnızca boşluk karakterlerinden oluşup oluşmadığını kontrol eder
        if (string.IsNullOrWhiteSpace(muayeneNotu))
        {
            // Boş not girildiyse uyarı mesajını TempData["Error"] içine yazar
            TempData["Error"] = "Muayene notu boş bırakılamaz.";
            // Kullanıcıyı tekrar randevu detay sayfasına yönlendirir
            return RedirectToAction(nameof(Detay), new { id });
        }

        // Servis katmanında yetki kontrolüyle muayene notunu kaydeder ve randevuyu Tamamlandi durumuna alır
        var result = await randevuService.MuayeneNotuKaydetAsync(id, muayeneNotu, CurrentUserId, IsAdmin, IsVeteriner);
        // İşlem başarısızsa 403 Forbid döner veya servis hatasını TempData'ya yazar
        if (!result.Succeeded)
        {
            // Başka hekimin randevusuna muayene notu girme girişiminde HTTP 403 Forbid döner
            if (result.StatusCode == 403) return Forbid();
            // Hata mesajını TempData["Error"] içine kaydeder
            TempData["Error"] = result.ErrorMessage;
        }
        else
        {
            // Muayene notunun kaydedildiğini ve randevunun tamamlandığını TempData["Success"] ile bildirir
            TempData["Success"] = "Muayene notu kaydedildi ve randevu 'Tamamlandı' olarak işaretlendi.";
        }
        // PRG deseniyle aynı randevunun Detay sayfasına geri yönlendirir
        return RedirectToAction(nameof(Detay), new { id });
    }
}