// Hata sayfasında izleme kimliği (Activity.Current) üretmek için tanılama ad alanı
using System.Diagnostics;
// MVC Controller taban sınıfı ve ResponseCache özniteliği için ad alanı
using Microsoft.AspNetCore.Mvc;
// ErrorViewModel gibi model sınıflarına erişmek için ad alanı
using VeterinerKlinik.Models;
// Klinik, hizmet ve veteriner servis arayüzlerine erişmek için ad alanı
using VeterinerKlinik.Services.Interfaces;
// Ana sayfa görünüm modeli (HomeIndexViewModel) için ad alanı
using VeterinerKlinik.ViewModels;

// Ana MVC denetleyicilerinin bulunduğu ad alanı
namespace VeterinerKlinik.Controllers;

/// <summary>
/// Ziyaretçilere ve giriş yapmış kullanıcılara açık vitrin sayfalarını (Ana Sayfa, Klinikler, Hekimler) yönetir.
/// </summary>
// Primary constructor ile klinik, hizmet ve veteriner servisleri enjekte edilir; Controller'dan türetilir
public class HomeController(
    // Aktif klinikleri listelemek için kullanılan servis
    IKlinikService klinikService,
    // Aktif hizmetleri listelemek için kullanılan servis
    IHizmetService hizmetService,
    // Aktif veteriner hekimleri listelemek için kullanılan servis
    IVeterinerService veterinerService) : Controller
{
    /// <summary>Ana sayfada aktif klinikleri, öne çıkan hizmetleri ve veteriner hekimleri gösterir.</summary>
    // Uygulamanın ana vitrin sayfasını (/) yükleyen aksiyon metodu
    public async Task<IActionResult> Index()
    {
        // Ana sayfada gösterilecek aktif klinikler, hizmetler ve veterinerleri tek ViewModel içinde toplar
        var vm = new HomeIndexViewModel
        {
            // Yalnızca aktif durumdaki klinikleri servis katmanından asenkron olarak çeker
            Klinikler = await klinikService.TumKlinikleriGetirAsync(sadeceAktif: true),
            // Yalnızca aktif durumdaki hizmetleri servis katmanından asenkron olarak çeker
            Hizmetler = await hizmetService.TumHizmetleriGetirAsync(sadeceAktif: true),
            // Yalnızca aktif durumdaki veteriner hekimleri servis katmanından asenkron olarak çeker
            Veterinerler = await veterinerService.TumVeterinerleriGetirAsync(sadeceAktif: true)
        };
        // Doldurulan ViewModel ile Home/Index.cshtml görünümünü ekrana döndürür
        return View(vm);
    }

    /// <summary>Aktif kliniklerin çalışma saatleri, iletişim bilgileri ve hizmet ücretlerini listeler.</summary>
    // Ziyaretçilere aktif klinikleri ve sundukları hizmetleri gösteren aksiyon metodu
    public async Task<IActionResult> Klinikler()
    {
        // Yalnızca aktif olan tüm klinikleri asenkron olarak çeker
        var klinikler = await klinikService.TumKlinikleriGetirAsync(sadeceAktif: true);
        // Klinik listesini Klinikler.cshtml görünümüne gönderir
        return View(klinikler);
    }

    /// <summary>Aktif veteriner hekimleri uzmanlık filtresi desteğiyle (LINQ) listeler.</summary>
    // İsteğe bağlı uzmanlık alanı filtresiyle aktif veteriner hekimleri listeleyen aksiyon metodu
    public async Task<IActionResult> Veterinerler(string? uzmanlik = null)
    {
        // Arama kutusundaki mevcut filtre metnini koruyabilmek için uzmanlik değerini ViewBag'e aktarır
        ViewBag.Uzmanlik = uzmanlik;
        // Uzmanlık filtresine uygun aktif veteriner hekimlerin DTO listesini getirir
        var veterinerler = await veterinerService.VeterinerDtoListesiGetirAsync(uzmanlik, null, sadeceAktif: true);
        // Veteriner DTO listesini Veterinerler.cshtml görünümüne gönderir
        return View(veterinerler);
    }

    // Hata sayfasının tarayıcı veya aracı sunucular tarafından önbelleğe alınmasını tamamen engeller
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    // Beklenmeyen sunucu hatalarında kullanıcıya gösterilen hata sayfası aksiyonu
    public IActionResult Error()
    {
        // İsteğin tanılama kimliğiyle (Activity Id veya TraceIdentifier) birlikte Error görünümünü döndürür
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}