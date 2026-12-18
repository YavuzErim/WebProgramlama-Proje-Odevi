// Entity Framework Core sorgu ve iliski yukleme uzanti metotlarini dahil eder.
using Microsoft.EntityFrameworkCore;
// ApplicationDbContext veritabani baglami sinifini dahil eder.
using VeterinerKlinik.Data;
// ServiceResult ortak donus sinifini dahil eder.
using VeterinerKlinik.DTOs.Common;
// EvcilHayvan gibi veritabani varlik modellerini dahil eder.
using VeterinerKlinik.Models;
// IEvcilHayvanService arayuzunu dahil eder.
using VeterinerKlinik.Services.Interfaces;

// Servis gerceklestirimlerinin bulundugu ad alanini tanimlar.
namespace VeterinerKlinik.Services.Implementations;

/// <summary>
/// Evcil hayvan CRUD işlemlerini ve sıkı IDOR (Insecure Direct Object Reference)
/// sahiplik kontrollerini gerçekleştiren servis.
/// </summary>
// Primary constructor ile veritabani baglamini (db) enjekte eder ve IEvcilHayvanService arayuzunu uygular.
public class EvcilHayvanService(ApplicationDbContext db) : IEvcilHayvanService
{
    /// <summary>
    /// Normal üyelere YALNIZCA kendi SahipId'sine ait hayvanları, Admin'e tüm hayvanları döner.
    /// </summary>
    // Kullaniciya yetkili oldugu evcil hayvanlari iliskili kayitlariyla birlikte listeler.
    public async Task<List<EvcilHayvan>> KullanicininHayvanlariniGetirAsync(string userId, bool isAdmin = false)
    {
        // EvcilHayvanlar tablosu uzerinde iliskili verileri de iceren salt okunur sorgu baslatir.
        var query = db.EvcilHayvanlar
            // Hayvanin sahibi olan kullanici bilgisini SQL JOIN ile yukler.
            .Include(e => e.Sahip)
            // Hayvana ait asi kayitlari koleksiyonunu sorguya dahil eder.
            .Include(e => e.AsiKayitlari)
            // Hayvana ait randevu gecmisi koleksiyonunu sorguya dahil eder.
            .Include(e => e.Randevular)
            // Sadece listeleme/okuma yapilacagi icin EF Core degisiklik izlemeyi kapatir.
            .AsNoTracking();

        // IDOR sahiplik filtresi: Admin degilse yalnizca giris yapan kullanicinin kendi hayvanlari getirilir.
        if (!isAdmin)
        {
            // SahipId alani kullanici ID'sine esit olan kayitlari filtreler.
            query = query.Where(e => e.SahipId == userId);
        }

        // Hayvanlari alfabetik olarak ada gore artan siralayip veritabanindan asenkron liste olarak ceker.
        return await query.OrderBy(e => e.Ad).ToListAsync();
    }

    /// <summary>
    /// ID ile evcil hayvanı getirir ve IDOR koruması uygular.
    /// Bir üye URL'deki ID'yi değiştirip başka bir üyenin hayvanına erişmeye çalışırsa 403 Forbidden döner.
    /// </summary>
    // Belirli bir evcil hayvani tum detay iliskileriyle getirir ve sahiplik kontrolu yapar.
    public async Task<ServiceResult<EvcilHayvan>> IdIleGetirYetkiliAsync(int id, string userId, bool isAdmin = false)
    {
        // Evcil hayvani sahip, sirali asilar ve sirali randevu/hizmet/veteriner bilgileriyle ceker.
        var hayvan = await db.EvcilHayvanlar
            // Hayvanin Sahip kullanici bilgisini yukler.
            .Include(e => e.Sahip)
            // Hayvanin asi kayitlarini en yeni tarihten eskiye dogru siralanmis sekilde yukler.
            .Include(e => e.AsiKayitlari.OrderByDescending(a => a.YapildigiTarih))
            // Hayvanin randevularini en yeni baslangic zamanindan eskiye dogru siralanmis sekilde yukler.
            .Include(e => e.Randevular.OrderByDescending(r => r.BaslangicZamani))
                // Her randevunun bagli oldugu Hizmet detayini yukler.
                .ThenInclude(r => r.Hizmet)
            // Randevu iliskisi uzerinden baska bir alt iliski (Veteriner) yuklemek icin tekrar Include acar.
            .Include(e => e.Randevular)
                // Her randevunun bagli oldugu Veteriner bilgisini yukler.
                .ThenInclude(r => r.Veteriner)
            // Verilen ID ile eslesen ilk evcil hayvani getirir, yoksa null doner.
            .FirstOrDefaultAsync(e => e.Id == id);

        // Hayvan veritabaninda bulunamazsa 404 NotFound doner.
        if (hayvan is null)
        {
            // Bulunamayan kayit icin hata mesaji dondurur.
            return ServiceResult<EvcilHayvan>.NotFound("Evcil hayvan bulunamadı.");
        }

        // IDOR Koruması: Kayıt giriş yapan kullanıcıya ait değilse (ve kullanıcı Admin değilse) engelle
        // Sahiplik kontrolu: Admin yetkisi yoksa ve SahipId oturumdaki userId ile uyusmuyorsa erisimi keser.
        if (!isAdmin && hayvan.SahipId != userId)
        {
            // Baska uyeye ait kayda erisim denemesinde 403 Forbidden doner.
            return ServiceResult<EvcilHayvan>.Forbidden("Başka bir üyeye ait evcil hayvan kaydına erişemezsiniz.");
        }

        // Yetki kontrolu basarili oldugu icin bulunan evcil hayvani 200 OK ile dondurur.
        return ServiceResult<EvcilHayvan>.Ok(hayvan);
    }

    /// <summary>
    /// Yeni evcil hayvan ekler. SahipId dışarıdan (formdan) değil, sunucudaki oturum bilgisinden atanır.
    /// </summary>
    // Yeni bir evcil hayvan kaydini dogum tarihi ve guvenli SahipId atamasiyla olusturur.
    public async Task<ServiceResult<EvcilHayvan>> OlusturAsync(EvcilHayvan hayvan, string sahipId)
    {
        // Is kurali: Evcil hayvanin dogum tarihi bugunun tarihinden ileri olamaz.
        if (hayvan.DogumTarihi > DateOnly.FromDateTime(DateTime.Today))
        {
            // Gecersiz ileri dogum tarihi icin 400 BadRequest doner.
            return ServiceResult<EvcilHayvan>.Fail("Doğum tarihi bugünden ileri bir tarih olamaz.");
        }

        // Form/API uzerinden gelebilecek sahte SahipId degerini ezerek sunucu tarafindaki oturum kullanicisini atar.
        hayvan.SahipId = sahipId; // Güvenlik: Sahip kimliği her zaman oturumdan belirlenir
        // Yeni evcil hayvani EF Core ekleme kuyruguna alir.
        db.EvcilHayvanlar.Add(hayvan);
        // Kaydi asenkron olarak veritabanina yazar (INSERT).
        await db.SaveChangesAsync();
        // Olusturulan kaydi 201 Created durum koduyla dondurur.
        return ServiceResult<EvcilHayvan>.Ok(hayvan, 201);
    }

    /// <summary>
    /// Evcil hayvan bilgilerini günceller; önce sahiplik (IDOR) ve doğum tarihi doğrulaması yapar.
    /// </summary>
    // Mevcut evcil hayvan kaydini yetki ve dogrulama kontrollerinden gecirerek gunceller.
    public async Task<ServiceResult<EvcilHayvan>> GuncelleAsync(EvcilHayvan hayvan, string userId, bool isAdmin = false)
    {
        // Guncellenecek kaydi birincil anahtar (ID) ile veritabanindan bulur.
        var mevcut = await db.EvcilHayvanlar.FindAsync(hayvan.Id);
        // Kayit bulunamazsa 404 NotFound doner.
        if (mevcut is null)
        {
            // Bulunamayan hayvan icin hata sonucu doner.
            return ServiceResult<EvcilHayvan>.NotFound("Evcil hayvan bulunamadı.");
        }

        // IDOR sahiplik kontrolu: Kullanici Admin degilse ve kaydin sahibi degilse guncellemeyi reddeder.
        if (!isAdmin && mevcut.SahipId != userId)
        {
            // Baska uyenin hayvanini guncelleme girisiminde 403 Forbidden doner.
            return ServiceResult<EvcilHayvan>.Forbidden("Başka bir üyeye ait evcil hayvanı güncelleyemezsiniz.");
        }

        // Is kurali: Guncellenen dogum tarihi bugunden ileri olamaz.
        if (hayvan.DogumTarihi > DateOnly.FromDateTime(DateTime.Today))
        {
            // Gecersiz tarih durumunda 400 BadRequest doner.
            return ServiceResult<EvcilHayvan>.Fail("Doğum tarihi bugünden ileri bir tarih olamaz.");
        }

        // Over-posting'i onlemek icin yalnizca izin verilen alanlari tek tek kopyalar (SahipId degistirilmez).
        // Evcil hayvanin adini gunceller.
        mevcut.Ad = hayvan.Ad;
        // Evcil hayvanin turunu gunceller.
        mevcut.Tur = hayvan.Tur;
        // Evcil hayvanin irkini gunceller.
        mevcut.Irk = hayvan.Irk;
        // Evcil hayvanin dogum tarihini gunceller.
        mevcut.DogumTarihi = hayvan.DogumTarihi;
        // Evcil hayvanin kilogram cinsinden agirligini gunceller.
        mevcut.KiloKg = hayvan.KiloKg;
        // Evcil hayvanin cinsiyet bilgisini gunceller.
        mevcut.Cinsiyet = hayvan.Cinsiyet;
        // Evcil hayvan hakkindaki ozel notlari gunceller.
        mevcut.Notlar = hayvan.Notlar;

        // Yeni fotoğraf yüklendiyse yolu güncelle; yüklenmediyse eski fotoğrafı koru
        // FotografYolu bos degilse mevcut fotografin yerine yeni yuklenen fotograf yolunu yazar.
        if (!string.IsNullOrWhiteSpace(hayvan.FotografYolu))
        {
            // Yeni fotograf dosya yolunu kaydeder.
            mevcut.FotografYolu = hayvan.FotografYolu;
        }

        // Izlenen mevcut varlik uzerindeki degisiklikleri veritabanina kaydeder (UPDATE).
        await db.SaveChangesAsync();
        // Guncellenmis kaydi 200 OK ile dondurur.
        return ServiceResult<EvcilHayvan>.Ok(mevcut);
    }

    /// <summary>
    /// Evcil hayvan kaydını siler (IDOR sahiplik kontrolü ile).
    /// </summary>
    // Belirli bir evcil hayvan kaydini sahiplik kontrolu yaparak veritabanindan siler.
    public async Task<ServiceResult> SilAsync(int id, string userId, bool isAdmin = false)
    {
        // Silinecek evcil hayvani birincil anahtar (ID) ile veritabanindan ceker.
        var mevcut = await db.EvcilHayvanlar.FindAsync(id);
        // Kayit bulunamazsa 404 NotFound doner.
        if (mevcut is null)
        {
            // Bulunamayan kayit icin hata dondurur.
            return ServiceResult.NotFound("Evcil hayvan bulunamadı.");
        }

        // IDOR sahiplik kontrolu: Admin degilse yalnizca kendi evcil hayvanini silebilir.
        if (!isAdmin && mevcut.SahipId != userId)
        {
            // Yetkisiz silme denemesinde 403 Forbidden doner.
            return ServiceResult.Forbidden("Başka bir üyeye ait evcil hayvanı silemezsiniz.");
        }

        // Kaydi EF Core tarafinda silinecek olarak isaretler.
        db.EvcilHayvanlar.Remove(mevcut);
        // Silme islemini veritabanina yansitir (DELETE).
        await db.SaveChangesAsync();
        // Basarili silme sonucunu dondurur.
        return ServiceResult.Ok();
    }
}
