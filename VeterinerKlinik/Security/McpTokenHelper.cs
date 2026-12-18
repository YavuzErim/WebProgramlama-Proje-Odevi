using System.Security.Cryptography; // Kriptografik rastgele sayı üreticisi (RandomNumberGenerator) ve SHA256 için
using System.Text; // Açık token metnini UTF-8 bayt dizisine çevirmek için (Encoding.UTF8)

namespace VeterinerKlinik.Security; // Güvenlik ve token yönetimi ad alanı

/// <summary>
/// MCP ve REST API için özel kimlik doğrulama şeması ve politika adlarını tanımlar.
/// </summary>
public static class McpTokenDefaults
{
    // Özel MCP Bearer token kimlik doğrulama şemasının benzersiz adı
    public const string AuthenticationScheme = "McpBearer";
    // Hem Identity Cookie hem de MCP Bearer token kabul eden birleşik yetkilendirme politikasının adı
    public const string CombinedPolicy = "CookieOrMcpBearer";
}

/// <summary>
/// Kişisel MCP erişim belirteçlerini (token) kriptografik olarak güvenli biçimde üretir
/// ve veritabanında açık metin yerine SHA-256 özet (hash) saklamak için yardımcı metotlar sunar.
/// </summary>
public static class McpTokenHelper
{
    /// <summary>
    /// 256-bit rastgele entropiye sahip, tahmin edilemez bir MCP token'ı üretir (ör. vet_mcp_9f2a...).
    /// </summary>
    public static string GeneratePlainToken()
    {
        // Kriptografik olarak güvenli 32 bayt (256-bit) rastgele veri üretir
        var bytes = RandomNumberGenerator.GetBytes(32);
        // Baytları küçük harfli 64 karakterlik hex metne çevirip tanınabilir "vet_mcp_" ön ekini ekler
        return "vet_mcp_" + Convert.ToHexString(bytes).ToLowerInvariant();
    }

    /// <summary>
    /// Verilen açık token'ın tek yönlü SHA-256 özetini hesaplar.
    /// Veritabanı ele geçirilse dahi gerçek token'lar geri döndürülemez.
    /// </summary>
    public static string ComputeSha256Hash(string rawToken)
    {
        // Açık token string'ini UTF-8 baytlarına dönüştürüp tek yönlü SHA-256 özetini hesaplar
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(rawToken));
        // 32 baytlık SHA-256 özetini veritabanında karşılaştırılabilir küçük harfli hex dizesine çevirir
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }
}
