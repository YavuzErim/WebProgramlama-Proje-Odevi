// Yetkilendirme ([Authorize]) özniteliği için ad alanı
using Microsoft.AspNetCore.Authorization;
// REST API controller taban sınıfı (ControllerBase), route ve HTTP durum kodları için ad alanı
using Microsoft.AspNetCore.Mvc;
// Hizmet ciro rapor DTO'su (HizmetCiroRaporDto) için ad alanı
using VeterinerKlinik.DTOs;
// Kimlik doğrulama politikası ve rol sabitleri (McpTokenDefaults, Roles) için güvenlik ad alanı
using VeterinerKlinik.Security;
// Raporlama servisi arayüzü (IRaporService) için ad alanı
using VeterinerKlinik.Services.Interfaces;

// API controller sınıflarının bulunduğu ad alanı
namespace VeterinerKlinik.Controllers.Api;

/// <summary>
/// Yalnızca Admin rolüne açık olan istatistik ve ciro raporlama REST API denetleyicisi.
/// Admin panelindeki Raporlar sayfası da verileri bu uçtan jQuery AJAX ile canlı çeker.
/// </summary>
// Bu sınıfı REST API controller olarak işaretler
[ApiController]
// Bu controller altındaki uçların temel URL yolunu "api/raporlar" olarak tanımlar
[Route("api/raporlar")]
// Cookie veya MCP Bearer Token ile doğrulanmış ve mutlaka Admin rolüne sahip kullanıcıların erişimine izin verir
[Authorize(Policy = McpTokenDefaults.CombinedPolicy, Roles = Roles.Admin)]
// IRaporService bağımlılığını primary constructor ile enjekte eder ve ControllerBase'den türetir
public class RaporlarApiController(IRaporService raporService) : ControllerBase
{
    /// <summary>
    /// GET /api/raporlar/hizmet-ciro?baslangic=2026-01-01&amp;bitis=2026-12-31
    /// Hizmet türüne göre randevu sayısı ve ciro raporunu LINQ ile hesaplayıp DTO listesi olarak döner.
    /// </summary>
    // HTTP GET isteklerini "api/raporlar/hizmet-ciro" yoluna eşler
    [HttpGet("hizmet-ciro")]
    // Swagger için başarılı yanıtta HTTP 200 OK ve HizmetCiroRaporDto listesi döneceğini belgeler
    [ProducesResponseType(typeof(List<HizmetCiroRaporDto>), StatusCodes.Status200OK)]
    // Swagger için hatalı tarih aralığında HTTP 400 Bad Request döneceğini belgeler
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    // Swagger için kimlik doğrulama yoksa HTTP 401 Unauthorized döneceğini belgeler
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    // Swagger için Admin dışındaki rollerde HTTP 403 Forbidden döneceğini belgeler
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    // İsteğe bağlı başlangıç ve bitiş tarihleri ile hizmet bazlı ciro raporunu dönen aksiyon metodu
    public async Task<IActionResult> GetHizmetCiro(
        // Query string'den okunan isteğe bağlı başlangıç tarihi filtresi
        [FromQuery] DateTime? baslangic = null,
        // Query string'den okunan isteğe bağlı bitiş tarihi filtresi
        [FromQuery] DateTime? bitis = null)
    {
        // Her iki tarih de girilmişse başlangıç tarihinin bitiş tarihinden büyük olmamasını doğrular
        if (baslangic.HasValue && bitis.HasValue && baslangic > bitis)
        {
            // Tarih aralığı mantıksızsa HTTP 400 Bad Request ve hata mesajı döner
            return BadRequest(new { hata = "Başlangıç tarihi bitiş tarihinden sonra olamaz." });
        }

        // Raporlama servisi üzerinden belirtilen tarih aralığındaki hizmet ciro istatistiklerini hesaplatır
        var rapor = await raporService.HizmetCiroRaporuGetirAsync(baslangic, bitis);
        // Hesaplanan rapor listesini HTTP 200 OK durum kodu ile JSON olarak döner
        return Ok(rapor);
    }
}