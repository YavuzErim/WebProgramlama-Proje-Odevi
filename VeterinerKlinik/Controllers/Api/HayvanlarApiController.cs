// Oturum açmış kullanıcının kimlik (ClaimTypes) bilgilerini okumak için ad alanı
using System.Security.Claims;
// Yetkilendirme ([Authorize]) özniteliği için ad alanı
using Microsoft.AspNetCore.Authorization;
// API controller taban sınıfı (ControllerBase), route ve HTTP durum kodları için ad alanı
using Microsoft.AspNetCore.Mvc;
// Aşı takvimi yanıt DTO'su (HayvanAsiTakvimiDto) için ad alanı
using VeterinerKlinik.DTOs;
// Politika ve rol sabitleri (McpTokenDefaults, Roles) için güvenlik ad alanı
using VeterinerKlinik.Security;
// Aşı servis arayüzüne (IAsiService) erişmek için ad alanı
using VeterinerKlinik.Services.Interfaces;

// API controller sınıflarının bulunduğu ad alanı
namespace VeterinerKlinik.Controllers.Api;

/// <summary>
/// Evcil hayvanlara ait aşı takvimi REST API denetleyicisi.
/// Cookie veya MCP Bearer Token ile kimlik doğrulaması zorunludur; IDOR koruması servis katmanında uygulanır.
/// </summary>
// Bu sınıfı REST API davranışlarıyla (otomatik bağlama/hata biçimi) işaretler
[ApiController]
// Bu controller'ın temel rota önekini "api/hayvanlar" olarak ayarlar
[Route("api/hayvanlar")]
// Hem Cookie oturumu hem de MCP Bearer Token ile kimlik doğrulaması yapılmış kullanıcıların erişimini zorunlu kılar
[Authorize(Policy = McpTokenDefaults.CombinedPolicy)]
// IAsiService bağımlılığını primary constructor ile enjekte eder ve ControllerBase'den türetir
public class HayvanlarApiController(IAsiService asiService) : ControllerBase
{
    /// <summary>
    /// GET /api/hayvanlar/{id}/asilar
    /// İlgili evcil hayvanın geçmiş, yaklaşan ve gecikmiş aşılarını HayvanAsiTakvimiDto olarak döner.
    /// Başka bir üyenin hayvan ID'si gönderilirse 403 Forbidden döner.
    /// </summary>
    // HTTP GET isteklerini tamsayı id kısıtlı "api/hayvanlar/{id}/asilar" yoluna eşler
    [HttpGet("{id:int}/asilar")]
    // Swagger için başarılı yanıtın HTTP 200 OK ve HayvanAsiTakvimiDto tipinde olacağını belirtir
    [ProducesResponseType(typeof(HayvanAsiTakvimiDto), StatusCodes.Status200OK)]
    // Swagger için kimlik doğrulama yoksa HTTP 401 Unauthorized döneceğini belirtir
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    // Swagger için başka kullanıcının hayvanına erişimde HTTP 403 Forbidden döneceğini belirtir
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    // Swagger için belirtilen ID'ye sahip hayvan yoksa HTTP 404 Not Found döneceğini belirtir
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    // Belirtilen hayvan ID'sine ait aşı takvimini yetki kontrolüyle getiren aksiyon metodu
    public async Task<IActionResult> GetHayvanAsilari(int id)
    {
        // Oturum açmış kullanıcının kimlik (ID) değerini claim'lerden okur, yoksa boş metin atar
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;
        // Kullanıcının Admin rolüne sahip olup olmadığını kontrol eder
        var isAdmin = User.IsInRole(Roles.Admin);
        // Kullanıcının Veteriner rolüne sahip olup olmadığını kontrol eder
        var isVet = User.IsInRole(Roles.Veteriner);

        // Servis katmanından sahiplik ve rol (IDOR) denetimi yaparak hayvanın aşı takvimini getirir
        var result = await asiService.HayvanIdIleAsiTakvimiGetirAsync(id, userId, isAdmin, isVet);
        // Hayvan bulunamadıysa (404) veya kullanıcı yetkisizse (403) servisin durum koduyla hata döner
        if (!result.Succeeded)
        {
            // Servisten dönen HTTP durum kodu (403/404 vb.) ve hata mesajını JSON nesnesi olarak döner
            return StatusCode(result.StatusCode, new { hata = result.ErrorMessage });
        }

        // İşlem başarılıysa HTTP 200 OK ile hayvanın aşı takvimi DTO'sunu döner
        return Ok(result.Data);
    }
}