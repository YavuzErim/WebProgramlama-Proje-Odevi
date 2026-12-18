// ASP.NET Core Identity UserManager sinifini kullanmak icin dahil eder.
using Microsoft.AspNetCore.Identity;
// McpTokenResponseDto gibi veri transfer nesnelerini dahil eder.
using VeterinerKlinik.DTOs;
// Ortak servis sonuc modeli (ServiceResult) ad alanini dahil eder.
using VeterinerKlinik.DTOs.Common;
// ApplicationUser kullanici varlik modelini dahil eder.
using VeterinerKlinik.Models;
// Rastgele token uretimi ve SHA-256 hashleme yardimcisi (McpTokenHelper) icin dahil eder.
using VeterinerKlinik.Security;
// IMcpTokenService arayuzunu dahil eder.
using VeterinerKlinik.Services.Interfaces;

// Servis gerceklestirimlerinin bulundugu ad alanini tanimlar.
namespace VeterinerKlinik.Services.Implementations;

/// <summary>
/// Kullanıcıların MCP sunucusu (/mcp) ve REST API ile güvenli iletişim kurabilmesi için
/// kişisel Bearer Token üretme ve iptal etme işlemlerini yöneten servis.
/// </summary>
// Primary constructor ile Identity UserManager nesnesini enjekte eder ve IMcpTokenService arayuzunu uygular.
public class McpTokenService(UserManager<ApplicationUser> userManager) : IMcpTokenService
{
    /// <summary>
    /// Oturumu açık kullanıcı için yeni bir rastgele token üretir;
    /// veritabanına yalnızca SHA-256 özetini yazar ve ham token'ı kullanıcıya tek seferlik döner.
    /// </summary>
    // Belirtilen kullanici ID'si icin guvenli bir MCP Bearer token uretip hash'ini kaydeder.
    public async Task<ServiceResult<McpTokenResponseDto>> KullaniciIcinTokenUretAsync(string userId)
    {
        // Identity uzerinden verilen userId'ye sahip kullanici kaydini veritabaninda arar.
        var user = await userManager.FindByIdAsync(userId);
        // Kullanici bulunamazsa 404 NotFound doner.
        if (user is null)
        {
            // Kullanicinin sistemde mevcut olmadigini bildiren sonuc dondurur.
            return ServiceResult<McpTokenResponseDto>.NotFound("Kullanıcı bulunamadı.");
        }

        // Rastgele 256-bit token üretilir ve hash'lenerek kullanıcı kaydına kaydedilir
        // Kriptografik olarak guvenli rastgele acik metin (plain) token uretir.
        var plainToken = McpTokenHelper.GeneratePlainToken();
        // Guvenlik geregi veritabanina acik token yerine yalnizca SHA-256 ozetini (hash) yazar.
        user.McpTokenHash = McpTokenHelper.ComputeSha256Hash(plainToken);
        // Tokenin ne zaman olusturuldugunu evrensel zaman (UTC) olarak kaydeder.
        user.McpTokenOlusturmaTarihi = DateTime.UtcNow;

        // Degistirilen kullanici bilgilerini ASP.NET Core Identity araciligiyla veritabaninda gunceller.
        var updateResult = await userManager.UpdateAsync(user);
        // Guncelleme basarisiz olursa 400 BadRequest hatasi doner.
        if (!updateResult.Succeeded)
        {
            // Token hash bilgisinin kaydedilemedigini bildiren hata doner.
            return ServiceResult<McpTokenResponseDto>.Fail("Token kaydedilirken hata oluştu.");
        }

        // Token yanitinda gostermek uzere kullanicinin sahip oldugu Identity rollerini ceker.
        var roles = await userManager.GetRolesAsync(user);
        // Ham token'i tek seferlik olarak ve kullanici ozet bilgileriyle birlikte 201 Created olarak dondurur.
        return ServiceResult<McpTokenResponseDto>.Ok(new McpTokenResponseDto
        {
            // Kullaniciya kopyalamasi icin acik metin token degerini atar (bir daha veritabanindan okunamaz).
            Token = plainToken,
            // Tokenin UTC olusturma tarihini atar.
            OlusturmaTarihi = user.McpTokenOlusturmaTarihi.Value,
            // Kullanicinin e-posta adresini (null ise bos string) atar.
            KullaniciEmail = user.Email ?? string.Empty,
            // Kullanicinin ad soyad bilgisini atar.
            AdSoyad = user.AdSoyad,
            // Kullanicinin rollerini List<string> formatina cevirerek atar.
            Roller = roles.ToList()
        }, 201);
    }

    /// <summary>
    /// POST /api/auth/mcp-token ucu üzerinden e-posta ve şifre doğrulamasıyla token üretir.
    /// </summary>
    // E-posta ve parola kimlik bilgilerini dogrulayip basariliysa yeni token uretir.
    public async Task<ServiceResult<McpTokenResponseDto>> KimlikBilgileriIleTokenUretAsync(string email, string password)
    {
        // Verilen e-posta adresine karsilik gelen kullaniciyi Identity uzerinden arar.
        var user = await userManager.FindByEmailAsync(email);
        // Kullanici yoksa veya girilen parola hash'lenmis parolayla uyusmuyorsa yetkisiz (401) doner.
        if (user is null || !await userManager.CheckPasswordAsync(user, password))
        {
            // Kullanici varligini sizdirmamak icin genel hata mesajiyla 401 Unauthorized dondurur.
            return ServiceResult<McpTokenResponseDto>.Fail("E-posta veya şifre hatalı.", 401);
        }

        // Kimlik dogrulamasi basarili oldugu icin kullanici ID'si uzerinden token uretme metodunu cagirir.
        return await KullaniciIcinTokenUretAsync(user.Id);
    }

    /// <summary>
    /// Kullanıcının mevcut MCP token'ını geçersiz kılar (hash alanını temizler).
    /// </summary>
    // Kullanicinin veritabanindaki token hash'ini silerek aktif token'i aninda iptal eder.
    public async Task<ServiceResult> TokenIptalEtAsync(string userId)
    {
        // Identity uzerinden ilgili kullaniciyi ID ile bulur.
        var user = await userManager.FindByIdAsync(userId);
        // Kullanici bulunamazsa 404 NotFound doner.
        if (user is null)
        {
            // Bulunamayan kullanici icin hata sonucu dondurur.
            return ServiceResult.NotFound("Kullanıcı bulunamadı.");
        }

        // Token hash alanini null yaparak onceki token ile yapilacak tum dogrulamalari gecersiz kilar.
        user.McpTokenHash = null;
        // Token olusturma tarihi bilgisini temizler.
        user.McpTokenOlusturmaTarihi = null;
        // Yapilan degisikligi Identity uzerinden veritabanina kaydeder.
        await userManager.UpdateAsync(user);
        // Basarili iptal sonucunu dondurur.
        return ServiceResult.Ok();
    }
}
