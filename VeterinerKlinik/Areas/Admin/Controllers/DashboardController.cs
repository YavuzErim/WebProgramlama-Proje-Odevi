// Rol bazlı yetkilendirme ([Authorize]) özniteliği için ad alanı
using Microsoft.AspNetCore.Authorization;
// MVC Controller taban sınıfı ve [Area] yönlendirme özniteliği için ad alanı
using Microsoft.AspNetCore.Mvc;
// RandevuDurumu enum değerlerine erişmek için model ad alanı
using VeterinerKlinik.Models;
// Rol sabitleri (Roles.Admin) için güvenlik ad alanı
using VeterinerKlinik.Security;
// Raporlama ve randevu servis arayüzlerine erişmek için ad alanı
using VeterinerKlinik.Services.Interfaces;

// Admin alanındaki (Area) denetleyicilerin bulunduğu ad alanı
namespace VeterinerKlinik.Areas.Admin.Controllers;

/// <summary>
/// Admin Paneli ana özet ekranı. Yalnızca 'Admin' rolüne sahip kullanıcılar erişebilir.
/// </summary>
// Bu denetleyicinin "Admin" MVC alanına (URL öneki /Admin/...) ait olduğunu belirtir
[Area("Admin")]
// Bu denetleyiciye yalnızca Admin rolündeki kimliği doğrulanmış kullanıcıların erişmesine izin verir
[Authorize(Roles = Roles.Admin)]
// Primary constructor ile rapor ve randevu servislerini enjekte eder ve Controller'dan türetir
public class DashboardController(
    // Dashboard KPI kartları için genel istatistik özetini getiren servis
    IRaporService raporService,
    // Onay bekleyen randevuları hızlı işlem tablosuna çekmek için kullanılan servis
    IRandevuService randevuService) : Controller
{
    // Admin panelinin ana özet (Dashboard) sayfasını yükleyen aksiyon metodu
    public async Task<IActionResult> Index()
    {
        // KPI kartları için genel özet ve hızlı işlem için bekleyen randevular çekilir
        // Toplam klinik, hekim, üye, randevu ve ciro gibi KPI özet verilerini asenkron olarak getirir
        var ozet = await raporService.GenelOzetGetirAsync();
        // Durumu 'Bekliyor' olan tüm randevuları görünümdeki hızlı onay tablosu için ViewBag'e aktarır
        ViewBag.BekleyenRandevular = await randevuService.TumRandevulariGetirAsync(RandevuDurumu.Bekliyor);
        // Genel özet modelini Areas/Admin/Views/Dashboard/Index.cshtml görünümüne gönderir
        return View(ozet);
    }
}