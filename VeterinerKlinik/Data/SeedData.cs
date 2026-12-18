using Microsoft.AspNetCore.Identity; // RoleManager, UserManager ve IdentityRole sınıfları için
using Microsoft.EntityFrameworkCore; // MigrateAsync ve AnyAsync gibi EF Core asenkron uzantıları için
using VeterinerKlinik.Models; // Klinik, Hizmet, Veteriner, EvcilHayvan, AsiKaydi, Randevu modelleri için
using VeterinerKlinik.Security; // Sabit rol isimlerini içeren Roles sınıfı için

namespace VeterinerKlinik.Data; // Veri erişim ve başlangıç verisi ad alanı

/// <summary>
/// Uygulama ilk kez ayağa kalktığında gerekli rolleri, Admin hesabını ve
/// test/sunum için örnek klinik, hizmet, veteriner, evcil hayvan, aşı ve randevu
/// kayıtlarını otomatik oluşturan başlangıç (Seed) sınıfı.
/// </summary>
public static class SeedData
{
    /// <summary>
    /// Veritabanı migration'larını uygular ve başlangıç verilerini idempotent (tekrar çalışsa da
    /// kopya oluşturmayacak) şekilde yükler.
    /// </summary>
    public static async Task InitializeAsync(IServiceProvider serviceProvider)
    {
        // Program.cs'ten çağrıldığı için scoped servisleri (DbContext, UserManager vb.)
        // kendi bağımsız DI scope'u içinde çözüyoruz.
        using var scope = serviceProvider.CreateScope(); // Geçici bir DI kapsamı (scope) oluşturur ve metot bitince serbest bırakır
        var services = scope.ServiceProvider; // Kapsam içi servis sağlayıcıyı alır
        var context = services.GetRequiredService<ApplicationDbContext>(); // Veritabanı bağlamını DI konteynerinden çeker
        var roleManager = services.GetRequiredService<RoleManager<IdentityRole>>(); // Rol yönetim servisini DI'dan çeker
        var userManager = services.GetRequiredService<UserManager<ApplicationUser>>(); // Kullanıcı yönetim servisini DI'dan çeker
        var config = services.GetRequiredService<IConfiguration>(); // User Secrets ve appsettings ayarlarını okumak için IConfiguration alır
        var logger = services.GetRequiredService<ILoggerFactory>().CreateLogger("SeedData"); // Seed sürecini loglamak için logger oluşturur

        // Bekleyen tüm EF Core Code-First migration'larını otomatik uygular (tablo yoksa oluşturur).
        await context.Database.MigrateAsync();

        // 1. TEMEL ROLLERİN OLUŞTURULMASI (Admin, Veteriner, Uye)
        // Roles.All dizisindeki her bir temel rol adı üzerinde döner
        foreach (var role in Roles.All)
        {
            // İlgili rol veritabanında henüz yoksa kontrol eder
            if (!await roleManager.RoleExistsAsync(role))
            {
                // Eksik olan rolü AspNetRoles tablosuna ekler
                await roleManager.CreateAsync(new IdentityRole(role));
            }
        }

        // 2. ADMIN HESABININ OLUŞTURULMASI
        // Güvenlik gereği parola koda gömülmez; User Secrets veya ortam değişkeninden okunur.
        // Yapılandırmada SeedAdmin:Email tanımlıysa onu, yoksa varsayılan okul e-postasını kullanır
        var adminEmail = config["SeedAdmin:Email"] ?? "b241200024@sakarya.edu.tr";
        // Admin şifresini yapılandırmadan (User Secrets veya Environment Variable) okur
        var adminPassword = config["SeedAdmin:Password"];

        // Admin şifresi tanımlanmışsa Admin hesabını oluşturmayı/güncellemeyi dener
        if (!string.IsNullOrWhiteSpace(adminPassword))
        {
            // Admin kullanıcısının varlığını ve Admin rolünde olmasını garanti eder
            await EnsureUserAsync(
                userManager, // Kullanıcı yöneticisi
                adminEmail, // Admin e-posta adresi
                adminPassword, // Admin parolası
                "Sistem Yöneticisi", // Admin ad-soyad bilgisi
                "0500 000 00 00", // Admin telefon bilgisi
                Roles.Admin, // Atanacak rol (Admin)
                logger); // Hata/uyarı loglayıcı
        }
        else
        {
            // Admin şifresi yapılandırılmadıysa geliştiriciye konsolda uyarı logu yazar
            logger.LogWarning(
                "SeedAdmin:Password yapılandırılmadı. Admin hesabı oluşturmak için 'dotnet user-secrets set \"SeedAdmin:Password\" \"...\"' komutunu çalıştırın.");
        }

        // 3. ÖRNEK KLİNİK, HİZMET, VETERİNER, HAYVAN, AŞI VE RANDEVU VERİLERİ
        // Yalnızca veritabanında hiç klinik yoksa çalışır (tekrar çalıştırmada veri çoğaltmaz).
        if (!await context.Klinikler.AnyAsync())
        {
            // İlk örnek şube: Merkez Veteriner Kliniği nesnesini oluşturur
            var merkezKlinik = new Klinik
            {
                Ad = "PatiDost Merkez Veteriner Kliniği", // Klinik adı
                Adres = "Kemalpaşa Mah. Üniversite Cad. No:42 Serdivan/Sakarya", // Klinik açık adresi
                Telefon = "0264 555 10 20", // Klinik telefon numarası
                Eposta = "info@patidostvet.com", // Klinik iletişim e-postası
                AcilisSaati = new TimeOnly(9, 0), // Sabah 09:00 açılış saati
                KapanisSaati = new TimeOnly(18, 0), // Akşam 18:00 kapanış saati
                Aciklama = "Küçük hayvan, cerrahi, dermatoloji ve koruyucu hekimlik alanlarında tam donanımlı merkez klinik.", // Klinik tanıtım yazısı
                AktifMi = true // Kliniğin aktif olarak hizmet verdiğini belirtir
            };

            // İkinci örnek şube: Egzotik & Bakım Şubesi nesnesini oluşturur
            var egzotikKlinik = new Klinik
            {
                Ad = "PatiDost Egzotik & Bakım Şubesi", // İkinci şubenin adı
                Adres = "Arabacıalanı Mah. Çark Cad. No:118 Serdivan/Sakarya", // İkinci şubenin adresi
                Telefon = "0264 555 30 40", // İkinci şubenin telefonu
                Eposta = "egzotik@patidostvet.com", // İkinci şubenin e-postası
                AcilisSaati = new TimeOnly(9, 30), // Sabah 09:30 açılış saati
                KapanisSaati = new TimeOnly(18, 30), // Akşam 18:30 kapanış saati
                Aciklama = "Egzotik hayvanlar, diş sağlığı ve profesyonel bakım hizmetleri şubesi.", // İkinci şubenin açıklaması
                AktifMi = true // İkinci şubenin aktif olduğunu belirtir
            };

            // İki kliniği EF Core izleme listesine topluca ekler
            context.Klinikler.AddRange(merkezKlinik, egzotikKlinik);
            // Klinikleri veritabanına kaydeder (böylece otomatik artan Id değerleri oluşur)
            await context.SaveChangesAsync();

            // Kliniklere bağlı hizmet tanımları (her hizmetin süresi çakışma hesabında kullanılır)
            var hizmetler = new List<Hizmet>
            {
                // Merkez klinikte 30 dk / 650 TL Genel Muayene hizmeti
                new() { KlinikId = merkezKlinik.Id, Ad = "Genel Muayene", Aciklama = "Detaylı fiziksel muayene ve sağlık değerlendirmesi.", SureDakika = 30, Ucret = 650m, AktifMi = true },
                // Merkez klinikte 20 dk / 500 TL Aşı Uygulaması hizmeti
                new() { KlinikId = merkezKlinik.Id, Ad = "Aşı Uygulaması", Aciklama = "Kuduz, karma, lösemi vb. koruyucu aşı uygulaması.", SureDakika = 20, Ucret = 500m, AktifMi = true },
                // Merkez klinikte 90 dk / 3500 TL Kısırlaştırma Operasyonu hizmeti
                new() { KlinikId = merkezKlinik.Id, Ad = "Kısırlaştırma Operasyonu", Aciklama = "Genel anestezi altında steril kısırlaştırma cerrahisi.", SureDakika = 90, Ucret = 3500m, AktifMi = true },
                // Merkez klinikte 45 dk / 1600 TL Diş Temizliği hizmeti
                new() { KlinikId = merkezKlinik.Id, Ad = "Diş Temizliği (Detertraj)", Aciklama = "Ultrasonik diş taşı temizliği ve ağız bakımı.", SureDakika = 45, Ucret = 1600m, AktifMi = true },
                // Merkez klinikte 60 dk / 900 TL Tıraş ve Bakım hizmeti
                new() { KlinikId = merkezKlinik.Id, Ad = "Tıraş ve Bakım", Aciklama = "Hijyenik tıraş, tırnak kesimi ve kulak temizliği.", SureDakika = 60, Ucret = 900m, AktifMi = true },
                // Egzotik şubede 40 dk / 850 TL Egzotik Hayvan Muayenesi hizmeti
                new() { KlinikId = egzotikKlinik.Id, Ad = "Egzotik Hayvan Muayenesi", Aciklama = "Kuş, tavşan, hamster ve sürüngenlere özel uzman muayene.", SureDakika = 40, Ucret = 850m, AktifMi = true },
                // Egzotik şubede 30 dk / 950 TL Dermatoloji & Alerji Testi hizmeti
                new() { KlinikId = egzotikKlinik.Id, Ad = "Dermatoloji & Alerji Testi", Aciklama = "Deri kazıntısı, mantar ve alerji incelemesi.", SureDakika = 30, Ucret = 950m, AktifMi = true }
            };

            // Tüm örnek hizmetleri Hizmetler tablosuna ekler
            context.Hizmetler.AddRange(hizmetler);
            // Hizmetleri veritabanına kaydeder ve Id'lerini oluşturur
            await context.SaveChangesAsync();

            // Veteriner hekimlerin sisteme giriş yapabilmesi için Identity hesapları oluşturulur
            // Demo veteriner parolasını yapılandırmadan okur
            var vetPassword = config["SeedDemo:VeterinerPassword"];
            ApplicationUser? vetUser1 = null; // Dr. Ayşe'nin olası Identity hesabı
            ApplicationUser? vetUser2 = null; // Dr. Mehmet'in olası Identity hesabı
            ApplicationUser? vetUser3 = null; // Dr. Zeynep'in olası Identity hesabı

            // Demo veteriner parolası tanımlıysa 3 hekim için Veteriner rolünde hesap oluşturur
            if (!string.IsNullOrWhiteSpace(vetPassword))
            {
                // Dr. Ayşe Yılmaz için Identity kullanıcı hesabı oluşturur/doğrular
                vetUser1 = await EnsureUserAsync(userManager, "dr.ayse@patidostvet.com", vetPassword, "Dr. Ayşe Yılmaz", "0532 100 20 30", Roles.Veteriner, logger);
                // Dr. Mehmet Kaya için Identity kullanıcı hesabı oluşturur/doğrular
                vetUser2 = await EnsureUserAsync(userManager, "dr.mehmet@patidostvet.com", vetPassword, "Dr. Mehmet Kaya", "0533 200 30 40", Roles.Veteriner, logger);
                // Dr. Zeynep Demir için Identity kullanıcı hesabı oluşturur/doğrular
                vetUser3 = await EnsureUserAsync(userManager, "dr.zeynep@patidostvet.com", vetPassword, "Dr. Zeynep Demir", "0534 300 40 50", Roles.Veteriner, logger);
            }

            // Veteriner profil kayıtları (UserId ile Identity hesabına bağlanır)
            var vet1 = new Veteriner
            {
                KlinikId = merkezKlinik.Id, // Merkez kliniğe atanır
                UserId = vetUser1?.Id, // Identity hesabı oluşturulduysa onun Id'sine bağlanır
                AdSoyad = "Ayşe Yılmaz", // Hekimin adı soyadı
                Unvan = "Uzm. Vet. Hek.", // Mesleki unvanı
                UzmanlikAlani = "Küçük Hayvan & İç Hastalıkları", // Uzmanlık alanı
                Biyografi = "10 yılı aşkın deneyimiyle kedi ve köpek iç hastalıkları ile koruyucu aşı programları uzmanı.", // Özgeçmiş açıklaması
                AktifMi = true // Aktif görevde
            };

            // İkinci veteriner profili: Op. Vet. Hek. Mehmet Kaya
            var vet2 = new Veteriner
            {
                KlinikId = merkezKlinik.Id, // Merkez kliniğe atanır
                UserId = vetUser2?.Id, // Varsa Identity hesabına bağlanır
                AdSoyad = "Mehmet Kaya", // Hekimin adı soyadı
                Unvan = "Op. Vet. Hek.", // Mesleki unvanı
                UzmanlikAlani = "Cerrahi & Diş Sağlığı", // Uzmanlık alanı
                Biyografi = "Yumuşak doku cerrahisi, kısırlaştırma operasyonları ve veteriner diş hekimliği uzmanı.", // Özgeçmiş açıklaması
                AktifMi = true // Aktif görevde
            };

            // Üçüncü veteriner profili: Uzm. Vet. Hek. Zeynep Demir
            var vet3 = new Veteriner
            {
                KlinikId = egzotikKlinik.Id, // Egzotik & Bakım şubesine atanır
                UserId = vetUser3?.Id, // Varsa Identity hesabına bağlanır
                AdSoyad = "Zeynep Demir", // Hekimin adı soyadı
                Unvan = "Uzm. Vet. Hek.", // Mesleki unvanı
                UzmanlikAlani = "Egzotik Hayvan & Dermatoloji", // Uzmanlık alanı
                Biyografi = "Kuş, kemirgen ve egzotik türler ile dermatolojik hastalıklarda uzmanlaşmıştır.", // Özgeçmiş açıklaması
                AktifMi = true // Aktif görevde
            };

            // Üç veteriner profilini veritabanına ekler
            context.Veterinerler.AddRange(vet1, vet2, vet3);
            // Veteriner kayıtlarını kaydeder ve Id'lerini üretir
            await context.SaveChangesAsync();

            // Hangi hekimin hangi hizmetleri verebileceği ara tabloya (VeterinerHizmetler) eklenir
            context.VeterinerHizmetler.AddRange(
                new VeterinerHizmet { VeterinerId = vet1.Id, HizmetId = hizmetler[0].Id }, // Dr. Ayşe -> Genel Muayene
                new VeterinerHizmet { VeterinerId = vet1.Id, HizmetId = hizmetler[1].Id }, // Dr. Ayşe -> Aşı Uygulaması
                new VeterinerHizmet { VeterinerId = vet1.Id, HizmetId = hizmetler[4].Id }, // Dr. Ayşe -> Tıraş ve Bakım
                new VeterinerHizmet { VeterinerId = vet2.Id, HizmetId = hizmetler[0].Id }, // Dr. Mehmet -> Genel Muayene
                new VeterinerHizmet { VeterinerId = vet2.Id, HizmetId = hizmetler[2].Id }, // Dr. Mehmet -> Kısırlaştırma Operasyonu
                new VeterinerHizmet { VeterinerId = vet2.Id, HizmetId = hizmetler[3].Id }, // Dr. Mehmet -> Diş Temizliği
                new VeterinerHizmet { VeterinerId = vet3.Id, HizmetId = hizmetler[1].Id }, // Dr. Zeynep -> Aşı Uygulaması
                new VeterinerHizmet { VeterinerId = vet3.Id, HizmetId = hizmetler[5].Id }, // Dr. Zeynep -> Egzotik Hayvan Muayenesi
                new VeterinerHizmet { VeterinerId = vet3.Id, HizmetId = hizmetler[6].Id } // Dr. Zeynep -> Dermatoloji & Alerji Testi
            );

            // Hekimlerin haftalık çalışma günleri ve saat aralıkları (Pazartesi - Cumartesi)
            var workDays = new[]
            {
                DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, // Pazartesi, Salı, Çarşamba
                DayOfWeek.Thursday, DayOfWeek.Friday, DayOfWeek.Saturday // Perşembe, Cuma, Cumartesi
            };

            // Belirlenen her çalışma günü için hekimlerin müsaitlik dilimlerini ekler
            foreach (var day in workDays)
            {
                // Dr. Ayşe için 09:00 - 17:00 müsaitlik kaydı ekler
                context.VeterinerMusaitlikler.Add(new VeterinerMusaitlik
                {
                    VeterinerId = vet1.Id, // Dr. Ayşe Id
                    Gun = day, // Haftanın ilgili günü
                    BaslangicSaati = new TimeOnly(9, 0), // Mesai başlangıcı 09:00
                    BitisSaati = new TimeOnly(17, 0), // Mesai bitişi 17:00
                    AktifMi = true // Müsaitlik dilimi aktif
                });

                // Dr. Mehmet için 10:00 - 18:00 müsaitlik kaydı ekler
                context.VeterinerMusaitlikler.Add(new VeterinerMusaitlik
                {
                    VeterinerId = vet2.Id, // Dr. Mehmet Id
                    Gun = day, // Haftanın ilgili günü
                    BaslangicSaati = new TimeOnly(10, 0), // Mesai başlangıcı 10:00
                    BitisSaati = new TimeOnly(18, 0), // Mesai bitişi 18:00
                    AktifMi = true // Müsaitlik dilimi aktif
                });

                // Dr. Zeynep hafta içi (Pazartesi-Cuma) çalışır
                if (day != DayOfWeek.Saturday)
                {
                    // Dr. Zeynep için Cumartesi hariç 09:30 - 18:00 müsaitlik kaydı ekler
                    context.VeterinerMusaitlikler.Add(new VeterinerMusaitlik
                    {
                        VeterinerId = vet3.Id, // Dr. Zeynep Id
                        Gun = day, // Hafta içi günü
                        BaslangicSaati = new TimeOnly(9, 30), // Mesai başlangıcı 09:30
                        BitisSaati = new TimeOnly(18, 0), // Mesai bitişi 18:00
                        AktifMi = true // Müsaitlik dilimi aktif
                    });
                }
            }

            // Veteriner-Hizmet eşleşmelerini ve haftalık müsaitlik kayıtlarını veritabanına kaydeder
            await context.SaveChangesAsync();

            // Örnek hayvan sahibi (Uye) hesabı, evcil hayvanları (Pamuk, Karabaş), aşıları ve randevuları
            // Demo üye parolasını yapılandırmadan okur
            var uyePassword = config["SeedDemo:UyePassword"];
            // Demo üye parolası tanımlanmışsa örnek üye, hayvan, aşı ve randevu kayıtlarını oluşturur
            if (!string.IsNullOrWhiteSpace(uyePassword))
            {
                // Örnek hayvan sahibi (Ali Veli) hesabını Uye rolüyle oluşturur/doğrular
                var uye = await EnsureUserAsync(
                    userManager, // Kullanıcı yöneticisi
                    "uye@patidostvet.com", // Demo üye e-postası
                    uyePassword, // Demo üye şifresi
                    "Ali Veli", // Demo üye adı soyadı
                    "0545 400 50 60", // Demo üye telefon numarası
                    Roles.Uye, // Atanacak rol (Uye)
                    logger); // Loglayıcı

                // Üye başarıyla elde edildiyse ve veritabanında henüz hiç evcil hayvan yoksa devam eder
                if (uye != null && !await context.EvcilHayvanlar.AnyAsync())
                {
                    // İlk örnek evcil hayvan: Pamuk (Kedi)
                    var pamuk = new EvcilHayvan
                    {
                        SahipId = uye.Id, // Sahibi Ali Veli
                        Ad = "Pamuk", // Hayvanın adı
                        Tur = "Kedi", // Hayvanın türü
                        Irk = "British Shorthair", // Hayvanın ırkı
                        DogumTarihi = DateOnly.FromDateTime(DateTime.Today.AddYears(-2).AddMonths(-3)), // Bugünden 2 yıl 3 ay önce doğmuş
                        KiloKg = 4.25m, // Ağırlık 4.25 kg
                        Cinsiyet = "Dişi", // Cinsiyeti
                        Notlar = "Sakin mizaçlı, tavuk alerjisi yok." // Sahip/klinik notu
                    };

                    // İkinci örnek evcil hayvan: Karabaş (Köpek)
                    var karabas = new EvcilHayvan
                    {
                        SahipId = uye.Id, // Sahibi Ali Veli
                        Ad = "Karabaş", // Hayvanın adı
                        Tur = "Köpek", // Hayvanın türü
                        Irk = "Golden Retriever", // Hayvanın ırkı
                        DogumTarihi = DateOnly.FromDateTime(DateTime.Today.AddYears(-3).AddMonths(-6)), // Bugünden 3 yıl 6 ay önce doğmuş
                        KiloKg = 28.50m, // Ağırlık 28.50 kg
                        Cinsiyet = "Erkek", // Cinsiyeti
                        Notlar = "Çok enerjik, düzenli yürüyüş yapıyor." // Sahip/klinik notu
                    };

                    // İki evcil hayvanı veritabanına ekler
                    context.EvcilHayvanlar.AddRange(pamuk, karabas);
                    // Evcil hayvanları kaydeder ve Id'lerini oluşturur
                    await context.SaveChangesAsync();

                    // Örnek aşı kayıtları (MCP'de "Pamuk'un bir sonraki aşısı ne zaman?" sorgusuna yanıt verir)
                    context.AsiKayitlari.AddRange(
                        new AsiKaydi
                        {
                            EvcilHayvanId = pamuk.Id, // Pamuk'a ait aşı kaydı
                            AsiAdi = "Kuduz Aşısı", // Aşının adı
                            YapildigiTarih = DateOnly.FromDateTime(DateTime.Today.AddMonths(-11)), // 11 ay önce yapılmış
                            SonrakiDozTarihi = DateOnly.FromDateTime(DateTime.Today.AddDays(25)), // 25 gün sonra rapel dozu yaklaşıyor
                            VeterinerAdi = "Uzm. Vet. Hek. Ayşe Yılmaz", // Aşıyı uygulayan hekim
                            Notlar = "Yan etki gözlenmedi." // Aşı notu
                        },
                        new AsiKaydi
                        {
                            EvcilHayvanId = pamuk.Id, // Pamuk'a ait ikinci aşı kaydı
                            AsiAdi = "Karma Aşı (FVRCP)", // Kedi karma aşısı
                            YapildigiTarih = DateOnly.FromDateTime(DateTime.Today.AddMonths(-6)), // 6 ay önce yapılmış
                            SonrakiDozTarihi = DateOnly.FromDateTime(DateTime.Today.AddMonths(6)), // 6 ay sonra sonraki doz
                            VeterinerAdi = "Uzm. Vet. Hek. Ayşe Yılmaz", // Uygulayan hekim
                            Notlar = "Yıllık rapel planlandı." // Aşı notu
                        },
                        new AsiKaydi
                        {
                            EvcilHayvanId = karabas.Id, // Karabaş'a ait aşı kaydı
                            AsiAdi = "Karma Aşı (DHPPi+L)", // Köpek karma aşısı
                            YapildigiTarih = DateOnly.FromDateTime(DateTime.Today.AddMonths(-10)), // 10 ay önce yapılmış
                            SonrakiDozTarihi = DateOnly.FromDateTime(DateTime.Today.AddMonths(2)), // 2 ay sonra sonraki doz
                            VeterinerAdi = "Uzm. Vet. Hek. Ayşe Yılmaz" // Uygulayan hekim
                        }
                    );

                    // Raporlama ve muayene notu örneği için biri geçmiş tamamlanmış, biri gelecek onaylı randevu
                    // 7 gün önce saat 11:00 için geçmiş randevu zamanı hesaplar
                    var gecmisTarih = DateTime.Today.AddDays(-7).AddHours(11);
                    // Bugünden en az 2 gün sonraki ilk Pazartesi saat 10:00 için gelecek randevu zamanı hesaplar
                    var gelecekTarih = NextWeekday(DateTime.Today.AddDays(2), DayOfWeek.Monday).AddHours(10);

                    // Örnek geçmiş ve gelecek randevuları veritabanına ekler
                    context.Randevular.AddRange(
                        new Randevu
                        {
                            EvcilHayvanId = pamuk.Id, // Pamuk'un geçmiş randevusu
                            HizmetId = hizmetler[0].Id, // Genel Muayene hizmeti
                            VeterinerId = vet1.Id, // Dr. Ayşe Yılmaz
                            BaslangicZamani = gecmisTarih, // Randevu başlangıç tarih/saati
                            BitisZamani = gecmisTarih.AddMinutes(hizmetler[0].SureDakika), // Hizmet süresi eklenerek hesaplanan bitiş zamanı
                            SureDakika = hizmetler[0].SureDakika, // Randevu anındaki hizmet süresi (30 dk)
                            Ucret = hizmetler[0].Ucret, // Randevu anındaki hizmet ücreti (650 TL)
                            Durum = RandevuDurumu.Tamamlandi, // Tamamlanmış randevu durumu
                            SahipNotu = "Rutin yıllık kontrol.", // Hayvan sahibinin randevu notu
                            MuayeneNotu = "Genel sağlık durumu çok iyi. Ateş 38.4°C, kalp ve solunum sesleri normal. 1 ay içinde kuduz rapeli önerildi." // Veteriner muayene bulgusu
                        },
                        new Randevu
                        {
                            EvcilHayvanId = karabas.Id, // Karabaş'ın gelecek randevusu
                            HizmetId = hizmetler[3].Id, // Diş Temizliği (Detertraj) hizmeti
                            VeterinerId = vet2.Id, // Dr. Mehmet Kaya
                            BaslangicZamani = gelecekTarih, // Gelecek Pazartesi saat 10:00
                            BitisZamani = gelecekTarih.AddMinutes(hizmetler[3].SureDakika), // 45 dk eklenerek hesaplanan bitiş zamanı
                            SureDakika = hizmetler[3].SureDakika, // Hizmet süresi (45 dk)
                            Ucret = hizmetler[3].Ucret, // Hizmet ücreti (1600 TL)
                            Durum = RandevuDurumu.Onaylandi, // Onaylı gelecek randevu durumu
                            SahipNotu = "Diş taşı kontrolü ve temizliği." // Hayvan sahibinin randevu notu
                        }
                    );

                    // Aşı kayıtlarını ve randevuları veritabanına kaydeder
                    await context.SaveChangesAsync();
                }
            }
        }
    }

    /// <summary>
    /// Verilen başlangıç tarihinden sonraki ilk hedef haftanın gününü (ör. ilk Pazartesi) hesaplar.
    /// </summary>
    private static DateTime NextWeekday(DateTime start, DayOfWeek targetDay)
    {
        // Hedef gün ile başlangıç günü arasındaki gün farkını mod 7 ile 0..6 aralığında hesaplar
        var daysUntil = ((int)targetDay - (int)start.DayOfWeek + 7) % 7;
        // Eğer aynı güne denk geldiyse (0) 7 gün ekleyerek gelecek haftaya, değilse fark kadar ileriye alır
        return start.AddDays(daysUntil == 0 ? 7 : daysUntil);
    }

    /// <summary>
    /// Belirtilen e-posta ile kullanıcı yoksa oluşturur ve ilgili role atanmış olmasını garanti eder.
    /// </summary>
    private static async Task<ApplicationUser?> EnsureUserAsync(
        UserManager<ApplicationUser> userManager, // Identity kullanıcı yönetim servisi
        string email, // Aranacak/oluşturulacak kullanıcının e-postası
        string password, // Yeni oluşturulacaksa atanacak parola
        string fullName, // Kullanıcının ad-soyad bilgisi
        string phone, // Kullanıcının telefon numarası
        string role, // Kullanıcının sahip olması gereken rol adı
        ILogger logger) // Hata durumunda log yazacak logger nesnesi
    {
        // E-posta adresine göre mevcut kullanıcıyı veritabanında arar
        var user = await userManager.FindByEmailAsync(email);
        // Kullanıcı henüz veritabanında yoksa yeni kullanıcı oluşturur
        if (user == null)
        {
            // Yeni ApplicationUser nesnesini başlatır
            user = new ApplicationUser
            {
                UserName = email, // Kullanıcı adı olarak e-posta adresi kullanılır
                Email = email, // E-posta alanı
                EmailConfirmed = true, // Seed hesapları doğrudan onaylı kabul edilir
                AdSoyad = fullName, // Ad soyad alanı
                Telefon = phone, // Telefon alanı
                KayitTarihi = DateTime.UtcNow // Kayıt zaman damgası (UTC)
            };

            // Kullanıcıyı parolası hash'lenerek veritabanına kaydeder
            var createResult = await userManager.CreateAsync(user, password);
            // Kullanıcı oluşturma başarısız olduysa hataları loglayıp null döner
            if (!createResult.Succeeded)
            {
                // Identity doğrulama hatalarını virgülle birleştirip hata logu olarak yazar
                logger.LogError("Kullanıcı oluşturulamadı ({Email}): {Errors}",
                    email, string.Join(", ", createResult.Errors.Select(e => e.Description)));
                return null; // Başarısız işlemde null döndürür
            }
        }

        // Kullanıcının belirtilen rolde olup olmadığını kontrol eder; değilse role ekler
        if (!await userManager.IsInRoleAsync(user, role))
        {
            await userManager.AddToRoleAsync(user, role); // Kullanıcıyı hedef role atar
        }

        // Oluşturulan veya zaten mevcut olan kullanıcı nesnesini döndürür
        return user;
    }
}
