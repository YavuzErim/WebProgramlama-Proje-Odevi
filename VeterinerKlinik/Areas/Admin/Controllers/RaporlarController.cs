// Rol bazlı yetkilendirme ([Authorize]) özniteliği için ad alanı
using Microsoft.AspNetCore.Authorization;
// MVC Controller taban sınıfı ve [Area] özniteliği için ad alanı
using Microsoft.AspNetCore.Mvc;
// Rol sabitleri (Roles.Admin) için güvenlik ad alanı
using VeterinerKlinik.Security;
// Raporlama servisi arayüzü (IRaporService) için ad alanı
using VeterinerKlinik.Services.Interfaces;

// Admin alanındaki denetleyicilerin bulunduğu ad alanı
namespace VeterinerKlinik.Areas.Admin.Controllers;

/// <summary>
/// Admin ciro ve hizmet raporu ekranı.
/// İlk yüklemede sunucudan başlangıç verisini gösterir; tarih filtrelemesinde sayfadaki jQuery
/// doğrudan GET /api/raporlar/hizmet-ciro REST API ucunu çağırarak tabloyu dinamik yeniler.
/// </summary>
// Bu denetleyiciyi "Admin" MVC alanına (/Admin/Raporlar) bağlar
[Area("Admin")]
// Yalnızca Admin rolündeki kullanıcıların ciro ve rapor ekranına erişmesini zorunlu kılar
[Authorize(Roles = Roles.Admin)]
// Primary constructor ile IRaporService bağımlılığını enjekte eder ve Controller'dan türetir
public class RaporlarController(IRaporService raporService) : Controller
{
    // Raporlar ekranını başlangıç genel özet verisiyle yükleyen aksiyon metodu
    public async Task<IActionResult> Index()
    {
        // Sayfanın ilk açılışında gösterilecek genel özet ve başlangıç ciro verilerini getirir
        var ozet = await raporService.GenelOzetGetirAsync();
        // Özet verisini Areas/Admin/Views/Raporlar/Index.cshtml görünümüne gönderir
        return View(ozet);
    }
}