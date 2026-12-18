// ============================================================================
// Program.cs — Uygulamanın Giriş Noktası ve Dependency Injection (DI) Kurulumu
// ============================================================================
// Bu dosya ASP.NET Core uygulamasının tüm yapı taşlarını (Veritabanı, Identity,
// Kimlik Doğrulama, Ortak Servis Katmanı, MVC, REST API ve MCP Sunucusu)
// kaydeder ve HTTP istek hattını (middleware pipeline) sırasıyla tanımlar.

using Microsoft.AspNetCore.Authentication; // Özel kimlik doğrulama şemaları (AuthenticationSchemeOptions) için
using Microsoft.AspNetCore.Identity; // ASP.NET Core Identity (kullanıcı, rol ve oturum yönetimi) için
using Microsoft.EntityFrameworkCore; // Entity Framework Core veritabanı yapılandırması ve UseSqlite uzantısı için
using ModelContextProtocol.AspNetCore; // Resmî MCP (Model Context Protocol) ASP.NET Core sunucu SDK'sı için
using VeterinerKlinik.Data; // ApplicationDbContext ve SeedData sınıflarına erişim için
using VeterinerKlinik.Models; // ApplicationUser ve diğer domain modellerine erişim için
using VeterinerKlinik.Security; // McpTokenDefaults ve McpTokenAuthenticationHandler güvenlik sınıfları için
using VeterinerKlinik.Services.Implementations; // Servis arayüzlerinin somut (concrete) uygulamaları için
using VeterinerKlinik.Services.Interfaces; // İş mantığı servis arayüzleri (IKlinikService vb.) için

// Web uygulamasını yapılandırmak için standart ASP.NET Core builder nesnesini başlatır (yapılandırma, DI, loglama)
var builder = WebApplication.CreateBuilder(args);

// ----------------------------------------------------------------------------
// 1. VERİTABANI YAPILANDIRMASI (EF Core + SQLite)
// ----------------------------------------------------------------------------
// Güvenlik kuralı gereği bağlantı dizesi kaynak kodda veya appsettings.json'da
// açık metin olarak tutulmaz; User Secrets veya ortam değişkenlerinden okunur.
// Yapılandırmadaki "ConnectionStrings:DefaultConnection" değerini okur
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
// Bağlantı dizesi boş, null veya yalnızca boşluk karakterlerinden oluşuyorsa kontrol eder
if (string.IsNullOrWhiteSpace(connectionString))
{
    // Bağlantı dizesi eksikse uygulamayı başlatmayı durdurur ve geliştiriciye açıklayıcı hata fırlatır
    throw new InvalidOperationException(
        "ConnectionStrings:DefaultConnection yapılandırılmamış! " +
        "Lütfen 'dotnet user-secrets set \"ConnectionStrings:DefaultConnection\" \"Data Source=veteriner.db\"' komutunu çalıştırın veya ortam değişkeni tanımlayın.");
}

// ApplicationDbContext, EF Core'un SQLite sağlayıcısı ile DI konteynerine eklenir.
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    // DbContext'in belirtilen bağlantı dizesiyle SQLite veritabanına bağlanmasını yapılandırır
    options.UseSqlite(connectionString));

// ----------------------------------------------------------------------------
// 2. KİMLİK DOĞRULAMA VE ROLLER (ASP.NET Core Identity)
// ----------------------------------------------------------------------------
// Ödev gereksinimindeki Admin parolası ("sau") 3 karakterli ve sade olduğu için
// parola politikası bu parolayı kabul edecek şekilde esnetilmiştir.
// ApplicationUser ve IdentityRole tipleriyle Identity sistemini DI konteynerine kaydeder
builder.Services.AddIdentity<ApplicationUser, IdentityRole>(options =>
{
    options.Password.RequiredLength = 3;            // En az 3 karakter ("sau" için)
    options.Password.RequireDigit = false;          // Rakam zorunlu değil
    options.Password.RequireLowercase = false;      // Küçük harf zorunlu değil
    options.Password.RequireUppercase = false;      // Büyük harf zorunlu değil
    options.Password.RequireNonAlphanumeric = false;// Özel karakter zorunlu değil
    options.User.RequireUniqueEmail = true;         // Her e-posta adresi tekil olmalı
    options.SignIn.RequireConfirmedAccount = false; // E-posta onayı gerektirmeden giriş
})
.AddEntityFrameworkStores<ApplicationDbContext>()   // Kullanıcı ve roller EF Core üzerinden saklanır
.AddDefaultTokenProviders();                        // Şifre sıfırlama vb. için token üreticiler

// Tarayıcı tabanlı MVC oturum çerezlerinin (Cookie) davranışları ayarlanır.
builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Account/Login"; // Kimliği doğrulanmamış MVC kullanıcılarının yönlendirileceği giriş yolu
    options.LogoutPath = "/Account/Logout"; // Çıkış işlemi için kullanılacak varsayılan yol
    options.AccessDeniedPath = "/Account/AccessDenied"; // Yetkisiz erişim durumunda yönlendirilecek hata yolu
    options.SlidingExpiration = true;               // Kullanıcı aktif oldukça oturum süresi uzar
    options.ExpireTimeSpan = TimeSpan.FromDays(7);  // Oturum çerezi 7 gün geçerlidir

    // Kritik ayrım: MVC sayfalarında yetkisiz istek Login sayfasına yönlendirilirken,
    // /api ve /mcp uçlarında HTML yönlendirmesi (302) yerine doğru HTTP kodu (401/403) dönülür.
    // Giriş sayfasına yönlendirme olayını özelleştirir
    options.Events.OnRedirectToLogin = ctx =>
    {
        // İstek yolu /api veya /mcp ile başlıyorsa (programatik istemci isteği ise)
        if (ctx.Request.Path.StartsWithSegments("/api") || ctx.Request.Path.StartsWithSegments("/mcp"))
        {
            // Yönlendirme yerine doğrudan 401 Unauthorized HTTP durum kodu döndürür
            ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
            // Asenkron olay işleyicisini başarıyla sonlandırır
            return Task.CompletedTask;
        }
        // Normal MVC tarayıcı isteği ise kullanıcıyı Login sayfasına yönlendirir
        ctx.Response.Redirect(ctx.RedirectUri);
        // Asenkron olay işleyicisini sonlandırır
        return Task.CompletedTask;
    };
    // Yetkisiz (Access Denied) yönlendirme olayını özelleştirir
    options.Events.OnRedirectToAccessDenied = ctx =>
    {
        // İstek yolu /api veya /mcp ile başlıyorsa
        if (ctx.Request.Path.StartsWithSegments("/api") || ctx.Request.Path.StartsWithSegments("/mcp"))
        {
            // Yönlendirme yerine doğrudan 403 Forbidden HTTP durum kodu döndürür
            ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
            // Asenkron olay işleyicisini sonlandırır
            return Task.CompletedTask;
        }
        // Normal MVC tarayıcı isteği ise AccessDenied sayfasına yönlendirir
        ctx.Response.Redirect(ctx.RedirectUri);
        // Asenkron olay işleyicisini sonlandırır
        return Task.CompletedTask;
    };
});

// ----------------------------------------------------------------------------
// 3. MCP & REST API İÇİN KİŞİSEL BEARER TOKEN KİMLİK DOĞRULAMASI
// ----------------------------------------------------------------------------
// MCP istemcileri (MCP Inspector, Claude Desktop, VS Code) tarayıcı çerezi yerine
// "Authorization: Bearer <token>" başlığı kullanır. Özel handler burada kaydedilir.
// Kimlik doğrulama yapılandırıcısına ek şema tanımlamak için çağrılır
builder.Services.AddAuthentication()
    // McpTokenAuthenticationHandler sınıfını özel "McpBearer" şeması olarak kaydeder
    .AddScheme<AuthenticationSchemeOptions, McpTokenAuthenticationHandler>(
        McpTokenDefaults.AuthenticationScheme, _ => { }); // Ek şema seçeneği gerekmediği için boş yapılandırma lambda'sı

// Birleşik yetkilendirme politikası: İstek hem tarayıcı çereziyle (Identity Cookie)
// hem de kişisel MCP Bearer Token ile doğrulanabilir.
builder.Services.AddAuthorization(options =>
{
    // "CookieOrMcpBearer" adlı birleşik yetkilendirme politikasını ekler
    options.AddPolicy(McpTokenDefaults.CombinedPolicy, policy =>
    {
        // Bu politika altında kabul edilecek iki kimlik doğrulama şemasını belirtir
        policy.AddAuthenticationSchemes(
            IdentityConstants.ApplicationScheme, // 1. Tarayıcı Identity Cookie şeması
            McpTokenDefaults.AuthenticationScheme); // 2. Kişisel MCP Bearer Token şeması
        // İki şemadan herhangi biriyle kimliği doğrulanmış bir kullanıcı şartı koyar
        policy.RequireAuthenticatedUser();
    });
});

// ----------------------------------------------------------------------------
// 4. ORTAK SERVİS KATMANI (SERVICE LAYER) KAYITLARI
// ----------------------------------------------------------------------------
// Mimari Kural: Tüm iş kuralları bu servislerde yer alır.
// MVC Controller'ları, REST API Controller'ları ve MCP Araçları aynı arayüzleri
// (Scoped yaşam döngüsüyle = her HTTP isteği başına 1 örnek) tüketir.
builder.Services.AddHttpContextAccessor(); // MCP araçlarından HttpContext.User okumak için
builder.Services.AddScoped<IKlinikService, KlinikService>(); // Klinik CRUD ve sorgulama servisini Scoped olarak kaydeder
builder.Services.AddScoped<IHizmetService, HizmetService>(); // Hizmet yönetimi servisini Scoped olarak kaydeder
builder.Services.AddScoped<IVeterinerService, VeterinerService>(); // Veteriner ve müsaitlik servisini Scoped olarak kaydeder
builder.Services.AddScoped<IEvcilHayvanService, EvcilHayvanService>(); // Evcil hayvan kayıt ve sahiplik servisini Scoped olarak kaydeder
builder.Services.AddScoped<IAsiService, AsiService>(); // Aşı takibi ve yaklaşan aşı servisini Scoped olarak kaydeder
builder.Services.AddScoped<IRandevuService, RandevuService>(); // Randevu oluşturma, çakışma kontrolü ve durum yönetimi servisini kaydeder
builder.Services.AddScoped<IRaporService, RaporService>(); // İstatistik ve özet raporlama servisini Scoped olarak kaydeder
builder.Services.AddScoped<IMcpTokenService, McpTokenService>(); // Kişisel MCP token üretme ve sıfırlama servisini kaydeder

// MVC View + REST API Controller desteği
builder.Services.AddControllersWithViews(); // Hem Razor View dönen MVC Controller'larını hem API Controller'larını etkinleştirir

// ----------------------------------------------------------------------------
// 5. RESMÎ MCP (MODEL CONTEXT PROTOCOL) SUNUCUSU
// ----------------------------------------------------------------------------
// ModelContextProtocol.AspNetCore SDK ile Streamable HTTP üzerinden MCP sunucusu kurulur.
// WithToolsFromAssembly(): [McpServerToolType] ile işaretli sınıflardaki araçları otomatik keşfeder.
builder.Services.AddMcpServer() // MCP sunucu çekirdek servislerini DI konteynerine ekler
    .WithHttpTransport() // HTTP (Streamable HTTP) aktarım protokolünü etkinleştirir
    .WithToolsFromAssembly(); // Mevcut derlemedeki tüm MCP araç sınıflarını tarayıp kaydeder

// Tüm servis ve yapılandırma kayıtlarını tamamlayarak çalışır WebApplication örneğini oluşturur
var app = builder.Build();

// ----------------------------------------------------------------------------
// 6. BAŞLANGIÇTA VERİTABANI MIGRATION VE SEED DATA ÇALIŞTIRMA
// ----------------------------------------------------------------------------
// Uygulama her ayağa kalktığında bekleyen EF Core migration'ları uygular
// ve roller/Admin/örnek veriler eksikse otomatik olarak veritabanına ekler.
await SeedData.InitializeAsync(app.Services); // Migration ve başlangıç verisi yüklemesini asenkron olarak çalıştırır

// ----------------------------------------------------------------------------
// 7. HTTP MIDDLEWARE PIPELINE (Sıralama Kritiktir!)
// ----------------------------------------------------------------------------
// Uygulama Development (Geliştirme) ortamında çalışmıyorsa üretim güvenlik katmanlarını ekler
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error"); // Üretim ortamında dostça hata sayfası
    app.UseHsts();                          // Tarayıcıları HTTPS kullanmaya zorlar
}

app.UseHttpsRedirection();  // HTTP isteklerini HTTPS'e yönlendirir
app.UseStaticFiles();       // wwwroot altındaki CSS, JS ve yüklenen hayvan fotoğraflarını sunar
app.UseRouting();           // URL eşleştirme (Endpoint Routing)

app.UseAuthentication();    // Kimlik doğrulama: İsteği yapan kullanıcı kim?
app.UseAuthorization();     // Yetkilendirme: Bu kullanıcının ilgili kaynağa izni var mı?

// MCP sunucu ucu (/mcp): Mutlaka kimlik doğrulaması (Cookie veya Bearer Token) gerektirir.
app.MapMcp("/mcp").RequireAuthorization(McpTokenDefaults.CombinedPolicy); // /mcp yolunu MCP sunucusuna bağlar ve birleşik politikayı zorunlu kılar

// Admin Area yönlendirmesi (ör. /Admin/Dashboard/Index, /Admin/Klinikler/Create)
app.MapControllerRoute(
    name: "areas", // Area rota tanımının benzersiz adı
    pattern: "{area:exists}/{controller=Dashboard}/{action=Index}/{id?}"); // Mevcut Area'lar için URL şablonu

// Varsayılan MVC yönlendirmesi (ör. /Home/Index, /Randevular/Create)
app.MapControllerRoute(
    name: "default", // Varsayılan MVC rota tanımının adı
    pattern: "{controller=Home}/{action=Index}/{id?}"); // Standart Controller/Action/Id URL şablonu

// Uygulamayı başlatır ve gelen HTTP isteklerini dinlemeye başlar
app.Run();
