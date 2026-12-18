// Entity Framework Core sorgulama ve iliski yukleme uzanti metotlarini dahil eder.
using Microsoft.EntityFrameworkCore;
// ApplicationDbContext veritabani baglami sinifini dahil eder.
using VeterinerKlinik.Data;
// HizmetOzetDto gibi veri transfer nesnelerini dahil eder.
using VeterinerKlinik.DTOs;
// Ortak servis sonuc modeli (ServiceResult) ad alanini dahil eder.
using VeterinerKlinik.DTOs.Common;
// Hizmet veritabani varlik modelini dahil eder.
using VeterinerKlinik.Models;
// IHizmetService arayuzunu dahil eder.
using VeterinerKlinik.Services.Interfaces;

// Servis gerceklestirimlerinin bulundugu ad alanini tanimlar.
namespace VeterinerKlinik.Services.Implementations;

/// <summary>
/// Klinik hizmetlerinin (Muayene, Aşı, Cerrahi vb.) CRUD ve özet listeleme işlemlerini yürütür.
/// MVC sayfaları, Admin paneli ve MCP'deki 'hizmetleri_listele' aracı bu servisi kullanır.
/// </summary>
// Primary constructor ile ApplicationDbContext (db) alir ve IHizmetService arayuzunu uygular.
public class HizmetService(ApplicationDbContext db) : IHizmetService
{
    /// <summary>
    /// Hizmetleri isteğe bağlı olarak yalnızca aktif olanlar veya belirli bir klinik için filtreler.
    /// </summary>
    // Hizmetleri aktiflik ve klinik ID kriterlerine gore filtreleyip listeler.
    public async Task<List<Hizmet>> TumHizmetleriGetirAsync(bool sadeceAktif = false, int? klinikId = null)
    {
        // Hizmetler tablosu uzerinde Klinik bilgisiyle birlikte salt okunur sorgu baslatir.
        var query = db.Hizmetler
            // Her hizmetin bagli oldugu Klinik bilgisini SQL JOIN ile sorguya dahil eder.
            .Include(h => h.Klinik)
            // Salt okuma oldugu icin EF Core degisiklik izlemeyi devre disi birakir.
            .AsNoTracking();

        // Eger yalnizca aktif hizmetler istendiyse hem hizmet hem klinik aktiflik filtresini uygular.
        if (sadeceAktif)
        {
            // Hem hizmetin kendisi hem de bağlı olduğu kliniğin aktif olması gerekir
            // Hizmet aktif, bagli klinigi null degil ve o klinik de aktif olan kayitlari secer.
            query = query.Where(h => h.AktifMi && h.Klinik != null && h.Klinik.AktifMi);
        }

        // Belirli bir klinik ID parametresi verildiyse sorguyu o klinige daraltir.
        if (klinikId.HasValue)
        {
            // Yalnizca belirtilen KlinikId'ye sahip hizmetleri filtreler.
            query = query.Where(h => h.KlinikId == klinikId.Value);
        }

        // Once klinik adina, ayni klinik icinde hizmet adina gore alfabetik siralayip listeyi veritabanindan ceker.
        return await query.OrderBy(h => h.Klinik!.Ad).ThenBy(h => h.Ad).ToListAsync();
    }

    /// <summary>
    /// Doğrudan Entity yerine hafif DTO (HizmetOzetDto) projeksiyonu döner.
    /// MCP ve API katmanında gereksiz navigation alanlarının JSON'a serileşmesini engeller.
    /// </summary>
    // Hizmetleri hafifletilmis DTO formatinda projekte ederek dondurur.
    public async Task<List<HizmetOzetDto>> HizmetOzetleriniGetirAsync(bool sadeceAktif = true)
    {
        // Hizmetler tablosunda Klinik iliskisiyle birlikte salt okunur sorgu olusturur.
        var query = db.Hizmetler
            // Klinik adini okuyabilmek icin Klinik navigation ozelligini sorguya dahil eder.
            .Include(h => h.Klinik)
            // Degisiklik takibi gerekmedigi icin AsNoTracking kullanir.
            .AsNoTracking();

        // Varsayilan olarak yalnizca aktif hizmetleri ve aktif klinikleri filtreler.
        if (sadeceAktif)
        {
            // Hizmetin ve bagli klinigin aktif olmasini zorunlu kilar.
            query = query.Where(h => h.AktifMi && h.Klinik != null && h.Klinik.AktifMi);
        }

        // Sorguyu ID'ye gore siralayip SQL seviyesinde DTO projeksiyonu yaparak veritabanindan ceker.
        return await query
            // Tutarli siralama icin hizmet ID'sine gore artan siralar.
            .OrderBy(h => h.Id)
            // Yalnizca ihtiyac duyulan kolonlari secerek HizmetOzetDto nesnesine donusturur.
            .Select(h => new HizmetOzetDto
            {
                // Hizmetin birincil anahtar ID'sini atar.
                Id = h.Id,
                // Hizmet adini atar.
                Ad = h.Ad,
                // Hizmetin dakika cinsinden suresini atar.
                SureDakika = h.SureDakika,
                // Hizmetin ucretini atar.
                Ucret = h.Ucret,
                // Bagli klinik varsa adini, yoksa bos string degerini atar.
                KlinikAdi = h.Klinik != null ? h.Klinik.Ad : string.Empty
            })
            // Sorguyu veritabaninda calistirip DTO listesi olarak dondurur.
            .ToListAsync();
    }

    // Belirli bir hizmeti bagli klinigi ve bu hizmeti verebilen veterinerlerle birlikte ID ile getirir.
    public async Task<Hizmet?> IdIleGetirAsync(int id)
    {
        // Hizmetler tablosundan ilgili kaydi alt iliskileriyle birlikte sorgular.
        return await db.Hizmetler
            // Hizmetin ait oldugu Klinik kaydini yukler.
            .Include(h => h.Klinik)
            // Coktan-coka ara tablo olan VeterinerHizmetler iliskisini yukler.
            .Include(h => h.VeterinerHizmetler)
                // Ara tablo uzerinden hizmeti veren Veteriner detaylarini yukler.
                .ThenInclude(vh => vh.Veteriner)
            // ID'si eslesen ilk hizmeti getirir; bulunamazsa null doner.
            .FirstOrDefaultAsync(h => h.Id == id);
    }

    /// <summary>
    /// Yeni hizmet ekler; önce seçilen kliniğin gerçekten var olduğunu doğrular.
    /// </summary>
    // Yeni bir hizmet kaydi olusturur ve veritabanina kaydeder.
    public async Task<ServiceResult<Hizmet>> OlusturAsync(Hizmet hizmet)
    {
        // Yabanci anahtar butunlugu icin secilen KlinikId'nin Klinikler tablosunda var olup olmadigini kontrol eder.
        var klinikVar = await db.Klinikler.AnyAsync(k => k.Id == hizmet.KlinikId);
        // Secilen klinik bulunamazsa 400 BadRequest hatasi doner.
        if (!klinikVar)
        {
            // Gecersiz klinik ID mesajini dondurur.
            return ServiceResult<Hizmet>.Fail("Seçilen klinik bulunamadı.");
        }

        // Yeni hizmet varligini EF Core ekleme listesine alir.
        db.Hizmetler.Add(hizmet);
        // Degisiklikleri veritabanina kaydeder (INSERT).
        await db.SaveChangesAsync();
        // Olusturulan hizmeti 201 Created durum koduyla dondurur.
        return ServiceResult<Hizmet>.Ok(hizmet, 201);
    }

    // Mevcut bir hizmetin bilgilerini dogrulama kontrolleriyle gunceller.
    public async Task<ServiceResult<Hizmet>> GuncelleAsync(Hizmet hizmet)
    {
        // Guncellenecek mevcut hizmeti birincil anahtar (ID) ile veritabanindan bulur.
        var mevcut = await db.Hizmetler.FindAsync(hizmet.Id);
        // Hizmet bulunamazsa 404 NotFound doner.
        if (mevcut is null)
        {
            // Bulunamayan hizmet icin hata sonucu dondurur.
            return ServiceResult<Hizmet>.NotFound("Hizmet bulunamadı.");
        }

        // Yeni/mevcut KlinikId degerinin veritabaninda gercekten var oldugunu kontrol eder.
        var klinikVar = await db.Klinikler.AnyAsync(k => k.Id == hizmet.KlinikId);
        // Klinik bulunamazsa 400 BadRequest doner.
        if (!klinikVar)
        {
            // Gecersiz klinik secimi hatasini dondurur.
            return ServiceResult<Hizmet>.Fail("Seçilen klinik bulunamadı.");
        }

        // Hizmetin bagli oldugu klinik ID'sini gunceller.
        mevcut.KlinikId = hizmet.KlinikId;
        // Hizmet adini gunceller.
        mevcut.Ad = hizmet.Ad;
        // Hizmet aciklamasini gunceller.
        mevcut.Aciklama = hizmet.Aciklama;
        // Hizmetin dakika cinsinden suresini gunceller.
        mevcut.SureDakika = hizmet.SureDakika;
        // Hizmet ucretini gunceller.
        mevcut.Ucret = hizmet.Ucret;
        // Hizmetin aktiflik durumunu gunceller.
        mevcut.AktifMi = hizmet.AktifMi;

        // Izlenen mevcut hizmet varligindaki degisiklikleri veritabanina yazar (UPDATE).
        await db.SaveChangesAsync();
        // Guncellenmis hizmeti 200 OK ile dondurur.
        return ServiceResult<Hizmet>.Ok(mevcut);
    }

    /// <summary>
    /// Geçmiş randevu kaydı bulunan hizmetlerin silinmesini engelleyerek rapor bütünlüğünü korur.
    /// </summary>
    // Verilen ID'deki hizmeti bagli randevusu yoksa veritabanindan siler.
    public async Task<ServiceResult> SilAsync(int id)
    {
        // Silinecek hizmeti bagli randevulariyla birlikte veritabanindan ceker.
        var hizmet = await db.Hizmetler
            // Hizmete bagli randevu olup olmadigini kontrol etmek icin Randevular koleksiyonunu yukler.
            .Include(h => h.Randevular)
            // ID'si eslesen ilk hizmeti getirir.
            .FirstOrDefaultAsync(h => h.Id == id);

        // Hizmet bulunamazsa 404 NotFound doner.
        if (hizmet is null)
        {
            // Bulunamayan hizmet icin hata sonucu dondurur.
            return ServiceResult.NotFound("Hizmet bulunamadı.");
        }

        // Is kurali: En az bir randevu kaydi varsa finansal/rapor butunlugunu korumak icin silmeyi engeller.
        if (hizmet.Randevular.Count > 0)
        {
            // 409 Conflict durum kodu ile hizmeti silmek yerine pasife almayi onerir.
            return ServiceResult.Conflict("Bu hizmete ait randevu kayıtları bulunduğu için silinemez. Bunun yerine hizmeti pasif yapabilirsiniz.");
        }

        // Hizmeti EF Core silinecekler listesine alir.
        db.Hizmetler.Remove(hizmet);
        // Silme islemini veritabanina yansitir (DELETE).
        await db.SaveChangesAsync();
        // Basarili sonuc dondurur.
        return ServiceResult.Ok();
    }
}
