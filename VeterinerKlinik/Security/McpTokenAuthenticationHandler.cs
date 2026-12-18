using System.Security.Claims; // Claim, ClaimsIdentity ve ClaimsPrincipal sınıfları için
using System.Text.Encodings.Web; // AuthenticationHandler taban sınıfının beklediği UrlEncoder için
using Microsoft.AspNetCore.Authentication; // AuthenticationHandler, AuthenticateResult ve AuthenticationTicket için
using Microsoft.AspNetCore.Identity; // Kullanıcının rollerini okumak üzere UserManager için
using Microsoft.EntityFrameworkCore; // AsNoTracking ve FirstOrDefaultAsync EF Core sorgu metotları için
using Microsoft.Extensions.Options; // AuthenticationSchemeOptions izleyici (IOptionsMonitor) için
using VeterinerKlinik.Data; // ApplicationDbContext ile veritabanında token hash aramak için
using VeterinerKlinik.Models; // ApplicationUser kullanıcı modeli için

namespace VeterinerKlinik.Security; // Güvenlik ve özel kimlik doğrulama ad alanı

/// <summary>
/// ASP.NET Core için özel AuthenticationHandler.
/// Gelen HTTP isteğindeki "Authorization: Bearer &lt;token&gt;" (veya "X-MCP-Token") başlığını okur,
/// token'ın SHA-256 özetini veritabanındaki AspNetUsers.McpTokenHash alanı ile karşılaştırır
/// ve eşleşen kullanıcının tüm rollerini içeren bir ClaimsPrincipal oluşturur.
/// </summary>
// Birincil kurucu ile DI konteynerinden gerekli altyapı, veritabanı ve Identity servislerini alır
public class McpTokenAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options, // Kimlik doğrulama şema seçenekleri
    ILoggerFactory logger, // Kimlik doğrulama loglayıcı fabrikası
    UrlEncoder encoder, // URL kodlayıcı
    ApplicationDbContext dbContext, // Token hash eşleşmesini arayacak EF Core bağlamı
    UserManager<ApplicationUser> userManager) // Eşleşen kullanıcının rollerini çekecek servis
    // Taban AuthenticationHandler sınıfını standart seçeneklerle başlatır
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    // Gelen her HTTP isteğinde bu şema için kimlik doğrulama kararını veren temel metot
    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        // İstek başlıklarından çıkarılacak ham (açık) token metnini tutar
        string? rawToken = null;

        // 1. Standart "Authorization: Bearer <token>" başlığını kontrol et
        if (Request.Headers.TryGetValue("Authorization", out var authHeader))
        {
            // Başlık değerini string'e dönüştürür
            var headerValue = authHeader.ToString();
            // Büyük/küçük harf duyarsız olarak "Bearer " ön ekiyle başlayıp başlamadığını kontrol eder
            if (headerValue.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
            {
                // "Bearer " ön ekinden sonraki kısmı kesip başındaki/sonundaki boşlukları temizler
                rawToken = headerValue["Bearer ".Length..].Trim();
            }
        }
        // 2. Alternatif olarak özel "X-MCP-Token" başlığını da destekle
        else if (Request.Headers.TryGetValue("X-MCP-Token", out var customHeader))
        {
            // Özel başlık içindeki token metninin boşluklarını temizleyerek alır
            rawToken = customHeader.ToString().Trim();
        }

        // Başlık hiç gönderilmediyse başarısız deme, diğer şemalara (ör. Identity Cookie) şans tanı.
        if (string.IsNullOrWhiteSpace(rawToken))
        {
            // Bu şema için kimlik bilgisi bulunmadığını (hata değil, nötr sonuç) döndürür
            return AuthenticateResult.NoResult();
        }

        // Gelen açık token'ı hash'leyip veritabanında eşleşen kullanıcıyı ara
        var tokenHash = McpTokenHelper.ComputeSha256Hash(rawToken); // Gelen token'ın tek yönlü SHA-256 özetini hesaplar
        var user = await dbContext.Users // AspNetUsers tablosunda sorgu başlatır
            .AsNoTracking() // Salt okuma yapıldığı için EF Core değişiklik takibini kapatır (performans)
            .FirstOrDefaultAsync(u => u.McpTokenHash == tokenHash); // Hash değeri eşleşen ilk kullanıcıyı getirir

        // Veritabanında bu hash ile eşleşen bir kullanıcı yoksa kimlik doğrulamayı reddeder
        if (user is null)
        {
            return AuthenticateResult.Fail("Geçersiz MCP erişim belirteci."); // 401 başarısız sonucu döner
        }

        // Eşleşen kullanıcının kimlik (Claim) ve rol bilgilerini HttpContext.User'a yükle.
        // Bu sayede MCP araçları ve REST API uçları istek yapan kullanıcıyı kesin olarak bilir
        // ve IDOR (sahiplik) kontrolleri eksiksiz çalışır.
        var roles = await userManager.GetRolesAsync(user); // Kullanıcının sahip olduğu tüm rolleri çeker
        // Kullanıcının temel kimlik taleplerini (Claims) içeren listeyi oluşturur
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id), // Kullanıcının benzersiz Identity Id'si
            new(ClaimTypes.Name, user.UserName ?? user.Email ?? user.Id), // Görünen kullanıcı adı (fallback zincirli)
            new(ClaimTypes.Email, user.Email ?? string.Empty), // E-posta adresi
            new("AdSoyad", user.AdSoyad) // Özel ad-soyad claim'i
        };

        // Kullanıcının her bir rolünü ayrı bir ClaimTypes.Role talebi olarak ekler
        foreach (var role in roles)
        {
            claims.Add(new Claim(ClaimTypes.Role, role)); // [Authorize(Roles = ...)] kontrollerinin çalışmasını sağlar
        }

        // Oluşturulan claim listesi ve şema adıyla bir ClaimsIdentity nesnesi oluşturur
        var identity = new ClaimsIdentity(claims, Scheme.Name);
        // Identity nesnesini HttpContext.User olarak atanacak ClaimsPrincipal içine sarar
        var principal = new ClaimsPrincipal(identity);
        // ASP.NET Core'un kimlik doğrulama biletini (AuthenticationTicket) oluşturur
        var ticket = new AuthenticationTicket(principal, Scheme.Name);

        // Başarılı kimlik doğrulama sonucunu oluşturulan biletle birlikte döndürür
        return AuthenticateResult.Success(ticket);
    }
}
