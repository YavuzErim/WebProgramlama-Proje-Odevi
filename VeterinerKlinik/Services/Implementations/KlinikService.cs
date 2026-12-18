// Entity Framework Core sorgu ve iliski yukleme uzanti metotlarini dahil eder.
using Microsoft.EntityFrameworkCore;
// ApplicationDbContext veritabani baglamini dahil eder.
using VeterinerKlinik.Data;
// Ortak servis donus zarfi (ServiceResult) ad alanini dahil eder.
using VeterinerKlinik.DTOs.Common;
// Klinik veritabani varlik modelini dahil eder.
using VeterinerKlinik.Models;
// IKlinikService arayuzunu dahil eder.
using VeterinerKlinik.Services.Interfaces;

// Servis gerceklestirimlerinin bulundugu ad alanini tanimlar.
namespace VeterinerKlinik.Services.Implementations;

/// <summary>
/// Klinik CRUD işlemlerini ve klinik iş kurallarını (çalışma saati geçerliliği,
/// ilişkili kayıt varken silme engeli) yöneten ortak servis.
/// </summary>
// Primary constructor ile veritabani baglamini (db) enjekte eder ve IKlinikService arayuzunu uygular.
public class KlinikService(ApplicationDbContext db) : IKlinikService
{
    /// <summary>
    /// Tüm klinikleri bağlı hizmet ve veteriner koleksiyonlarıyla birlikte listeler.
    /// Salt okuma olduğu için AsNoTracking() ile bellek/performans optimizasyonu sağlanır.
    /// </summary>
    // Klinikleri opsiyonel aktiflik filtresiyle iliskili hizmet ve veterinerleriyle birlikte getirir.
    public async Task<List<Klinik>> TumKlinikleriGetirAsync(bool sadeceAktif = false)
    {
        // Klinikler tablosu uzerinde salt okunur sorgu baslatir.
        var query = db.Klinikler
            // Klinigin sundugu Hizmetler koleksiyonunu sorguya dahil eder.
            .Include(k => k.Hizmetler)
            // Klinikte gorev yapan Veterinerler koleksiyonunu sorguya dahil eder.
            .Include(k => k.Veterinerler)
            // Degisiklik yapilmayacagi icin EF Core izleme yukunu kapatarak performans kazanir.
            .AsNoTracking();

        // Sadece aktif klinikler isteniyorsa AktifMi filtresi ekler.
        if (sadeceAktif)
        {
            // Yalnizca AktifMi == true olan klinikleri secer.
            query = query.Where(k => k.AktifMi);
        }

        // Klinikleri ada gore alfabetik artan siralayip veritabanindan liste olarak ceker.
        return await query.OrderBy(k => k.Ad).ToListAsync();
    }

    /// <summary>
    /// Tek bir kliniği ilişkili hizmet ve veterinerleriyle birlikte ID üzerinden getirir.
    /// </summary>
    // Verilen ID'ye sahip klinigi hizmet ve veteriner koleksiyonlariyla getirir.
    public async Task<Klinik?> IdIleGetirAsync(int id)
    {
        // Klinikler tablosundan ilgili kaydi alt iliskileriyle birlikte sorgular.
        return await db.Klinikler
            // Klinige ait Hizmetler listesini yukler.
            .Include(k => k.Hizmetler)
            // Klinige ait Veterinerler listesini yukler.
            .Include(k => k.Veterinerler)
            // ID'si eslesen ilk klinigi getirir; bulunamazsa null doner.
            .FirstOrDefaultAsync(k => k.Id == id);
    }

    /// <summary>
    /// Yeni klinik oluşturur. Açılış saatinin kapanış saatinden önce olmasını doğrular.
    /// </summary>
    // Yeni bir klinik kaydini calisma saatlerini dogrulayarak olusturur.
    public async Task<ServiceResult<Klinik>> OlusturAsync(Klinik klinik)
    {
        // Is kurali: Acilis saati kapanis saatine esit veya ondan buyuk olamaz.
        if (klinik.AcilisSaati >= klinik.KapanisSaati)
        {
            // Gecersiz calisma saati araligi icin 400 BadRequest doner.
            return ServiceResult<Klinik>.Fail("Açılış saati kapanış saatinden önce olmalıdır.");
        }

        // Yeni klinik kaydini EF Core ekleme listesine alir.
        db.Klinikler.Add(klinik);
        // Degisiklikleri asenkron olarak veritabanina kaydeder (INSERT).
        await db.SaveChangesAsync();
        // Olusturulan klinigi 201 Created durum koduyla dondurur.
        return ServiceResult<Klinik>.Ok(klinik, 201);
    }

    /// <summary>
    /// Mevcut kliniği günceller. Alan bazlı kopyalama yaparak yetkisiz alan manipülasyonunu (over-posting) önler.
    /// </summary>
    // Mevcut klinik kaydini calisma saati ve varlik kontrolu yaparak gunceller.
    public async Task<ServiceResult<Klinik>> GuncelleAsync(Klinik klinik)
    {
        // Is kurali: Guncellenen acilis saati kapanis saatinden once olmalidir.
        if (klinik.AcilisSaati >= klinik.KapanisSaati)
        {
            // Mantiksal saat araligi hatasinda 400 BadRequest doner.
            return ServiceResult<Klinik>.Fail("Açılış saati kapanış saatinden önce olmalıdır.");
        }

        // Guncellenecek mevcut klinigi birincil anahtar (ID) ile veritabanindan bulur.
        var mevcut = await db.Klinikler.FindAsync(klinik.Id);
        // Klinik bulunamazsa 404 NotFound doner.
        if (mevcut is null)
        {
            // Bulunamayan klinik icin hata sonucu dondurur.
            return ServiceResult<Klinik>.NotFound("Klinik bulunamadı.");
        }

        // Klinigin adini gunceller.
        mevcut.Ad = klinik.Ad;
        // Klinigin fiziksel adresini gunceller.
        mevcut.Adres = klinik.Adres;
        // Klinigin telefon numarasini gunceller.
        mevcut.Telefon = klinik.Telefon;
        // Klinigin e-posta adresini gunceller.
        mevcut.Eposta = klinik.Eposta;
        // Klinigin acilis saatini gunceller.
        mevcut.AcilisSaati = klinik.AcilisSaati;
        // Klinigin kapanis saatini gunceller.
        mevcut.KapanisSaati = klinik.KapanisSaati;
        // Klinigin aciklama metnini gunceller.
        mevcut.Aciklama = klinik.Aciklama;
        // Klinigin aktif/pasif durumunu gunceller.
        mevcut.AktifMi = klinik.AktifMi;

        // Izlenen mevcut varliktaki degisiklikleri veritabanina yazar (UPDATE).
        await db.SaveChangesAsync();
        // Guncellenmis klinigi 200 OK ile dondurur.
        return ServiceResult<Klinik>.Ok(mevcut);
    }

    /// <summary>
    /// Kliniği siler. Bağlı hizmet veya veteriner varsa veri bütünlüğünü korumak için 409 Conflict döner.
    /// </summary>
    // Bagli kaydi bulunmayan klinigi veritabanindan siler.
    public async Task<ServiceResult> SilAsync(int id)
    {
        // Silinecek klinigi bagli hizmet ve veteriner koleksiyonlariyla birlikte ceker.
        var klinik = await db.Klinikler
            // Bagli hizmet sayisini kontrol etmek icin Hizmetler iliskisini yukler.
            .Include(k => k.Hizmetler)
            // Bagli veteriner sayisini kontrol etmek icin Veterinerler iliskisini yukler.
            .Include(k => k.Veterinerler)
            // ID'si eslesen ilk klinigi getirir.
            .FirstOrDefaultAsync(k => k.Id == id);

        // Klinik bulunamazsa 404 NotFound doner.
        if (klinik is null)
        {
            // Bulunamayan klinik icin hata sonucu dondurur.
            return ServiceResult.NotFound("Klinik bulunamadı.");
        }

        // Is kurali: Klinige bagli hizmet veya veteriner varsa iliskisel butunluk geregi silmeyi engeller.
        if (klinik.Hizmetler.Count > 0 || klinik.Veterinerler.Count > 0)
        {
            // 409 Conflict ile silme yerine pasife alma veya kayit tasima onerisi dondurur.
            return ServiceResult.Conflict("Bu kliniğe bağlı hizmetler veya veteriner hekimler bulunduğu için silinemez. Önce pasif duruma alabilir veya bağlı kayıtları taşıyabilirsiniz.");
        }

        // Klinigi EF Core silinecekler listesine isaretler.
        db.Klinikler.Remove(klinik);
        // Silme islemini veritabanina yansitir (DELETE).
        await db.SaveChangesAsync();
        // Basarili silme sonucunu dondurur.
        return ServiceResult.Ok();
    }
}
