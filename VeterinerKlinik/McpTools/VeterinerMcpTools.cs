// Açıklama özniteliği ([Description]) için gerekli ad alanı
using System.ComponentModel;
// Tarih/saat ayrıştırma işlemlerinde kültürden bağımsız (InvariantCulture) formatlama için ad alanı
using System.Globalization;
// Kullanıcı kimlik bilgileri (Claims) ve ClaimTypes sabitlerine erişim için ad alanı
using System.Security.Claims;
// MCP araçlarının döneceği yanıtları JSON formatına dönüştürmek için ad alanı
using System.Text.Json;
// MCP (Model Context Protocol) sunucu aracı öznitelikleri ([McpServerToolType], [McpServerTool]) için SDK ad alanı
using ModelContextProtocol.Server;
// Uygulamadaki rol sabitlerine (Roles.Admin vb.) erişmek için güvenlik ad alanı
using VeterinerKlinik.Security;
// Ortak iş mantığını barındıran servis arayüzlerine erişmek için ad alanı
using VeterinerKlinik.Services.Interfaces;

// MCP araç sınıfının bulunduğu dosya kapsamlı ad alanı (namespace) tanımı
namespace VeterinerKlinik.McpTools;

/// <summary>
/// Resmî ModelContextProtocol.AspNetCore SDK ile sunulan MCP Sunucu Araçları (Tools).
/// [McpServerToolType] özniteliği sayesinde Program.cs'teki WithToolsFromAssembly() bu sınıfı otomatik keşfeder.
/// Mimari kural gereği tüm iş mantığı MVC ve REST API ile ortak olan Servis Katmanından çağrılır.
/// /mcp ucu yetkilendirme ile korunduğu için her araç yalnızca oturum açmış kullanıcının kendi verisine erişir.
/// </summary>
// Bu sınıfın bir MCP sunucu araç koleksiyonu olduğunu belirterek otomatik keşfedilmesini sağlar
[McpServerToolType]
// Primary constructor ile hizmet, randevu, aşı servisleri ve aktif HTTP bağlamı erişicisi (DI) enjekte edilir
public class VeterinerMcpTools(
    // Aktif klinik hizmetlerini sorgulamak için kullanılan hizmet servisi
    IHizmetService hizmetService,
    // Uygun saat sorgulama ve randevu oluşturma işlemlerini yürüten randevu servisi
    IRandevuService randevuService,
    // Evcil hayvanların aşı takvimini sorgulamak için kullanılan aşı servisi
    IAsiService asiService,
    // Aktif HTTP isteğindeki oturum açmış kullanıcı bilgilerine erişmeyi sağlayan arayüz
    IHttpContextAccessor httpContextAccessor)
{
    // Yapay zekâ asistanının ve MCP Inspector'ın rahat okuyabilmesi için okunaklı JSON formatı
    // JSON çıktısının girintili (pretty-print) üretilmesini sağlayan sabit serileştirme ayarları
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        // JSON çıktısını satır sonları ve girintilerle okunabilir biçimde formatlar
        WriteIndented = true
    };

    /// <summary>
    /// Aktif HTTP isteğindeki (McpBearer veya Cookie ile doğrulanmış) kullanıcının kimliğini
    /// ve Admin olup olmadığını IHttpContextAccessor üzerinden okur.
    /// </summary>
    // Aktif kullanıcının ID değerini ve Admin rolüne sahip olup olmadığını tuple olarak dönen yardımcı metot
    private (string? UserId, bool IsAdmin) GetCurrentUser()
    {
        // Mevcut HTTP bağlamından ClaimsPrincipal (kullanıcı) nesnesini güvenli şekilde alır
        var user = httpContextAccessor.HttpContext?.User;
        // Kullanıcının kimlik doğrulaması yapılmamışsa yetkisiz/boş bilgi döner
        if (user?.Identity?.IsAuthenticated != true)
        {
            // Kimlik doğrulaması olmadığı için null kullanıcı ID'si ve false admin bilgisi döner
            return (null, false);
        }

        // Kullanıcının benzersiz kimlik bilgisini (NameIdentifier claim) okur
        var userId = user.FindFirstValue(ClaimTypes.NameIdentifier);
        // Kullanıcının Admin rolüne sahip olup olmadığını kontrol eder
        var isAdmin = user.IsInRole(Roles.Admin);
        // Okunan kullanıcı kimliğini ve admin bilgisini çağırana döndürür
        return (userId, isAdmin);
    }

    /// <summary>
    /// Araç 1 (Yardımcı Okuma Aracı): Yapay zekâ asistanının geçerli hizmet ID'lerini,
    /// sürelerini ve ücretlerini bilerek uygun_saatler / randevu_olustur çağırabilmesini sağlar.
    /// </summary>
    // Bu metodu "hizmetleri_listele" adıyla bir MCP sunucu aracı olarak dışa açar
    [McpServerTool(Name = "hizmetleri_listele")]
    // Yapay zekâ modelinin bu aracın amacını anlaması için araç açıklaması tanımlar
    [Description("Kliniklerde sunulan aktif hizmetleri (ID, ad, süre, ücret, klinik) listeler.")]
    // Aktif hizmet listesini JSON metni olarak asenkron biçimde dönen MCP aracı
    public async Task<string> HizmetleriListeleAsync()
    {
        // Servis katmanından yalnızca aktif olan hizmetlerin özet listesini asenkron olarak çeker
        var hizmetler = await hizmetService.HizmetOzetleriniGetirAsync(sadeceAktif: true);
        // Başarı durumu, toplam kayıt sayısı ve hizmet listesini okunaklı JSON metnine dönüştürerek döner
        return JsonSerializer.Serialize(new
        {
            // İşlemin başarılı olduğunu belirten bayrak
            basarili = true,
            // Dönen aktif hizmetlerin toplam adedi
            toplam = hizmetler.Count,
            // Aktif hizmetlerin özet bilgilerini içeren liste
            hizmetler
        }, JsonOptions);
    }

    /// <summary>
    /// Araç 2 (Okuma Aracı): Belirli bir hizmet ve gün için boş hekimleri ve saat dilimlerini döner.
    /// Ortak IRandevuService.UygunSaatleriGetirAsync metodunu kullanır (kod tekrarı yoktur).
    /// </summary>
    // Bu metodu "uygun_saatler" adıyla bir MCP sunucu aracı olarak dışa açar
    [McpServerTool(Name = "uygun_saatler")]
    // Yapay zekâ istemcisine bu aracın hangi parametrelerle ne döndüğünü açıklayan tanım
    [Description("Belirli bir hizmetId ve tarih (yyyy-MM-dd) için o gün boş olan veteriner hekimleri ve uygun saat aralıklarını listeler.")]
    // Belirtilen hizmet ve tarih için uygun veteriner saatlerini JSON olarak dönen MCP aracı
    public async Task<string> UygunSaatlerAsync(
        // Araç parametresi: Sorgulanacak hizmetin sayısal kimliği ve LLM için açıklaması
        [Description("Hizmetin sayısal ID değeri (ör. 1: Genel Muayene, 2: Aşı Uygulaması).")] int hizmetId,
        // Araç parametresi: Sorgulanacak günün metin formatındaki tarihi ve LLM için açıklaması
        [Description("Sorgulanacak tarih, yyyy-MM-dd formatında (ör. 2026-12-25).")] string tarih)
    {
        // Yapay zekâ modelinden gelen tarih metnini güvenli şekilde DateOnly'ye dönüştür
        // Önce kesin yyyy-MM-dd formatında, olmazsa genel tarih formatında ayrıştırmayı dener
        if (!DateOnly.TryParseExact(tarih, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsedDate) &&
            !DateOnly.TryParse(tarih, out parsedDate))
        {
            // Tarih ayrıştırılamadıysa başarısız durum ve format uyarısı içeren JSON döner
            return JsonSerializer.Serialize(new
            {
                // İşlemin başarısız olduğunu belirtir
                basarili = false,
                // Kullanıcıya veya modele beklenen tarih formatını açıklayan hata mesajı
                hata = "Tarih formatı geçersiz. Lütfen 'yyyy-MM-dd' formatında girin (ör. 2026-12-25)."
            }, JsonOptions);
        }

        // Randevu servisinden belirtilen hizmet ve tarih için uygun hekimleri ve saat dilimlerini sorgular
        var result = await randevuService.UygunSaatleriGetirAsync(hizmetId, parsedDate);
        // Servis çağrısı iş kuralı veya bulunamama nedeniyle başarısız olduysa hatayı JSON olarak döner
        if (!result.Succeeded)
        {
            // Servis katmanından dönen hata mesajını JSON formatında geri bildirir
            return JsonSerializer.Serialize(new
            {
                // İşlemin başarısız olduğunu belirtir
                basarili = false,
                // Servisten gelen açıklayıcı hata mesajı
                hata = result.ErrorMessage
            }, JsonOptions);
        }

        // Uygun hekim ve saat bilgilerini standartlaştırılmış JSON nesnesi olarak döner
        return JsonSerializer.Serialize(new
        {
            // İşlemin başarılı olduğunu belirtir
            basarili = true,
            // Sorgulanan hizmetin ID bilgisini yanıtta yineler
            hizmetId,
            // Ayrıştırılan tarihi standart yyyy-MM-dd formatında metin olarak ekler
            tarih = parsedDate.ToString("yyyy-MM-dd"),
            // O gün uygun saati bulunan toplam veteriner hekim sayısı
            uygunHekimSayisi = result.Data!.Count,
            // Hekim bazında uygun saat dilimlerini barındıran veri listesi
            uygunHekimler = result.Data
        }, JsonOptions);
    }

    /// <summary>
    /// Araç 3 (Kişisel Veri Okuma Aracı): Oturum açmış kullanıcının belirttiği evcil hayvanının
    /// geçmiş, yaklaşan ve gecikmiş aşılarını döner. Başka kullanıcıların hayvanları kesinlikle erişilemez.
    /// </summary>
    // Bu metodu "asi_takvimi" adıyla bir MCP sunucu aracı olarak kaydeder
    [McpServerTool(Name = "asi_takvimi")]
    // LLM istemcisine bu aracın oturum açmış kullanıcının hayvanının aşılarını döndüğünü açıklar
    [Description("Giriş yapmış kullanıcının belirtilen evcil hayvanının geçmiş, yaklaşan ve gecikmiş aşı kayıtlarını döner.")]
    // Belirtilen hayvan adına ait aşı takvimini JSON olarak dönen MCP aracı
    public async Task<string> AsiTakvimiAsync(
        // Araç parametresi: Aşı takvimi sorgulanacak evcil hayvanın adı
        [Description("Evcil hayvanın adı (ör. Pamuk, Karabaş).")] string hayvanAdi)
    {
        // Aktif HTTP isteğinden oturum açmış kullanıcının ID'sini ve Admin rol durumunu okur
        var (userId, isAdmin) = GetCurrentUser();
        // Kullanıcı kimliği boşsa veya doğrulanmamışsa erişimi reddeder
        if (string.IsNullOrWhiteSpace(userId))
        {
            // Kimlik doğrulama eksikliğini bildiren başarısız JSON yanıtı döner
            return JsonSerializer.Serialize(new
            {
                // İşlemin başarısız olduğunu belirtir
                basarili = false,
                // Yetkilendirme gereksinimini açıklayan hata mesajı
                hata = "Bu aracı kullanmak için kimlik doğrulaması gereklidir."
            }, JsonOptions);
        }

        // Ortak IAsiService, sorguyu userId ile sınırlandırarak IDOR koruması sağlar
        // Kullanıcının yalnızca kendi hayvanının (veya Admin ise ilgili hayvanın) aşı takvimini getirir
        var result = await asiService.HayvanAdinaGoreAsiTakvimiGetirAsync(userId, hayvanAdi, isAdmin);
        // Hayvan bulunamadıysa veya yetkisiz erişim engellendiyse servis hatasını döner
        if (!result.Succeeded)
        {
            // Servis katmanının döndüğü hata mesajını JSON olarak iletir
            return JsonSerializer.Serialize(new
            {
                // İşlemin başarısız olduğunu belirtir
                basarili = false,
                // Servisten dönen hata açıklaması
                hata = result.ErrorMessage
            }, JsonOptions);
        }

        // Başarılı sorgu sonucunda aşı takvimi verisini JSON formatında döner
        return JsonSerializer.Serialize(new
        {
            // İşlemin başarılı olduğunu belirtir
            basarili = true,
            // Geçmiş, yaklaşan ve gecikmiş aşıları içeren takvim DTO'su
            takvim = result.Data
        }, JsonOptions);
    }

    /// <summary>
    /// Araç 4 (Veri Yazan Araç): Giriş yapmış kullanıcının kendi evcil hayvanı adına 'Bekliyor'
    /// durumunda yeni bir randevu oluşturur. Çakışma, mesai dışı saat veya yetkisiz hayvan varsa
    /// servis katmanından dönen açık nedeni JSON olarak geri bildirir.
    /// </summary>
    // Bu metodu "randevu_olustur" adıyla bir MCP sunucu aracı olarak dışa açar
    [McpServerTool(Name = "randevu_olustur")]
    // LLM istemcisine aracın 'Bekliyor' durumunda randevu oluşturduğunu ve kural ihlallerini açıkladığını bildirir
    [Description("Giriş yapmış kullanıcının evcil hayvanı için 'Bekliyor' durumunda yeni bir randevu oluşturur. Çakışma veya kural ihlali varsa nedenini açıkça döner.")]
    // Yeni randevu kaydı oluşturan ve sonucu JSON olarak dönen MCP aracı
    public async Task<string> RandevuOlusturAsync(
        // Araç parametresi: Randevu alınacak, kullanıcıya ait evcil hayvanın adı
        [Description("Giriş yapmış kullanıcıya ait evcil hayvanın adı (ör. Pamuk).")] string hayvanAdi,
        // Araç parametresi: Seçilen hizmetin sayısal ID değeri
        [Description("Alınacak hizmetin ID değeri.")] int hizmetId,
        // Araç parametresi: Randevu alınacak veteriner hekimin sayısal ID değeri
        [Description("Randevu alınacak veteriner hekimin ID değeri.")] int veterinerId,
        // Araç parametresi: Randevunun tarih ve saati (metin olarak)
        [Description("Randevu tarih ve saati (ISO-8601 veya 'yyyy-MM-dd HH:mm', ör. '2026-12-25 10:30').")] string tarihSaat,
        // Araç parametresi: İsteğe bağlı olarak eklenebilecek hayvan sahibi notu
        [Description("İsteğe bağlı hayvan sahibi notu.")] string? notlar = null)
    {
        // Aktif oturumdaki kullanıcının kimliğini okur (Admin bayrağı burada kullanılmadığı için '_' ile atlanır)
        var (userId, _) = GetCurrentUser();
        // Oturum açmış bir kullanıcı yoksa randevu oluşturma işlemini engeller
        if (string.IsNullOrWhiteSpace(userId))
        {
            // Kimlik doğrulama gerektiğini belirten hata JSON'ı döner
            return JsonSerializer.Serialize(new
            {
                // İşlemin başarısız olduğunu belirtir
                basarili = false,
                // Kimlik doğrulaması zorunluluğunu bildiren hata metni
                hata = "Randevu oluşturmak için kimlik doğrulaması gereklidir."
            }, JsonOptions);
        }

        // AI istemcilerinin gönderebileceği yaygın tarih/saat formatlarını destekle
        // Kabul edilen olası tarih ve saat formatlarını bir dizi olarak tanımlar
        string[] formats =
        [
            // Yıl-Ay-Gün Saat:Dakika biçimi
            "yyyy-MM-dd HH:mm",
            // ISO-8601 T ayraçlı Saat:Dakika biçimi
            "yyyy-MM-ddTHH:mm",
            // ISO-8601 T ayraçlı saniyeli biçim
            "yyyy-MM-ddTHH:mm:ss",
            // Boşluk ayraçlı saniyeli biçim
            "yyyy-MM-dd HH:mm:ss",
            // Türkiye standartlarına uygun Gün.Ay.Yıl Saat:Dakika biçimi
            "dd.MM.yyyy HH:mm"
        ];

        // Gelen tarihSaat metnini önce tanımlı formatlarla, olmazsa genel DateTime.TryParse ile ayrıştırmayı dener
        if (!DateTime.TryParseExact(tarihSaat.Trim(), formats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsedDateTime) &&
            !DateTime.TryParse(tarihSaat, out parsedDateTime))
        {
            // Tarih/saat geçersizse örnek format gösteren bir hata JSON'ı döner
            return JsonSerializer.Serialize(new
            {
                // İşlemin başarısız olduğunu belirtir
                basarili = false,
                // Doğru tarih/saat formatı örneklerini içeren hata mesajı
                hata = "Tarih/saat formatı geçersiz. Örnek format: '2026-12-25 10:30' veya '2026-12-25T10:30'."
            }, JsonOptions);
        }

        // Ortak IRandevuService üzerinden sahiplik + çakışma + müsaitlik kontrolleri çalıştırılır
        // Tüm iş kurallarını doğrulayarak hayvan adına göre yeni randevuyu oluşturur
        var result = await randevuService.RandevuOlusturByHayvanAdiAsync(
            // Randevuyu oluşturan kullanıcının kimliği (sahiplik kontrolü için)
            userId,
            // Randevu alınacak hayvanın adı
            hayvanAdi,
            // Seçilen hizmetin kimliği
            hizmetId,
            // Seçilen veteriner hekimin kimliği
            veterinerId,
            // Ayrıştırılmış randevu tarih ve saati
            parsedDateTime,
            // İsteğe bağlı kullanıcı notu
            notlar);

        // Servis katmanında bir kural ihlali (çakışma, mesai dışı vb.) oluştuysa hatayı JSON olarak döner
        if (!result.Succeeded)
        {
            // Başarısız sonucu ve servisin bildirdiği nedeni JSON olarak serileştirir
            return JsonSerializer.Serialize(new
            {
                // İşlemin başarısız olduğunu belirtir
                basarili = false,
                // Çakışma veya kural ihlalinin ayrıntılı açıklaması
                hata = result.ErrorMessage
            }, JsonOptions);
        }

        // Randevu başarıyla oluşturulduğunda onay mesajı ve oluşturulan randevu bilgisini JSON olarak döner
        return JsonSerializer.Serialize(new
        {
            // İşlemin başarılı olduğunu belirtir
            basarili = true,
            // Randevunun 'Bekliyor' durumunda kaydedildiğini belirten bilgilendirme metni
            mesaj = "Randevu 'Bekliyor' durumunda başarıyla oluşturuldu. Klinik veya veteriner onayı beklenmektedir.",
            // Oluşturulan randevunun DTO detayları
            randevu = result.Data
        }, JsonOptions);
    }
}