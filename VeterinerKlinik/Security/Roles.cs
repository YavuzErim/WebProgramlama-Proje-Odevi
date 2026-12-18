namespace VeterinerKlinik.Security; // Güvenlik, yetkilendirme ve token yardımcı sınıfları ad alanı

/// <summary>
/// Uygulamada kullanılan 3 temel rolün sabit adlarını merkezî olarak tutar.
/// String yazım hatalarını önlemek için [Authorize(Roles = ...)] ve SeedData'da buradan kullanılır.
/// </summary>
public static class Roles
{
    public const string Admin = "Admin";         // Sistem yöneticisi (tüm klinik/hizmet/rapor yetkisi)
    public const string Veteriner = "Veteriner"; // Hekim (yalnızca kendi randevuları ve muayene notları)
    public const string Uye = "Uye";             // Hayvan sahibi (kendi hayvanları, aşıları, randevuları)

    // SeedData'da tüm rolleri döngüyle oluşturmak için kullanılan salt okunur rol dizisi
    public static readonly string[] All = [Admin, Veteriner, Uye];
}
