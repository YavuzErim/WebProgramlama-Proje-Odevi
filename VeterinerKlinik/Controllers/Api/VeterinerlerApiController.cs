// REST API controller taban sınıfı (ControllerBase), route ve HTTP durum kodları için ad alanı
using Microsoft.AspNetCore.Mvc;
// Veteriner ve uygun saat DTO sınıfları (VeterinerListDto, UygunHekimDto) için ad alanı
using VeterinerKlinik.DTOs;
// Veteriner ve randevu servis arayüzlerine erişmek için ad alanı
using VeterinerKlinik.Services.Interfaces;

// API controller sınıflarının bulunduğu ad alanı
namespace VeterinerKlinik.Controllers.Api;

/// <summary>
/// Veteriner hekim listeleme ve uygun saat sorgulama için REST API denetleyicisi.
/// Doğrudan Entity yerine DTO döner; Randevu Al ekranındaki jQuery AJAX da bu uçları tüketir.
/// </summary>
// Bu sınıfın bir REST API controller olduğunu belirtir
[ApiController]
// Bu controller'ın temel rota önekini "api/veterinerler" olarak ayarlar
[Route("api/veterinerler")]
// Primary constructor ile veteriner ve randevu servislerini enjekte eder ve ControllerBase'den türetir
public class VeterinerlerApiController(
    // Veteriner listeleme işlemleri için enjekte edilen servis
    IVeterinerService veterinerService,
    // Uygun saat hesaplama işlemleri için enjekte edilen randevu servisi
    IRandevuService randevuService) : ControllerBase
{
    /// <summary>
    /// GET /api/veterinerler?uzmanlik=...&amp;klinikId=...
    /// Tüm aktif veteriner hekimleri, uzmanlık alanlarını, verdikleri hizmetleri ve müsaitliklerini DTO olarak döner.
    /// </summary>
    // HTTP GET isteklerini "api/veterinerler" yoluna eşler
    [HttpGet]
    // Swagger için başarılı yanıtta HTTP 200 OK ve VeterinerListDto listesi döneceğini belgeler
    [ProducesResponseType(typeof(List<VeterinerListDto>), StatusCodes.Status200OK)]
    // İsteğe bağlı uzmanlık ve klinik filtreleriyle aktif veterinerleri listeleyen aksiyon metodu
    public async Task<ActionResult<List<VeterinerListDto>>> GetVeterinerler(
        // Query string'den alınan isteğe bağlı uzmanlık alanı filtresi
        [FromQuery] string? uzmanlik = null,
        // Query string'den alınan isteğe bağlı klinik kimlik filtresi
        [FromQuery] int? klinikId = null)
    {
        // Servis katmanından yalnızca aktif veteriner hekimlerin DTO listesini getirir
        var liste = await veterinerService.VeterinerDtoListesiGetirAsync(uzmanlik, klinikId, sadeceAktif: true);
        // Veteriner listesini HTTP 200 OK durum kodu ile JSON olarak döner
        return Ok(liste);
    }

    /// <summary>
    /// GET /api/veterinerler/uygun?hizmetId=1&amp;tarih=2026-12-25
    /// Belirli bir hizmet ve tarih için çakışmasız boş saat dilimlerini hesaplar.
    /// Hatalı parametrelerde 400 BadRequest, olmayan hizmette 404 NotFound, başarıda 200 OK döner.
    /// </summary>
    // HTTP GET isteklerini "api/veterinerler/uygun" yoluna eşler
    [HttpGet("uygun")]
    // Swagger için başarılı yanıtta HTTP 200 OK ve UygunHekimDto listesi döneceğini belgeler
    [ProducesResponseType(typeof(List<UygunHekimDto>), StatusCodes.Status200OK)]
    // Swagger için eksik/geçersiz parametrelerde HTTP 400 Bad Request döneceğini belgeler
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    // Swagger için belirtilen hizmet bulunamadığında HTTP 404 Not Found döneceğini belgeler
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    // Belirtilen hizmet ve tarih için müsait hekimleri ve boş saat dilimlerini dönen aksiyon metodu
    public async Task<IActionResult> GetUygunVeterinerler(
        // Query string'den alınan zorunlu hizmet kimliği
        [FromQuery] int hizmetId,
        // Query string'den alınan zorunlu tarih metni
        [FromQuery] string tarih)
    {
        // Hizmet ID değeri pozitif bir sayı değilse isteği geçersiz sayar
        if (hizmetId <= 0)
        {
            // HTTP 400 Bad Request ile geçerli hizmetId gereksinimini bildirir
            return BadRequest(new { hata = "Geçerli bir hizmetId parametresi gereklidir." });
        }

        // Gelen tarih metnini DateOnly türüne güvenli şekilde ayrıştırmayı dener
        if (!DateOnly.TryParse(tarih, out var parsedDate))
        {
            // Ayrıştırma başarısızsa HTTP 400 Bad Request ile beklenen formatı döner
            return BadRequest(new { hata = "Tarih formatı geçersiz. 'yyyy-MM-dd' formatında olmalıdır (ör. 2026-12-25)." });
        }

        // İş mantığı ortak IRandevuService üzerinden çağrılır
        // Belirtilen hizmet ve tarih için uygun veteriner hekim ve saat aralıklarını hesaplatır
        var result = await randevuService.UygunSaatleriGetirAsync(hizmetId, parsedDate);
        // Servis katmanı hata (örneğin 404 Hizmet Bulunamadı) döndürdüyse ilgili durum koduyla yanıt verir
        if (!result.Succeeded)
        {
            // Servisten gelen HTTP durum kodu ve hata mesajını JSON olarak döner
            return StatusCode(result.StatusCode, new { hata = result.ErrorMessage });
        }

        // Uygun hekim ve saat listesini HTTP 200 OK ile JSON olarak döner
        return Ok(result.Data);
    }
}