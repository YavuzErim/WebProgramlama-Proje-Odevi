// Oturum açmış Admin kullanıcısının kimlik (ClaimTypes) bilgisini okumak için ad alanı
using System.Security.Claims;
// Rol bazlı yetkilendirme ([Authorize]) özniteliği için ad alanı
using Microsoft.AspNetCore.Authorization;
// MVC Controller taban sınıfı, [Area] ve HTTP/CSRF öznitelikleri için ad alanı
using Microsoft.AspNetCore.Mvc;
// Veteriner filtre açılır listesi için SelectList sınıfını barındıran ad alanı
using Microsoft.AspNetCore.Mvc.Rendering;
// RandevuDurumu enum'ı ve model sınıfları için ad alanı
using VeterinerKlinik.Models;
// Rol sabitleri (Roles.Admin) için güvenlik ad alanı
using VeterinerKlinik.Security;
// Randevu ve veteriner servis arayüzlerine erişmek için ad alanı
using VeterinerKlinik.Services.Interfaces;

// Admin alanındaki denetleyicilerin bulunduğu ad alanı
namespace VeterinerKlinik.Areas.Admin.Controllers;

/// <summary>
/// Admin panelinde sistemdeki tüm randevuların filtrelenmesi, onay/red/tamamlama
/// durum değişiklikleri ve silinmesi işlemlerini yönetir.
/// </summary>
// Bu denetleyiciyi "Admin" MVC alanına (/Admin/Randevular) bağlar
[Area("Admin")]
// Yalnızca Admin rolüne sahip kullanıcıların erişimine izin verir
[Authorize(Roles = Roles.Admin)]
// Primary constructor ile randevu ve veteriner servislerini enjekte eder ve Controller'dan türetir
public class RandevularController(
    // Tüm randevuları listeleme, durum değiştirme ve silme işlemlerini yürüten servis
    IRandevuService randevuService,
    // Randevu listesini hekime göre filtrelemek için tüm veterinerleri getiren servis
    IVeterinerService veterinerService) : Controller
{
    // Aktif Admin kullanıcısının benzersiz kimliğini claim'lerden okuyan kısayol özellik
    private string CurrentUserId => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;

    // Sistemdeki tüm randevuları isteğe bağlı durum ve veteriner filtreleriyle listeleyen aksiyon
    public async Task<IActionResult> Index(RandevuDurumu? durum = null, int? veterinerId = null)
    {
        // Filtre açılır listesi için sistemdeki tüm veteriner hekimleri getirir
        var veterinerler = await veterinerService.TumVeterinerleriGetirAsync();
        // Ünvan ve ad soyadı birleştirerek veteriner filtre SelectList'ini ViewBag'e atar
        ViewBag.Veterinerler = new SelectList(
            veterinerler.Select(v => new { v.Id, Ad = $"{v.Unvan} {v.AdSoyad}" }),
            "Id", "Ad", veterinerId);
        // Görünümdeki durum filtresinde seçili seçeneği korumak için ViewBag'e aktarır
        ViewBag.SeciliDurum = durum;

        // Seçili durum ve veteriner filtresine uyan tüm randevuları servis katmanından çeker
        var liste = await randevuService.TumRandevulariGetirAsync(durum, veterinerId);
        // Randevu listesini Areas/Admin/Views/Randevular/Index.cshtml görünümüne gönderir
        return View(liste);
    }

    // Belirtilen ID'deki randevunun tüm ayrıntılarını Admin yetkisiyle gösteren aksiyon
    public async Task<IActionResult> Details(int id)
    {
        // Randevuyu isAdmin: true bayrağıyla getirir (Admin her randevuyu görüntüleyebilir)
        var result = await randevuService.IdIleGetirYetkiliAsync(id, CurrentUserId, isAdmin: true, isVeteriner: false);
        // Randevu bulunamazsa HTTP 404 NotFound döner
        if (!result.Succeeded) return NotFound();
        // Randevu detay verisini Details görünümüne gönderir
        return View(result.Data);
    }

    /// <summary>Admin yetkisiyle randevunun durumunu (Onaylandı, Reddedildi, Tamamlandı vb.) günceller.</summary>
    // Randevu durum değişikliği veri güncellediği için yalnızca HTTP POST ile çalışır
    [HttpPost]
    // CSRF saldırılarına karşı anti-forgery token doğrulaması uygular
    [ValidateAntiForgeryToken]
    // Admin yetkisiyle randevu durumunu ve isteğe bağlı muayene notunu güncelleyen aksiyon
    public async Task<IActionResult> DurumGuncelle(int id, RandevuDurumu yeniDurum, string? muayeneNotu = null)
    {
        // Servis katmanında Admin yetkisiyle yeni durumu ve varsa muayene notunu kaydeder
        var result = await randevuService.DurumGuncelleAsync(id, yeniDurum, CurrentUserId, isAdmin: true, isVeteriner: false, muayeneNotu);
        // İşlem başarısız olduysa servis hata mesajını TempData["Error"] içine yazar
        if (!result.Succeeded)
        {
            // Hata mesajını yönlendirme sonrası gösterilmek üzere TempData'ya ekler
            TempData["Error"] = result.ErrorMessage;
        }
        else
        {
            // Güncellenen yeni durumun okunabilir metnini TempData["Success"] üzerinden bildirir
            TempData["Success"] = $"Randevu durumu '{result.Data!.DurumMetni}' olarak güncellendi.";
        }
        // PRG deseniyle aynı randevunun Details sayfasına yönlendirir
        return RedirectToAction(nameof(Details), new { id });
    }

    // HTTP GET ile randevu silme onay sayfasını açar
    [HttpGet]
    // Silinecek randevunun bilgilerini onay ekranında gösteren aksiyon
    public async Task<IActionResult> Delete(int id)
    {
        // Silinecek randevuyu Admin yetkisiyle servis katmanından getirir
        var result = await randevuService.IdIleGetirYetkiliAsync(id, CurrentUserId, isAdmin: true, isVeteriner: false);
        // Randevu bulunamazsa HTTP 404 NotFound döner
        if (!result.Succeeded) return NotFound();
        // Silme onay görünümüne (Delete.cshtml) randevu verisini gönderir
        return View(result.Data);
    }

    // Silme onay formunun HTTP POST isteğini "Delete" aksiyon adıyla eşler
    [HttpPost, ActionName("Delete")]
    // CSRF saldırılarına karşı anti-forgery token doğrulaması uygular
    [ValidateAntiForgeryToken]
    // Onaylanmış randevu kaydını Admin yetkisiyle veritabanından silen aksiyon metodu
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        // Servis üzerinden isAdmin: true yetkisiyle randevu kaydını siler
        var result = await randevuService.RandevuSilAsync(id, CurrentUserId, isAdmin: true);
        // Silme başarısızsa hata mesajını TempData["Error"] içine yazar
        if (!result.Succeeded)
        {
            // Hata mesajını TempData'ya aktarır
            TempData["Error"] = result.ErrorMessage;
        }
        else
        {
            // Başarılı silme bildirimini TempData["Success"] içine yazar
            TempData["Success"] = "Randevu silindi.";
        }
        // Randevular listesine geri yönlendirir
        return RedirectToAction(nameof(Index));
    }
}