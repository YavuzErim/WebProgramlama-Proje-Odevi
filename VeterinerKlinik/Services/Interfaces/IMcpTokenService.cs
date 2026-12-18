// McpTokenResponseDto gibi DTO modellerini iceren ad alanini dahil eder.
using VeterinerKlinik.DTOs;
// Ortak servis donus zarfi (ServiceResult) icin ad alanini dahil eder.
using VeterinerKlinik.DTOs.Common;

// Servis arayuzlerinin bulundugu ad alanini tanimlar.
namespace VeterinerKlinik.Services.Interfaces;

// MCP (Model Context Protocol) / API istemcileri icin JWT token uretme ve iptal etme arayuzudur.
public interface IMcpTokenService
{
    // Oturum acmis mevcut kullanici ID'si icin yeni bir JWT erisim token'i uretir.
    Task<ServiceResult<McpTokenResponseDto>> KullaniciIcinTokenUretAsync(string userId);
    // E-posta ve parola bilgilerini dogrulayarak dis istemciler icin JWT erisim token'i uretir.
    Task<ServiceResult<McpTokenResponseDto>> KimlikBilgileriIleTokenUretAsync(string email, string password);
    // Kullanicinin mevcut aktif MCP/JWT token'ini veritabaninda gecersiz kilar (iptal eder).
    Task<ServiceResult> TokenIptalEtAsync(string userId);
}
