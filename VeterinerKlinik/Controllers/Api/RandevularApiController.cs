// Oturum açmış kullanıcının kimlik (ClaimTypes) bilgilerine erişmek için ad alanı
using System.Security.Claims;
// Yetkilendirme özniteliği ([Authorize]) için ad alanı
using Microsoft.AspNetCore.Authorization;
// REST API controller taban sınıfı (ControllerBase), HTTP ve route öznitelikleri için ad alanı
using Microsoft.AspNetCore.Mvc;
// Randevu veri transfer nesneleri (RandevuDto, RandevuOlusturDto) için ad alanı
using VeterinerKlinik.DTOs;
// Birleşik yetkilendirme politikası ve rol sabitleri için güvenlik ad alanı
using VeterinerKlinik.Security;
// Randevu iş mantığı servis arayüzü (IRandevuService) için ad alanı
using VeterinerKlinik.Services.Interfaces;

// API controller sınıflarının bulunduğu ad alanı
namespace VeterinerKlinik.Controllers.Api;

/// <summary>
/// Randevular için REST API denetleyicisi (listeleme, tekil sorgulama ve 201 Created ile yeni randevu oluşturma).
/// </summary>
// Bu sınıfı REST API controller olarak işaretler
[ApiController]
// Tüm randevu API uç noktaları için temel yolu "api/randevular" olarak belirler
[Route("api/randevular")]
// Hem Cookie hem de MCP Bearer Token kimlik doğrulamasını zorunlu kılar
[Authorize(Policy = McpTokenDefaults.CombinedPolicy)]
// IRandevuService bağımlılığını primary constructor ile enjekte eder ve ControllerBase'den türetir
public class RandevularApiController(IRandevuService randevuService) : ControllerBase
{
    /// <summary>
    /// GET /api/randevular — Kullanıcının rolüne göre (Admin: tümü, Veteriner: kendi randevuları, Üye: kendi hayvanları) listeler.
    /// </summary>
    // HTTP GET isteklerini "api/randevular" yoluna eşler
    [HttpGet]
    // Swagger için başarılı yanıtta HTTP 200 OK ve RandevuDto listesi döneceğini belgeler
    [ProducesResponseType(typeof(List<RandevuDto>), StatusCodes.Status200OK)]
    // Kullanıcının rolüne uygun randevu listesini getiren aksiyon metodu
    public async Task<IActionResult> GetRandevular()
    {
        // Oturum açmış kullanıcının benzersiz kimliğini claim'lerden okur
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;
        // Kullanıcının Admin rolünde olup olmadığını kontrol eder
        var isAdmin = User.IsInRole(Roles.Admin);
        // Kullanıcının Veteriner rolünde olup olmadığını kontrol eder
        var isVet = User.IsInRole(Roles.Veteriner);

        // Role göre uygun servis metodunu seçer: Admin tümünü, Veteriner kendine aitleri, Üye kendi hayvanlarınınkini alır
        var liste = isAdmin
            // Admin ise sistemdeki tüm randevuları getirir
            ? await randevuService.TumRandevulariGetirAsync()
            // Admin değilse Veteriner olup olmadığını kontrol eder
            : isVet
                // Veteriner ise yalnızca kendisine atanmış randevuları getirir
                ? await randevuService.VeterinerinRandevulariniGetirAsync(userId)
                // Standart üye ise yalnızca kendi evcil hayvanlarının randevularını getirir
                : await randevuService.KullanicininRandevulariniGetirAsync(userId, isAdmin: false);

        // Elde edilen randevu listesini HTTP 200 OK durum kodu ile JSON olarak döner
        return Ok(liste);
    }

    /// <summary>
    /// GET /api/randevular/{id} — IDOR korumalı tekil randevu detayı döner.
    /// </summary>
    // HTTP GET isteklerini tamsayı id parametreli "api/randevular/{id}" yoluna eşler
    [HttpGet("{id:int}")]
    // Swagger için başarılı yanıtta HTTP 200 OK ve tekil RandevuDto döneceğini belgeler
    [ProducesResponseType(typeof(RandevuDto), StatusCodes.Status200OK)]
    // Swagger için başka kullanıcının randevusuna erişim denemesinde HTTP 403 Forbidden döneceğini belgeler
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    // Swagger için randevu kaydı bulunamadığında HTTP 404 Not Found döneceğini belgeler
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    // Belirtilen ID'deki randevunun detayını yetki kontrolüyle getiren aksiyon metodu
    public async Task<IActionResult> GetRandevu(int id)
    {
        // İsteği yapan kullanıcının kimliğini claim'lerden alır
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;
        // Servis katmanından IDOR ve rol kontrolü yaparak ilgili randevuyu getirir
        var result = await randevuService.IdIleGetirYetkiliAsync(
            id, userId, User.IsInRole(Roles.Admin), User.IsInRole(Roles.Veteriner));

        // Randevu bulunamadıysa (404) veya erişim yetkisi yoksa (403) hata yanıtı döner
        if (!result.Succeeded)
        {
            // Servisten dönen HTTP durum kodu ve hata mesajıyla JSON yanıtı oluşturur
            return StatusCode(result.StatusCode, new { hata = result.ErrorMessage });
        }

        // Yetkili kullanıcıya randevu detayını HTTP 200 OK ile döner
        return Ok(result.Data);
    }

    /// <summary>
    /// POST /api/randevular — Yeni randevu oluşturur.
    /// Başarılıysa 201 Created, çakışma varsa 409 Conflict, yetkisiz hayvan seçilirse 403 Forbidden döner.
    /// </summary>
    // HTTP POST isteklerini "api/randevular" yoluna eşler
    [HttpPost]
    // Swagger için başarılı oluşturma durumunda HTTP 201 Created ve RandevuDto döneceğini belgeler
    [ProducesResponseType(typeof(RandevuDto), StatusCodes.Status201Created)]
    // Swagger için geçersiz model veya iş kuralında HTTP 400 Bad Request döneceğini belgeler
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    // Swagger için kullanıcıya ait olmayan hayvan seçiminde HTTP 403 Forbidden döneceğini belgeler
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    // Swagger için randevu saati çakışmasında HTTP 409 Conflict döneceğini belgeler
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    // İstek gövdesinden gelen bilgilerle yeni bir randevu oluşturan aksiyon metodu
    public async Task<IActionResult> CreateRandevu([FromBody] RandevuOlusturDto dto)
    {
        // İstek gövdesindeki DTO'nun doğrulama kurallarını geçip geçmediğini kontrol eder
        if (!ModelState.IsValid)
        {
            // Doğrulama hatası varsa HTTP 400 Bad Request ile hata ayrıntılarını döner
            return BadRequest(ModelState);
        }

        // Oturum açmış kullanıcının kimliğini claim'lerden alır
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;
        // Kullanıcının Admin rolünde olup olmadığını belirler
        var isAdmin = User.IsInRole(Roles.Admin);

        // Servis katmanında sahiplik, müsaitlik ve çakışma kontrolleriyle randevuyu oluşturur
        var result = await randevuService.RandevuOlusturAsync(dto, userId, isAdmin);
        // Randevu oluşturulamadıysa (400/403/404/409) servisin belirlediği durum koduyla hatayı döner
        if (!result.Succeeded)
        {
            // Servis durum kodu ve açıklayıcı hata mesajını JSON olarak döndürür
            return StatusCode(result.StatusCode, new { hata = result.ErrorMessage });
        }

        // Randevu başarıyla oluşturulduğunda HTTP 201 Created, Location başlığı (GetRandevu) ve yeni DTO ile yanıt verir
        return CreatedAtAction(nameof(GetRandevu), new { id = result.Data!.Id }, result.Data);
    }
}