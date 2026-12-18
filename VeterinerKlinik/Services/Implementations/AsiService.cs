// Entity Framework Core uzanti metotlarini (Include, AsNoTracking, ToListAsync vb.) dahil eder.
using Microsoft.EntityFrameworkCore;
// Uygulama veritabani baglami (ApplicationDbContext) ad alanini dahil eder.
using VeterinerKlinik.Data;
// HayvanAsiTakvimiDto ve AsiKaydiDto gibi DTO siniflarini dahil eder.
using VeterinerKlinik.DTOs;
// Ortak servis sonuc modeli (ServiceResult) ad alanini dahil eder.
using VeterinerKlinik.DTOs.Common;
// AsiKaydi ve EvcilHayvan gibi veritabani varlik modellerini dahil eder.
using VeterinerKlinik.Models;
// IAsiService arayuzunu dahil eder.
using VeterinerKlinik.Services.Interfaces;

// Servis gerceklestirimlerinin (implementations) bulundugu ad alanini tanimlar.
namespace VeterinerKlinik.Services.Implementations;

/// <summary>
/// Aşı kayıtlarının CRUD işlemlerini ve geçmiş/yaklaşan/gecikmiş aşı takvimi
/// hesaplamalarını yapan ortak servis.
/// MVC (AsilarController), REST API (/api/hayvanlar/{id}/asilar) ve MCP (asi_takvimi) bu servisi kullanır.
/// </summary>
// Primary constructor ile veritabani baglamini (db) alir ve IAsiService arayuzunu uygular.
public class AsiService(ApplicationDbContext db) : IAsiService
{
    // Kullanicinin yetkili oldugu (veya admin ise tum) asi kayitlarini opsiyonel hayvan filtresiyle getirir.
    public async Task<List<AsiKaydi>> KullanicininAsilariniGetirAsync(string userId, bool isAdmin = false, int? hayvanId = null)
    {
        // AsiKayitlari tablosu uzerinde sorgu olusturur.
        var query = db.AsiKayitlari
            // Her asi kaydinin bagli oldugu EvcilHayvan iliskisini SQL JOIN ile yukler.
            .Include(a => a.EvcilHayvan)
                // EvcilHayvan uzerinden hayvanin Sahip (kullanici) bilgisini de sorguya dahil eder.
                .ThenInclude(e => e!.Sahip)
            // Salt okuma oldugu icin EF Core degisiklik izlemeyi (Change Tracker) kapatarak performans artirir.
            .AsNoTracking();

        // IDOR: Üye yalnızca kendi evcil hayvanlarının aşılarını görebilir
        // Cagiran kullanici Admin degilse kayitlari yalnizca kendi sahip oldugu hayvanlarla sinirlar.
        if (!isAdmin)
        {
            // EvcilHayvan'i null olmayan ve SahipId'si giris yapan kullaniciyla eslesen asilari filtreler.
            query = query.Where(a => a.EvcilHayvan != null && a.EvcilHayvan.SahipId == userId);
        }

        // Eger belirli bir hayvanId parametresi verildiyse ek filtre uygular.
        if (hayvanId.HasValue)
        {
            // Yalnizca belirtilen EvcilHayvanId'ye ait asi kayitlarini secer.
            query = query.Where(a => a.EvcilHayvanId == hayvanId.Value);
        }

        // Sorguyu tarih siralamasiyla veritabaninda asenkron calistirip liste olarak dondurur.
        return await query
            // En yeni yapilan asilar ustte gorunecek sekilde YapildigiTarih'e gore azalan siralar.
            .OrderByDescending(a => a.YapildigiTarih)
            // Ayni gun yapilan asilari SonrakiDozTarihi'ne gore artan sekilde ikincil siralar.
            .ThenBy(a => a.SonrakiDozTarihi)
            // Olusturulan LINQ sorgusunu SQL'e cevirip sonuc listesini veritabanindan ceker.
            .ToListAsync();
    }

    // Belirli bir asi kaydini ID ile ceker ve cagiran kullanicinin sahiplik/admin yetkisini dogrular.
    public async Task<ServiceResult<AsiKaydi>> IdIleGetirYetkiliAsync(int id, string userId, bool isAdmin = false)
    {
        // Verilen ID'ye sahip asi kaydini iliskili hayvan ve sahip bilgileriyle birlikte arar.
        var asi = await db.AsiKayitlari
            // Asi kaydinin bagli oldugu EvcilHayvan nesnesini yukler (sahiplik kontrolu icin gerekli).
            .Include(a => a.EvcilHayvan)
                // EvcilHayvan uzerinden Sahip bilgilerini de yukler.
                .ThenInclude(e => e!.Sahip)
            // ID'si eslesen ilk kaydi getirir, bulunamazsa null doner.
            .FirstOrDefaultAsync(a => a.Id == id);

        // Kayit veritabaninda yoksa 404 NotFound sonucu dondurur.
        if (asi is null)
        {
            // Asi kaydi bulunamadi mesajini iceren basarisiz sonuc doner.
            return ServiceResult<AsiKaydi>.NotFound("Aşı kaydı bulunamadı.");
        }

        // IDOR sahiplik kontrolu: Kullanici Admin degilse ve hayvanin sahibi de degilse erisimi reddeder.
        if (!isAdmin && asi.EvcilHayvan?.SahipId != userId)
        {
            // Yetkisiz erisim denemesinde 403 Forbidden dondurur.
            return ServiceResult<AsiKaydi>.Forbidden("Başka bir üyeye ait aşı kaydına erişemezsiniz.");
        }

        // Yetki kontrolu basarili oldugu icin bulunan asi kaydini 200 OK ile dondurur.
        return ServiceResult<AsiKaydi>.Ok(asi);
    }

    /// <summary>
    /// Belirtilen evcil hayvan ID'si için aşı takvimini (geçmiş, yaklaşan, gecikmiş) DTO olarak döner.
    /// Yetki kuralı: Hayvanın sahibi, Admin veya bu hayvana randevusu olan Veteriner erişebilir.
    /// </summary>
    // Hayvan ID'sine gore siniflandirilmis asi takvimi DTO'sunu olusturup donduren metottur.
    public async Task<ServiceResult<HayvanAsiTakvimiDto>> HayvanIdIleAsiTakvimiGetirAsync(
        // Asi takvimi istenen evcil hayvanin kimlik numarasi.
        int hayvanId,
        // Istegi yapan oturum sahibinin Identity kullanici ID'si.
        string userId,
        // Istegi yapan kullanicinin Admin rolunde olup olmadigi.
        bool isAdmin = false,
        // Istegi yapan kullanicinin Veteriner rolunde olup olmadigi.
        bool isVeteriner = false)
    {
        // Evcil hayvani tum asi kayitlariyla birlikte salt okunur olarak veritabanindan ceker.
        var hayvan = await db.EvcilHayvanlar
            // Hayvanin tum AsiKayitlari koleksiyonunu sorguya dahil eder.
            .Include(e => e.AsiKayitlari)
            // Sadece okuma yapilacagi icin EF Core izleme mekanizmasini devre disi birakir.
            .AsNoTracking()
            // Belirtilen hayvanId ile eslesen ilk kaydi getirir, yoksa null doner.
            .FirstOrDefaultAsync(e => e.Id == hayvanId);

        // Hayvan kaydi bulunamazsa 404 NotFound doner.
        if (hayvan is null)
        {
            // Kullaniciya hayvanin bulunamadigini bildiren sonuc dondurur.
            return ServiceResult<HayvanAsiTakvimiDto>.NotFound("Evcil hayvan bulunamadı.");
        }

        // IDOR + Rol Bazlı Erişim Kontrolü
        // Kullanici Admin degilse ve hayvanin gercek sahibi de degilse rol bazli ek kontrol yapar.
        if (!isAdmin && hayvan.SahipId != userId)
        {
            // Eger kullanici veteriner ise bu hayvanla randevu iliskisi olup olmadigini kontrol eder.
            if (isVeteriner)
            {
                // Veteriner hekim yalnızca kendi randevusunda baktığı hastanın aşı geçmişini görebilir
                // Randevular tablosunda bu hayvan ve bu veteriner kullanicisina ait herhangi bir kayit var mi sorgular.
                var vetHasAccess = await db.Randevular.AnyAsync(r =>
                    // Randevunun ilgili hayvana ait olmasini kontrol eder.
                    r.EvcilHayvanId == hayvanId &&
                    // Randevunun veteriner kaydinin null olmadigini dogrular.
                    r.Veteriner != null &&
                    // Veterinerin kullanici kimliginin giris yapan veterinerle eslestigini kontrol eder.
                    r.Veteriner.UserId == userId);

                // Veterinerin bu hayvana ait hic randevusu yoksa erisimi 403 Forbidden ile engeller.
                if (!vetHasAccess)
                {
                    // Yetkisiz veteriner erisimini reddeden sonuc doner.
                    return ServiceResult<HayvanAsiTakvimiDto>.Forbidden("Bu evcil hayvanın aşı kayıtlarına erişim yetkiniz yok.");
                }
            }
            // Kullanici ne Admin, ne hayvan sahibi, ne de yetkili veteriner ise erisimi reddeder.
            else
            {
                // IDOR ihlali durumunda 403 Forbidden doner.
                return ServiceResult<HayvanAsiTakvimiDto>.Forbidden("Başka bir üyeye ait evcil hayvanın aşı bilgilerini görüntüleyemezsiniz.");
            }
        }

        // Yetki dogrulandiktan sonra hayvanin asilarini DTO'ya donusturup basarili sonuc dondurur.
        return ServiceResult<HayvanAsiTakvimiDto>.Ok(BuildTakvimDto(hayvan));
    }

    /// <summary>
    /// MCP'deki 'asi_takvimi(hayvanAdi)' aracının kullandığı metot.
    /// Aramayı kesinlikle oturum açmış kullanıcının kendi hayvanları (SahipId == userId) ile sınırlar.
    /// </summary>
    // Hayvan adina gore arama yaparak ilgili hayvanin asi takvimini getirir.
    public async Task<ServiceResult<HayvanAsiTakvimiDto>> HayvanAdinaGoreAsiTakvimiGetirAsync(
        // Istegi yapan kullanicinin ID'si.
        string userId,
        // Aranacak evcil hayvanin adi.
        string hayvanAdi,
        // Kullanicinin Admin olup olmadigi bilgisi.
        bool isAdmin = false)
    {
        // Hayvan adi bos veya sadece bosluklardan olusuyorsa istek hatasi dondurur.
        if (string.IsNullOrWhiteSpace(hayvanAdi))
        {
            // 400 BadRequest hatasi dondurur.
            return ServiceResult<HayvanAsiTakvimiDto>.Fail("Evcil hayvan adı belirtilmelidir.");
        }

        // Buyuk/kucuk harf duyarliligini ortadan kaldirmak icin aranan adi kirpip kucuk harfe cevirir.
        var aranan = hayvanAdi.Trim().ToLower();
        // EvcilHayvanlar tablosu uzerinde asi kayitlari dahil salt okunur sorgu hazirlar.
        var query = db.EvcilHayvanlar
            // Hayvanin asi gecmisini tek sorguda getirmek icin AsiKayitlari iliskisini ekler.
            .Include(e => e.AsiKayitlari)
            // Salt okuma oldugu icin degisiklik takibini kapatir.
            .AsNoTracking();

        // IDOR korumasi: Admin degilse yalnizca giris yapan kullanicinin kendi hayvanlari icinde arama yapilir.
        if (!isAdmin)
        {
            // SahipId eslesmesiyle sorguyu kullanicinin hayvanlarina kisitlar.
            query = query.Where(e => e.SahipId == userId);
        }

        // Önce tam isim eşleşmesi, bulunamazsa kısmi (Contains) eşleşme dener
        // Ilk olarak tam eslesen hayvani arar; null gelirse adin icinde aranan metin gecen ilk hayvani arar.
        var hayvan = await query.FirstOrDefaultAsync(e => e.Ad.ToLower() == aranan)
                     ?? await query.FirstOrDefaultAsync(e => e.Ad.ToLower().Contains(aranan));

        // Hicbir hayvan eslesmezse kullaniciya kayitli hayvan adlarini da iceren yardimci hata mesaji doner.
        if (hayvan is null)
        {
            // Yapay zekâ asistanına yardımcı olmak için kullanıcının kayıtlı hayvan adlarını ipucu olarak verir
            // Kullanicinin (veya admin ise tum sistemin) kayitli hayvan adlarini veritabanindan ceker.
            var mevcutAdlar = await db.EvcilHayvanlar
                // Admin tum hayvanlari, normal uye yalnizca kendi hayvanlarini gorur (IDOR korumasi).
                .Where(e => isAdmin || e.SahipId == userId)
                // Yalnizca Ad kolonunu projekte ederek gereksiz veri tasinmasini engeller.
                .Select(e => e.Ad)
                // Sonuclari string listesi olarak veritabanindan ceker.
                .ToListAsync();

            // Kayitli hayvan varsa adlarini virgul ile birlestirir; yoksa kayit olmadigini belirtir.
            var ipucu = mevcutAdlar.Count > 0
                ? $" Kayıtlı evcil hayvanlarınız: {string.Join(", ", mevcutAdlar)}."
                : " Sistemde kayıtlı evcil hayvanınız bulunmamaktadır.";

            // Ipucuyla zenginlestirilmis 404 NotFound sonucunu dondurur.
            return ServiceResult<HayvanAsiTakvimiDto>.NotFound($"'{hayvanAdi}' adında size ait bir evcil hayvan bulunamadı.{ipucu}");
        }

        // Bulunan hayvanin asi takvimini hesaplayip basarili sonuc dondurur.
        return ServiceResult<HayvanAsiTakvimiDto>.Ok(BuildTakvimDto(hayvan));
    }

    // Yeni bir asi kaydini yetki ve tarih kurallarini dogrulayarak veritabanina ekler.
    public async Task<ServiceResult<AsiKaydi>> OlusturAsync(AsiKaydi asi, string userId, bool isAdmin = false, bool isVeteriner = false)
    {
        // Asi eklenecek evcil hayvani birincil anahtar (ID) uzerinden veritabaninda arar.
        var hayvan = await db.EvcilHayvanlar.FindAsync(asi.EvcilHayvanId);
        // Hayvan bulunamazsa 404 NotFound doner.
        if (hayvan is null)
        {
            // Gecersiz EvcilHayvanId durumunda hata dondurur.
            return ServiceResult<AsiKaydi>.NotFound("Evcil hayvan bulunamadı.");
        }

        // Sahiplik / yetki doğrulaması
        // IDOR kontrolu: Kullanici Admin degilse ve hayvanin sahibi de degilse veteriner yetkisini denetler.
        if (!isAdmin && hayvan.SahipId != userId)
        {
            // Kullanici veteriner ise ve bu hayvanla iliskili en az bir randevusu varsa eklemeye izin verir.
            var vetAllowed = isVeteriner && await db.Randevular.AnyAsync(r =>
                // Randevunun hedef evcil hayvana ait oldugunu kontrol eder.
                r.EvcilHayvanId == asi.EvcilHayvanId &&
                // Randevudaki veteriner kaydinin mevcut oldugunu kontrol eder.
                r.Veteriner != null &&
                // Randevudaki veterinerin oturum acan kullanici oldugunu dogrular.
                r.Veteriner.UserId == userId);

            // Veteriner yetkisi de yoksa 403 Forbidden ile islemi durdurur.
            if (!vetAllowed)
            {
                // Baska uyenin hayvanina izinsiz asi eklenmesini engeller.
                return ServiceResult<AsiKaydi>.Forbidden("Başka bir üyeye ait evcil hayvana aşı kaydı ekleyemezsiniz.");
            }
        }

        // İş kuralı: Sonraki doz tarihi, aşının yapıldığı tarihten önce olamaz
        // SonrakiDozTarihi girilmisse ve YapildigiTarih'ten daha erken bir tarihse gecersiz sayar.
        if (asi.SonrakiDozTarihi.HasValue && asi.SonrakiDozTarihi.Value < asi.YapildigiTarih)
        {
            // Mantiksal tarih hatasi icin 400 BadRequest doner.
            return ServiceResult<AsiKaydi>.Fail("Sonraki doz tarihi, aşının yapıldığı tarihten önce olamaz.");
        }

        // Yeni asi kaydini EF Core izleme listesine ekler.
        db.AsiKayitlari.Add(asi);
        // Degisiklikleri asenkron olarak veritabanina yazar (INSERT).
        await db.SaveChangesAsync();
        // Olusturulan asi kaydini 201 Created durum koduyla dondurur.
        return ServiceResult<AsiKaydi>.Ok(asi, 201);
    }

    // Mevcut bir asi kaydini IDOR sahiplik ve tarih kurallari kontroluyle gunceller.
    public async Task<ServiceResult<AsiKaydi>> GuncelleAsync(AsiKaydi asi, string userId, bool isAdmin = false)
    {
        // Guncellenecek asi kaydini bagli EvcilHayvan bilgisiyle birlikte veritabanindan ceker.
        var mevcut = await db.AsiKayitlari
            // Sahiplik kontrolu yapabilmek icin EvcilHayvan navigation ozelligini yukler.
            .Include(a => a.EvcilHayvan)
            // ID'si eslesen asi kaydini getirir.
            .FirstOrDefaultAsync(a => a.Id == asi.Id);

        // Kayit veritabaninda yoksa 404 NotFound doner.
        if (mevcut is null)
        {
            // Bulunamayan asi kaydi icin hata doner.
            return ServiceResult<AsiKaydi>.NotFound("Aşı kaydı bulunamadı.");
        }

        // IDOR sahiplik kontrolu: Admin degilse ve mevcut kaydin hayvan sahibi kullanici degilse reddeder.
        if (!isAdmin && mevcut.EvcilHayvan?.SahipId != userId)
        {
            // Yetkisiz guncelleme istegini 403 Forbidden ile engeller.
            return ServiceResult<AsiKaydi>.Forbidden("Başka bir üyeye ait aşı kaydını güncelleyemezsiniz.");
        }

        // Hayvan değiştirildiyse yeni hedef hayvanın da aynı kullanıcıya ait olduğunu kontrol et (IDOR)
        // Kullanici asi kaydini baska bir hayvana tasimaya calisiyorsa yeni hayvanin da sahipligini dogrular.
        if (asi.EvcilHayvanId != mevcut.EvcilHayvanId)
        {
            // Hedeflenen yeni evcil hayvani ID ile veritabanindan bulur.
            var yeniHayvan = await db.EvcilHayvanlar.FindAsync(asi.EvcilHayvanId);
            // Yeni hayvan yoksa veya kullanici Admin degilken yeni hayvan ona ait degilse islemi engeller.
            if (yeniHayvan is null || (!isAdmin && yeniHayvan.SahipId != userId))
            {
                // Baska bir kullanicinin hayvanina kayit tasima (IDOR) girisimini 403 ile reddeder.
                return ServiceResult<AsiKaydi>.Forbidden("Seçilen evcil hayvana erişim yetkiniz yok.");
            }
        }

        // Is kurali: Sonraki doz tarihi girildiyse yapildigi tarihten once olamaz.
        if (asi.SonrakiDozTarihi.HasValue && asi.SonrakiDozTarihi.Value < asi.YapildigiTarih)
        {
            // Tarih tutarsizliginda 400 BadRequest doner.
            return ServiceResult<AsiKaydi>.Fail("Sonraki doz tarihi, aşının yapıldığı tarihten önce olamaz.");
        }

        // Bagli evcil hayvan ID'sini mevcut kayda aktarir.
        mevcut.EvcilHayvanId = asi.EvcilHayvanId;
        // Asi adini gunceller.
        mevcut.AsiAdi = asi.AsiAdi;
        // Asinin yapildigi tarihi gunceller.
        mevcut.YapildigiTarih = asi.YapildigiTarih;
        // Sonraki doz tarihini (varsa) gunceller.
        mevcut.SonrakiDozTarihi = asi.SonrakiDozTarihi;
        // Asiyi yapan veteriner adini gunceller.
        mevcut.VeterinerAdi = asi.VeterinerAdi;
        // Asi ile ilgili ek notlari gunceller.
        mevcut.Notlar = asi.Notlar;

        // Izlenen mevcut varliktaki degisiklikleri veritabanina kaydeder (UPDATE).
        await db.SaveChangesAsync();
        // Guncellenmis asi kaydini basarili sonuc olarak dondurur.
        return ServiceResult<AsiKaydi>.Ok(mevcut);
    }

    // Belirli bir asi kaydini sahiplik kontrolu yaparak veritabanindan siler.
    public async Task<ServiceResult> SilAsync(int id, string userId, bool isAdmin = false)
    {
        // Silinecek asi kaydini bagli hayvan bilgisiyle birlikte veritabanindan ceker.
        var mevcut = await db.AsiKayitlari
            // Sahiplik kontrolu icin EvcilHayvan bilgisini sorguya dahil eder.
            .Include(a => a.EvcilHayvan)
            // ID'si eslesen asi kaydini getirir.
            .FirstOrDefaultAsync(a => a.Id == id);

        // Kayit bulunamazsa 404 NotFound dondurur.
        if (mevcut is null)
        {
            // Bulunamayan asi kaydi icin hata sonucu doner.
            return ServiceResult.NotFound("Aşı kaydı bulunamadı.");
        }

        // IDOR sahiplik kontrolu: Admin degilse yalnizca kendi hayvaninin asi kaydini silebilir.
        if (!isAdmin && mevcut.EvcilHayvan?.SahipId != userId)
        {
            // Yetkisiz silme girisimini 403 Forbidden ile reddeder.
            return ServiceResult.Forbidden("Başka bir üyeye ait aşı kaydını silemezsiniz.");
        }

        // Asi kaydini EF Core silinecekler listesine isaretler.
        db.AsiKayitlari.Remove(mevcut);
        // Silme islemini veritabanina yansitir (DELETE).
        await db.SaveChangesAsync();
        // Basarili silme sonucunu dondurur.
        return ServiceResult.Ok();
    }

    /// <summary>
    /// Bir hayvanın aşı kayıtlarını bugünün tarihine göre sınıflandırır:
    /// Kalan gün sayısı hesaplanır; GecmisAsilar, YaklasanAsilar ve GecikmisAsilar listeleri oluşturulur.
    /// </summary>
    // Verilen EvcilHayvan nesnesinden gecmis, yaklasan ve gecikmis asilari iceren takvim DTO'sunu uretir.
    private static HayvanAsiTakvimiDto BuildTakvimDto(EvcilHayvan hayvan)
    {
        // Karsilastirma ve kalan gun hesabi icin bugunun tarihini saat bilgisinden arindirilmis DateOnly olarak alir.
        var bugun = DateOnly.FromDateTime(DateTime.Today);

        // Hayvanin tum asi kayitlarini tarihe gore siralayip kalan gun ve durum metniyle DTO listesine cevirir.
        var tumAsilar = hayvan.AsiKayitlari
            // En son yapilan asilar basa gelecek sekilde YapildigiTarih'e gore azalan siralar.
            .OrderByDescending(a => a.YapildigiTarih)
            // Her bir AsiKaydi varligini hesaplanmis alanlariyla AsiKaydiDto nesnesine donusturur.
            .Select(a =>
            {
                // DateOnly.DayNumber farkı tam gün sayısını saat dilimi hatası olmadan verir
                // Sonraki doz tarihi varsa hedef gun sayisindan bugunun gun sayisini cikararak kalan gunu hesaplar (negatifse gecikmis, 0 ise bugun, pozitifse yaklasan).
                int? kalanGun = a.SonrakiDozTarihi.HasValue
                    ? a.SonrakiDozTarihi.Value.DayNumber - bugun.DayNumber
                    : null;

                // Kalan gun degerine gore insan okunabilir durum etiketini belirler.
                var durum = !kalanGun.HasValue
                    // Sonraki doz tarihi yoksa asi tek doz / tamamlanmis kabul edilir.
                    ? "Tamamlandı"
                    // Kalan gun 0'dan kucukse geciken gun sayisini mutlak degerle gosterir.
                    : kalanGun.Value < 0
                        ? $"Gecikmiş ({Math.Abs(kalanGun.Value)} gün)"
                        // Kalan gun tam 0 ise sonraki dozun bugun oldugunu belirtir.
                        : kalanGun.Value == 0
                            ? "Bugün"
                            // Kalan gun pozitifse kac gun kaldigini metne yazar.
                            : $"Yaklaşan ({kalanGun.Value} gün kaldı)";

                // Hesaplanan durum ve kalan gun bilgileriyle birlikte yeni AsiKaydiDto ornegi olusturur.
                return new AsiKaydiDto
                {
                    // Asi kaydinin birincil anahtar ID'sini atar.
                    Id = a.Id,
                    // Bagli hayvanin ID'sini atar.
                    EvcilHayvanId = hayvan.Id,
                    // Bagli hayvanin adini atar.
                    EvcilHayvanAdi = hayvan.Ad,
                    // Asinin adini atar.
                    AsiAdi = a.AsiAdi,
                    // Asinin uygulandigi tarihi atar.
                    YapildigiTarih = a.YapildigiTarih,
                    // Varsa bir sonraki doz tarihini atar.
                    SonrakiDozTarihi = a.SonrakiDozTarihi,
                    // Asiyi yapan veteriner adini atar.
                    VeterinerAdi = a.VeterinerAdi,
                    // Asi kaydina ait notlari atar.
                    Notlar = a.Notlar,
                    // Hesaplanan durum aciklamasini atar.
                    Durum = durum,
                    // Hesaplanan kalan gun sayisini (nullable int) atar.
                    KalanGun = kalanGun
                };
            })
            // Bellek ici projeksiyonu somut bir List<AsiKaydiDto> koleksiyonuna cevirir.
            .ToList();

        // Hayvan ozet bilgilerini ve uc kategoriye ayrilmis asi listelerini iceren takvim DTO'sunu dondurur.
        return new HayvanAsiTakvimiDto
        {
            // Evcil hayvan ID bilgisini atar.
            EvcilHayvanId = hayvan.Id,
            // Evcil hayvan adini atar.
            HayvanAdi = hayvan.Ad,
            // Evcil hayvan turunu (Kedi, Kopek vb.) atar.
            Tur = hayvan.Tur,
            // Evcil hayvan irkini atar.
            Irk = hayvan.Irk,
            // Yapilmis tum asi kayitlarini gecmis asilar listesine atar.
            GecmisAsilar = tumAsilar,
            // Sonraki doz tarihi bugun veya gelecekte olan asilari filtreleyip en yakindan uzaga siralar.
            YaklasanAsilar = tumAsilar
                // SonrakiDozTarihi tanimli ve bugun veya sonrasi olan kayitlari secer.
                .Where(a => a.SonrakiDozTarihi.HasValue && a.SonrakiDozTarihi.Value >= bugun)
                // En yakin doz tarihi en ustte olacak sekilde artan siralar.
                .OrderBy(a => a.SonrakiDozTarihi)
                // Filtrelenmis sonuclari liste olarak materyalize eder.
                .ToList(),
            // Sonraki doz tarihi bugunden once kalmis (gecikmis) asilari filtreleyip tarihe gore siralar.
            GecikmisAsilar = tumAsilar
                // SonrakiDozTarihi tanimli ve bugunden kucuk olan gecikmis kayitlari secer.
                .Where(a => a.SonrakiDozTarihi.HasValue && a.SonrakiDozTarihi.Value < bugun)
                // En eski gecikmis doz en ustte olacak sekilde artan siralar.
                .OrderBy(a => a.SonrakiDozTarihi)
                // Filtrelenmis sonuclari liste olarak materyalize eder.
                .ToList()
        };
    }
}
