// Yetkilendirme ve anonim erişim ([AllowAnonymous]) öznitelikleri için ad alanı
using Microsoft.AspNetCore.Authorization;
// REST API controller taban sınıfı (ControllerBase), yönlendirme ve HTTP öznitelikleri için ad alanı
using Microsoft.AspNetCore.Mvc;
// İstek ve yanıt veri transfer nesneleri (McpTokenRequestDto, McpTokenResponseDto) için ad alanı
using VeterinerKlinik.DTOs;
// MCP token üretim servisi arayüzü (IMcpTokenService) için ad alanı
using VeterinerKlinik.Services.Interfaces;

// API denetleyicilerinin bulunduğu ad alanı tanımı
namespace VeterinerKlinik.Controllers.Api;

/// <summary>
/// Haricî MCP istemcilerinin (MCP Inspector, Claude Desktop, curl vb.)
/// e-posta ve şifre karşılığında kişisel Bearer Token alabilmesi için REST API ucu.
/// </summary>
// Bu sınıfın otomatik model doğrulama ve API davranışlarına sahip bir REST API controller olduğunu belirtir
[ApiController]
// Bu controller altındaki tüm uç noktaların temel URL yolunu "api/auth" olarak belirler
[Route("api/auth")]
// Primary constructor ile IMcpTokenService bağımlılığını enjekte eder ve ControllerBase'den türetir
public class AuthApiController(IMcpTokenService mcpTokenService) : ControllerBase
{
    /// <summary>
    /// POST /api/auth/mcp-token — Kimlik bilgilerini doğrular ve 201 Created ile yeni MCP token'ı döner.
    /// </summary>
    // HTTP POST isteklerini "api/auth/mcp-token" yoluna eşler
    [HttpPost("mcp-token")]
    // Token almak için henüz giriş yapılmamış olacağından bu uca kimlik doğrulamasız erişime izin verir
    [AllowAnonymous]
    // Swagger/OpenAPI için başarılı token üretiminde 201 Created ve McpTokenResponseDto döneceğini belgeler
    [ProducesResponseType(typeof(McpTokenResponseDto), StatusCodes.Status201Created)]
    // Swagger/OpenAPI için geçersiz istek gövdesinde 400 Bad Request döneceğini belgeler
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    // Swagger/OpenAPI için hatalı e-posta/şifre durumunda 401 Unauthorized döneceğini belgeler
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    // İstek gövdesinden (JSON) gelen e-posta ve şifre ile kişisel MCP token üreten aksiyon metodu
    public async Task<IActionResult> CreateMcpToken([FromBody] McpTokenRequestDto dto)
    {
        // DTO üzerindeki doğrulama (DataAnnotations) kurallarının geçerli olup olmadığını kontrol eder
        if (!ModelState.IsValid)
        {
            // Model doğrulaması başarısızsa HTTP 400 Bad Request ile doğrulama hatalarını döner
            return BadRequest(ModelState);
        }

        // E-posta ve şifreyi doğrulayıp geçerliyse yeni bir MCP Bearer Token üreten servis metodunu çağırır
        var result = await mcpTokenService.KimlikBilgileriIleTokenUretAsync(dto.Email, dto.Password);
        // Kimlik doğrulama veya token üretim işlemi başarısız olduysa servisten dönen durum kodunu iletir
        if (!result.Succeeded)
        {
            // Genellikle HTTP 401 Unauthorized (veya servisin belirlediği durum kodu) ile hata mesajını JSON döner
            return StatusCode(result.StatusCode, new { hata = result.ErrorMessage });
        }

        // Yeni token başarıyla oluşturulduğundan HTTP 201 Created durum kodu ve token verisi ile yanıt verir
        return StatusCode(StatusCodes.Status201Created, result.Data);
    }
}