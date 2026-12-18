// Entity Framework Core sorgu ve iliski yukleme uzanti metotlarini dahil eder.
using Microsoft.EntityFrameworkCore;
// ApplicationDbContext veritabani baglamini dahil eder.
using VeterinerKlinik.Data;
// VeterinerListDto, HizmetOzetDto ve MusaitlikDto gibi DTO siniflarini dahil eder.
using VeterinerKlinik.DTOs;
// Ortak servis sonuc modeli (ServiceResult) ad alanini dahil eder.
using VeterinerKlinik.DTOs.Common;
// Veteriner, VeterinerHizmet ve VeterinerMusaitlik gibi varlik modellerini dahil eder.
using VeterinerKlinik.Models;
// IVeterinerService arayuzunu dahil eder.
using VeterinerKlinik.Services.Interfaces;

// Servis gerceklestirimlerinin bulundugu ad alanini tanimlar.
namespace VeterinerKlinik.Services.Implementations;

/// <summary>
/// Veteriner hekim profillerini, verebildikleri hizmetleri (VeterinerHizmet) ve
/// haftalık müsaitlik saatlerini (VeterinerMusaitlik) yöneten ortak servis.
/// </summary>
// Primary constructor ile ApplicationDbContext (db) alir ve IVeterinerService arayuzunu uygular.
public class VeterinerService(ApplicationDbContext db) : IVeterinerService
{
    // Tum veteriner hekimleri iliskili klinik, kullanici, hizmet ve musaitlikleriyle birlikte getirir.
    public async Task<List<Veteriner>> TumVeterinerleriGetirAsync(bool sadeceAktif = false)
    {
        // Veterinerler tablosu uzerinde tum temel iliskileri iceren salt okunur sorgu baslatir.
        var query = db.Veterinerler
            // Veterinerin gorev yaptigi Klinik bilgisini yukler.
            .Include(v => v.Klinik)
            // Veterinerin bagli oldugu Identity User (ApplicationUser) hesabini yukler.
            .Include(v => v.User)
            // Veterinerin verebildigi hizmetler ara tablosunu (VeterinerHizmetler) yukler.
            .Include(v => v.VeterinerHizmetler)
                // Ara tablo uzerinden her bir Hizmet varliginin detayini yukler.
                .ThenInclude(vh => vh.Hizmet)
            // Veterinerin haftalik calisma bloklarini (Musaitlikler) yukler.
            .Include(v => v.Musaitlikler)
            // Salt okuma oldugu icin EF Core degisiklik izlemeyi kapatir.
            .AsNoTracking();

        // Sadece aktif hekimler isteniyorsa hem hekimin hem bagli klinigin aktifligini filtreler.
        if (sadeceAktif)
        {
            // Hekim aktif, klinigi tanimli ve klinigi de aktif olan kayitlari secer.
            query = query.Where(v => v.AktifMi && v.Klinik != null && v.Klinik.AktifMi);
        }

        // Sonuclari hekim ad soyadina gore alfabetik siralayip veritabanindan liste olarak ceker.
        return await query.OrderBy(v => v.AdSoyad).ToListAsync();
    }

    /// <summary>
    /// LINQ filtreleme (uzmanlık ve klinikId) uygulayarak VeterinerListDto listesi döner.
    /// Hem /Home/Veterinerler sayfası hem GET /api/veterinerler REST API ucu bu metodu kullanır.
    /// </summary>
    // Uzmanlik, klinik ID ve aktiflik kriterlerine gore filtrelenmis veteriner DTO listesini dondurur.
    public async Task<List<VeterinerListDto>> VeterinerDtoListesiGetirAsync(
        // Uzmanlik alaninda aranacak opsiyonel metin.
        string? uzmanlik = null,
        // Opsiyonel klinik ID filtresi.
        int? klinikId = null,
        // Varsayilan olarak sadece aktif hekimleri getirip getirmeme bayragi.
        bool sadeceAktif = true)
    {
        // Veterinerler tablosunda klinik, hizmetler ve musaitliklerle birlikte salt okunur sorgu kurar.
        var query = db.Veterinerler
            // Klinik adini almak icin Klinik iliskisini dahil eder.
            .Include(v => v.Klinik)
            // Hekimin sundugu hizmetleri almak icin VeterinerHizmetler ara tablosunu dahil eder.
            .Include(v => v.VeterinerHizmetler)
                // Ara tablo uzerinden Hizmet detaylarini dahil eder.
                .ThenInclude(vh => vh.Hizmet)
            // Hekimin haftalik musaitlik bloklarini dahil eder.
            .Include(v => v.Musaitlikler)
            // Salt okuma oldugu icin EF Core degisiklik takibini kapatir.
            .AsNoTracking();

        // Sadece aktif kayitlar isteniyorsa hekim ve klinik aktiflik kosulunu ekler.
        if (sadeceAktif)
        {
            // Hem veterinerin hem bagli kliniginin aktif olmasini sart kosar.
            query = query.Where(v => v.AktifMi && v.Klinik != null && v.Klinik.AktifMi);
        }

        // Belirli bir klinik secildiyse sorguyu o klinige gore filtreler.
        if (klinikId.HasValue)
        {
            // KlinikId degeri parametreyle eslesen veterinerleri secer.
            query = query.Where(v => v.KlinikId == klinikId.Value);
        }

        // Büyük/küçük harf duyarsız uzmanlık araması
        // Uzmanlik arama terimi bos degilse kismi metin eslesmesi uygular.
        if (!string.IsNullOrWhiteSpace(uzmanlik))
        {
            // Bosluklari kirpip kucuk harfe cevirerek buyuk/kucuk harf duyarsiz arama hazirlar.
            var aranan = uzmanlik.Trim().ToLower();
            // UzmanlikAlani icinde aranan metni barindiran hekimleri filtreler.
            query = query.Where(v => v.UzmanlikAlani.ToLower().Contains(aranan));
        }

        // Filtrelenmis veterinerleri ada gore siralayip veritabanindan bellege ceker.
        var liste = await query.OrderBy(v => v.AdSoyad).ToListAsync();

        // Entity nesneleri doğrudan dışarı verilmez; temiz DTO'ya dönüştürülür.
        // Her Veteriner varligini alt hizmet ve sirali musaitlik DTO'lariyla birlikte VeterinerListDto'ya cevirir.
        return liste.Select(v => new VeterinerListDto
        {
            // Veteriner ID bilgisini atar.
            Id = v.Id,
            // Veterinerin ad soyadini atar.
            AdSoyad = v.AdSoyad,
            // Veterinerin unvanini (Uzm. Vet. Hek. vb.) atar.
            Unvan = v.Unvan,
            // Veterinerin uzmanlik alanini atar.
            UzmanlikAlani = v.UzmanlikAlani,
            // Veterinerin biyografi metnini atar.
            Biyografi = v.Biyografi,
            // Veterinerin bagli oldugu klinik ID'sini atar.
            KlinikId = v.KlinikId,
            // Klinik adini (null ise bos string) atar.
            KlinikAdi = v.Klinik?.Ad ?? string.Empty,
            // Veterinerin aktiflik durumunu atar.
            AktifMi = v.AktifMi,
            // Veterinerin verebildigi aktif hizmetleri HizmetOzetDto listesine donusturur.
            Hizmetler = v.VeterinerHizmetler
                // Yalnizca null olmayan ve aktif durumdaki hizmetleri suzer.
                .Where(vh => vh.Hizmet != null && vh.Hizmet.AktifMi)
                // Her ara tablo kaydini hafif HizmetOzetDto nesnesine projekte eder.
                .Select(vh => new HizmetOzetDto
                {
                    // Hizmetin ID'sini atar.
                    Id = vh.Hizmet!.Id,
                    // Hizmetin adini atar.
                    Ad = vh.Hizmet.Ad,
                    // Hizmetin dakika cinsinden suresini atar.
                    SureDakika = vh.Hizmet.SureDakika,
                    // Hizmetin ucretini atar.
                    Ucret = vh.Hizmet.Ucret,
                    // Klinigin adini atar.
                    KlinikAdi = v.Klinik?.Ad ?? string.Empty
                })
                // Hizmet listesini alfabetik olarak ada gore artan siralar.
                .OrderBy(h => h.Ad)
                // Alt hizmet koleksiyonunu List<HizmetOzetDto> olarak somutlastirir.
                .ToList(),
            // Pazar (0) yerine Pazartesi (1) başa gelecek şekilde haftalık sıralama
            // Hekimin aktif musaitlik bloklarini Pazartesi..Pazar sirasina gore DTO'ya cevirir.
            Musaitlikler = v.Musaitlikler
                // Sadece aktif musaitlik bloklarini filtreler.
                .Where(m => m.AktifMi)
                // .NET DayOfWeek'te Sunday=0 oldugu icin Pazar gununu 7'ye esleyerek haftayi Pazartesi(1)'den baslatir.
                .OrderBy(m => m.Gun == DayOfWeek.Sunday ? 7 : (int)m.Gun)
                // Ayni gun icindeki bloklari baslangic saatine gore artan siralar.
                .ThenBy(m => m.BaslangicSaati)
                // Her musaitlik kaydini ekrana hazir MusaitlikDto nesnesine donusturur.
                .Select(m => new MusaitlikDto
                {
                    // Musaitlik kaydinin ID'sini atar.
                    Id = m.Id,
                    // Haftanin gunu enum degerini atar.
                    Gun = m.Gun,
                    // Enum degerini Turkce gun adina (Pazartesi vb.) cevirip atar.
                    GunAdi = GunAdiGetir(m.Gun),
                    // Baslangic saatini "HH:mm" biciminde metne cevirir.
                    BaslangicSaati = m.BaslangicSaati.ToString("HH:mm"),
                    // Bitis saatini "HH:mm" biciminde metne cevirir.
                    BitisSaati = m.BitisSaati.ToString("HH:mm"),
                    // Musaitlik blogunun aktiflik durumunu atar.
                    AktifMi = m.AktifMi
                })
                // Alt musaitlik koleksiyonunu List<MusaitlikDto> olarak somutlastirir.
                .ToList()
        }).ToList();
    }

    // Verilen ID'ye sahip veterineri tum alt iliskileriyle birlikte getirir.
    public async Task<Veteriner?> IdIleGetirAsync(int id)
    {
        // Veterinerler tablosundan ilgili kaydi klinik, kullanici, hizmet ve musaitliklerle ceker.
        return await db.Veterinerler
            // Bagli Klinik kaydini yukler.
            .Include(v => v.Klinik)
            // Bagli Identity User kaydini yukler.
            .Include(v => v.User)
            // Coktan-coka VeterinerHizmetler ara tablo kayitlarini yukler.
            .Include(v => v.VeterinerHizmetler)
                // Ara tablo uzerinden Hizmet detaylarini yukler.
                .ThenInclude(vh => vh.Hizmet)
            // Haftalik musaitlik bloklarini yukler.
            .Include(v => v.Musaitlikler)
            // ID'si eslesen ilk veterineri getirir; yoksa null doner.
            .FirstOrDefaultAsync(v => v.Id == id);
    }

    /// <summary>
    /// Giriş yapmış bir veteriner kullanıcının Identity UserId bilgisiyle profil kaydını bulur.
    /// </summary>
    // Verilen Identity UserId ile eslesen veteriner hekim profilini klinigiyle birlikte getirir.
    public async Task<Veteriner?> UserIdIleGetirAsync(string userId)
    {
        // Veterinerler tablosunda UserId eslesmesine gore ilk profili ceker.
        return await db.Veterinerler
            // Veterinerin klinigini sorguya dahil eder.
            .Include(v => v.Klinik)
            // UserId alani giris yapan kullanici ID'sine esit olan ilk kaydi getirir.
            .FirstOrDefaultAsync(v => v.UserId == userId);
    }

    /// <summary>
    /// Yeni veteriner hekim oluşturur ve seçilen hizmetleri VeterinerHizmetler ara tablosuna kaydeder.
    /// </summary>
    // Yeni bir veteriner profilini klinik, benzersiz kullanici eslesmesi ve hizmet iliskileriyle olusturur.
    public async Task<ServiceResult<Veteriner>> OlusturAsync(Veteriner veteriner, IEnumerable<int> hizmetIds)
    {
        // Secilen KlinikId'nin gercekten var olup olmadigini kontrol eder.
        var klinikVar = await db.Klinikler.AnyAsync(k => k.Id == veteriner.KlinikId);
        // Klinik bulunamazsa 400 BadRequest doner.
        if (!klinikVar)
        {
            // Gecersiz klinik ID mesajini dondurur.
            return ServiceResult<Veteriner>.Fail("Seçilen klinik bulunamadı.");
        }

        // Aynı sistem kullanıcı hesabı birden fazla hekim profiline bağlanamaz
        // Eger bir Identity UserId secildiyse bu hesabin baska bir hekime bagli olmadigini dogrular.
        if (!string.IsNullOrWhiteSpace(veteriner.UserId))
        {
            // Ayni UserId'yi kullanan baska bir Veteriner kaydi var mi sorgular.
            var zatenBagli = await db.Veterinerler.AnyAsync(v => v.UserId == veteriner.UserId);
            // Baska bir profile zaten bagliysa 409 Conflict doner.
            if (zatenBagli)
            {
                // Bire-bir kullanici-hekim iliskisi ihlalini engeller.
                return ServiceResult<Veteriner>.Conflict("Seçilen kullanıcı hesabı zaten başka bir veteriner profiline bağlı.");
            }
        }
        // Bos veya bosluk karakterinden olusan UserId gelmisse veritabanina temiz sekilde null yazar.
        else
        {
            // Kullanici baglantisi olmadigini belirtmek icin null atar.
            veteriner.UserId = null;
        }

        // Yeni veterineri EF Core ekleme listesine alir.
        db.Veterinerler.Add(veteriner);
        // Veterinerin otomatik uretilen birincil anahtar (Id) degerini almak icin once veritabanina kaydeder.
        await db.SaveChangesAsync();

        // Seçilen hizmet ID'lerinin veritabanında geçerli olduğunu doğrulayıp ara tabloya ekle
        // Tekrarli hizmet ID'lerini Distinct() ile tekillestirip listeye cevirir.
        var uniqueHizmetIds = hizmetIds.Distinct().ToList();
        // En az bir hizmet secildiyse gecerlilik dogrulamasi yaparak ara tabloya ekler.
        if (uniqueHizmetIds.Count > 0)
        {
            // Gelen ID'ler arasindan Hizmetler tablosunda gercekten mevcut olanlarin ID'lerini ceker.
            var gecerliIds = await db.Hizmetler
                // SQL IN (...) sorgusu ile yalnizca listede bulunan hizmetleri filtreler.
                .Where(h => uniqueHizmetIds.Contains(h.Id))
                // Sadece ID kolonunu secerek hafif sorgu calistirir.
                .Select(h => h.Id)
                // Gecerli hizmet ID'lerini liste olarak ceker.
                .ToListAsync();

            // Her gecerli hizmet ID'si icin VeterinerHizmet ara tablosuna bir eslesme kaydi ekler.
            foreach (var hid in gecerliIds)
            {
                // Veteriner ile hizmet arasindaki coktan-coka baglanti nesnesini olusturup ekler.
                db.VeterinerHizmetler.Add(new VeterinerHizmet
                {
                    // Yeni olusturulan veterinerin ID'sini baglar.
                    VeterinerId = veteriner.Id,
                    // Dogrulanmis hizmet ID'sini baglar.
                    HizmetId = hid
                });
            }

            // Tum VeterinerHizmet eslesmelerini tek islemde veritabanina kaydeder.
            await db.SaveChangesAsync();
        }

        // Olusturulan veterineri 201 Created durum koduyla dondurur.
        return ServiceResult<Veteriner>.Ok(veteriner, 201);
    }

    /// <summary>
    /// Hekimin bilgilerini ve verebildiği hizmet listesini günceller.
    /// </summary>
    // Mevcut bir veteriner profilini ve coktan-coka hizmet iliskilerini gunceller.
    public async Task<ServiceResult<Veteriner>> GuncelleAsync(Veteriner veteriner, IEnumerable<int> hizmetIds)
    {
        // Guncellenecek veterineri mevcut hizmet eslesmeleriyle birlikte veritabanindan ceker.
        var mevcut = await db.Veterinerler
            // Eski hizmet eslesmelerini silebilmek icin VeterinerHizmetler koleksiyonunu yukler.
            .Include(v => v.VeterinerHizmetler)
            // ID'si eslesen veterineri getirir.
            .FirstOrDefaultAsync(v => v.Id == veteriner.Id);

        // Veteriner bulunamazsa 404 NotFound doner.
        if (mevcut is null)
        {
            // Bulunamayan veteriner icin hata sonucu dondurur.
            return ServiceResult<Veteriner>.NotFound("Veteriner hekim bulunamadı.");
        }

        // Kullanici hesabi baglantisi verildiyse baska bir hekime (kendisi haric) bagli olup olmadigini kontrol eder.
        if (!string.IsNullOrWhiteSpace(veteriner.UserId))
        {
            // Ayni UserId'yi kullanan farkli ID'li baska bir veteriner kaydi var mi sorgular.
            var baskaBagli = await db.Veterinerler.AnyAsync(v => v.UserId == veteriner.UserId && v.Id != veteriner.Id);
            // Baska bir hekime bagliysa 409 Conflict doner.
            if (baskaBagli)
            {
                // Cift profil baglantisini engelleyen hata doner.
                return ServiceResult<Veteriner>.Conflict("Seçilen kullanıcı hesabı başka bir veteriner profiline bağlı.");
            }
            // Dogrulanan UserId degerini mevcut profile atar.
            mevcut.UserId = veteriner.UserId;
        }
        // UserId bos birakildiysa kullanici hesabi baglantisini kaldirir.
        else
        {
            // Mevcut UserId baglantisini null olarak temizler.
            mevcut.UserId = null;
        }

        // Veterinerin calistigi klinik ID'sini gunceller.
        mevcut.KlinikId = veteriner.KlinikId;
        // Veterinerin ad soyad bilgisini gunceller.
        mevcut.AdSoyad = veteriner.AdSoyad;
        // Veterinerin unvanini gunceller.
        mevcut.Unvan = veteriner.Unvan;
        // Veterinerin uzmanlik alanini gunceller.
        mevcut.UzmanlikAlani = veteriner.UzmanlikAlani;
        // Veterinerin biyografi bilgisini gunceller.
        mevcut.Biyografi = veteriner.Biyografi;
        // Veterinerin aktif/pasif durumunu gunceller.
        mevcut.AktifMi = veteriner.AktifMi;

        // Önce eski hizmet eşleşmeleri temizlenir, ardından güncel seçimler eklenir
        // Mevcut tum VeterinerHizmetler kayitlarini toplu olarak silinmek uzere isaretler.
        db.VeterinerHizmetler.RemoveRange(mevcut.VeterinerHizmetler);
        // Yeni gelen hizmet ID listesini tekrar edenlerden arindirarak tekillestirir.
        var uniqueHizmetIds = hizmetIds.Distinct().ToList();
        // Yeni secilen hizmet varsa veritabaninda gecerli olanlari bulup tekrar ekler.
        if (uniqueHizmetIds.Count > 0)
        {
            // Gonderilen ID'lerden Hizmetler tablosunda gercekten var olanlari ceker.
            var gecerliIds = await db.Hizmetler
                // SQL IN filtresiyle eslesen hizmetleri secer.
                .Where(h => uniqueHizmetIds.Contains(h.Id))
                // Yalnizca ID kolonunu projekte eder.
                .Select(h => h.Id)
                // Gecerli ID listesini veritabanindan ceker.
                .ToListAsync();

            // Her gecerli hizmet ID'si icin yeni ara tablo kaydi olusturur.
            foreach (var hid in gecerliIds)
            {
                // Veteriner ve hizmet arasinda yeni baglanti ekler.
                db.VeterinerHizmetler.Add(new VeterinerHizmet
                {
                    // Mevcut veteriner ID'sini atar.
                    VeterinerId = mevcut.Id,
                    // Secilen hizmet ID'sini atar.
                    HizmetId = hid
                });
            }
        }

        // Profil guncellemesi, eski eslesme silinmesi ve yeni eslesmelerin eklenmesini tek transaction'da kaydeder.
        await db.SaveChangesAsync();
        // Guncellenmis veteriner kaydini 200 OK ile dondurur.
        return ServiceResult<Veteriner>.Ok(mevcut);
    }

    // Bagli randevusu bulunmayan veteriner hekim kaydini veritabanindan siler.
    public async Task<ServiceResult> SilAsync(int id)
    {
        // Silinecek veterineri bagli randevulariyla birlikte veritabanindan ceker.
        var veteriner = await db.Veterinerler
            // Randevu gecmisi olup olmadigini kontrol etmek icin Randevular koleksiyonunu yukler.
            .Include(v => v.Randevular)
            // ID'si eslesen ilk veterineri getirir.
            .FirstOrDefaultAsync(v => v.Id == id);

        // Veteriner bulunamazsa 404 NotFound doner.
        if (veteriner is null)
        {
            // Bulunamayan hekim icin hata sonucu dondurur.
            return ServiceResult.NotFound("Veteriner hekim bulunamadı.");
        }

        // Is kurali: Hekime ait gecmis veya aktif randevular varsa veri butunlugu icin silmeyi engeller.
        if (veteriner.Randevular.Count > 0)
        {
            // 409 Conflict donerek hekimi silmek yerine pasife almayi onerir.
            return ServiceResult.Conflict("Bu veteriner hekime ait randevu kayıtları bulunduğu için silinemez. Hekimi pasif duruma alabilirsiniz.");
        }

        // Veterineri EF Core silinecekler listesine ekler.
        db.Veterinerler.Remove(veteriner);
        // Silme islemini veritabanina yansitir (DELETE).
        await db.SaveChangesAsync();
        // Basarili silme sonucunu dondurur.
        return ServiceResult.Ok();
    }

    // Belirli bir veterinerin tum haftalik musaitlik bloklarini Pazartesi'den Pazar'a sirali getirir.
    public async Task<List<VeterinerMusaitlik>> MusaitlikleriGetirAsync(int veterinerId)
    {
        // VeterinerMusaitlikler tablosundan yalnizca ilgili veterinere ait kayitlari salt okunur ceker.
        var liste = await db.VeterinerMusaitlikler
            // VeterinerId eslesmesine gore filtreler.
            .Where(m => m.VeterinerId == veterinerId)
            // Salt okuma oldugu icin izlemeyi kapatir.
            .AsNoTracking()
            // Kayitlari bellege ceker.
            .ToListAsync();

        // Bellek uzerinde Pazartesi(1)..Cumartesi(6), Pazar(7) seklinde ve baslangic saatine gore siralayip dondurur.
        return liste
            // Pazar (0) degerini 7'ye donusturerek haftanin son gunune alir.
            .OrderBy(m => m.Gun == DayOfWeek.Sunday ? 7 : (int)m.Gun)
            // Ayni gundeki bloklari baslangic saatine gore artan siralar.
            .ThenBy(m => m.BaslangicSaati)
            // Sirali listeyi somutlastirir.
            .ToList();
    }

    /// <summary>
    /// Hekime yeni haftalık müsaitlik bloğu ekler.
    /// 3 iş kuralını kontrol eder: Başlangıç &lt; Bitiş, klinik saatleri içinde olma ve aynı günde çakışma olmaması.
    /// </summary>
    // Veteriner icin yeni bir haftalik musaitlik blogunu saat sinirlari ve cakisma kontroluyle ekler.
    public async Task<ServiceResult<VeterinerMusaitlik>> MusaitlikEkleAsync(VeterinerMusaitlik musaitlik)
    {
        // Kural 1: Baslangic saati bitis saatine esit veya bitis saatinden sonra olamaz.
        if (musaitlik.BaslangicSaati >= musaitlik.BitisSaati)
        {
            // Gecersiz saat araligi icin 400 BadRequest doner.
            return ServiceResult<VeterinerMusaitlik>.Fail("Başlangıç saati bitiş saatinden önce olmalıdır.");
        }

        // Musaitlik eklenecek veterineri bagli kliniginin acilis/kapanis saatleriyle birlikte ceker.
        var veteriner = await db.Veterinerler
            // Klinik calisma saatlerini kontrol edebilmek icin Klinik iliskisini yukler.
            .Include(v => v.Klinik)
            // VeterinerId ile eslesen hekimi getirir.
            .FirstOrDefaultAsync(v => v.Id == musaitlik.VeterinerId);

        // Veteriner bulunamazsa 404 NotFound doner.
        if (veteriner is null)
        {
            // Bulunamayan hekim icin hata dondurur.
            return ServiceResult<VeterinerMusaitlik>.NotFound("Veteriner hekim bulunamadı.");
        }

        // Hekim müsaitliği bağlı olduğu kliniğin açılış/kapanış saatlerini aşamaz
        // Kural 2: Klinik tanimliysa hekimin musaitligi klinigin acilis saatinden erken, kapanis saatinden gec olamaz.
        if (veteriner.Klinik is not null &&
            (musaitlik.BaslangicSaati < veteriner.Klinik.AcilisSaati || musaitlik.BitisSaati > veteriner.Klinik.KapanisSaati))
        {
            // Klinik calisma saatlerini asan aralik icin aciklayici 400 BadRequest hatasi doner.
            return ServiceResult<VeterinerMusaitlik>.Fail(
                $"Müsaitlik saatleri klinik çalışma saatleri ({veteriner.Klinik.AcilisSaati:HH:mm} - {veteriner.Klinik.KapanisSaati:HH:mm}) içinde olmalıdır.");
        }

        // İki zaman aralığı çakışma formülü: A.Baslangic < B.Bitis && A.Bitis > B.Baslangic
        // Kural 3: Ayni veterinerin ayni gununde yeni aralikla kesisen baska bir musaitlik blogu var mi veritabaninda sorgular.
        var cakisma = await db.VeterinerMusaitlikler.AnyAsync(m =>
            // Ayni veterinere ait kayitlari kontrol eder.
            m.VeterinerId == musaitlik.VeterinerId &&
            // Ayni haftanin gunundeki kayitlari kontrol eder.
            m.Gun == musaitlik.Gun &&
            // Mevcut blogun baslangici yeni blogun bitisinden onceyse VE
            m.BaslangicSaati < musaitlik.BitisSaati &&
            // Mevcut blogun bitisi yeni blogun baslangicindan sonraysa iki zaman araligi cakisir.
            m.BitisSaati > musaitlik.BaslangicSaati);

        // Cakisan blok tespit edilirse 409 Conflict doner.
        if (cakisma)
        {
            // Ayni gunde ust uste binen musaitlik eklenmesini engeller.
            return ServiceResult<VeterinerMusaitlik>.Conflict("Aynı gün için mevcut bir müsaitlik aralığı ile çakışma var.");
        }

        // Yeni musaitlik blogunu EF Core ekleme listesine alir.
        db.VeterinerMusaitlikler.Add(musaitlik);
        // Kaydi veritabanina yazar (INSERT).
        await db.SaveChangesAsync();
        // Olusturulan musaitlik kaydini 201 Created ile dondurur.
        return ServiceResult<VeterinerMusaitlik>.Ok(musaitlik, 201);
    }

    // Belirli bir veterinere ait musaitlik kaydini cift ID (kayit ID + veteriner ID) dogrulamasiyla siler.
    public async Task<ServiceResult> MusaitlikSilAsync(int musaitlikId, int veterinerId)
    {
        // IDOR/sahiplik korumasi: Hem musaitlikId hem de VeterinerId eslesen kaydi arar (baska hekimin blogu silinemez).
        var kayit = await db.VeterinerMusaitlikler
            // Iki anahtarin birden eslestigi ilk kaydi getirir.
            .FirstOrDefaultAsync(m => m.Id == musaitlikId && m.VeterinerId == veterinerId);

        // Kayit bulunamazsa (veya baska veterinere aitse) 404 NotFound doner.
        if (kayit is null)
        {
            // Bulunamayan musaitlik kaydi icin hata sonucu dondurur.
            return ServiceResult.NotFound("Müsaitlik kaydı bulunamadı.");
        }

        // Musaitlik kaydini EF Core silinecekler listesine ekler.
        db.VeterinerMusaitlikler.Remove(kayit);
        // Silme islemini veritabanina yansitir (DELETE).
        await db.SaveChangesAsync();
        // Basarili silme sonucunu dondurur.
        return ServiceResult.Ok();
    }

    /// <summary>DayOfWeek enum değerini Türkçe gün adına çevirir.</summary>
    // .NET DayOfWeek enum degerini pattern matching (switch expression) ile Turkce gun ismine esler.
    public static string GunAdiGetir(DayOfWeek gun) => gun switch
    {
        // Pazartesi gununu dondurur.
        DayOfWeek.Monday => "Pazartesi",
        // Sali gununu dondurur.
        DayOfWeek.Tuesday => "Salı",
        // Carsamba gununu dondurur.
        DayOfWeek.Wednesday => "Çarşamba",
        // Persembe gununu dondurur.
        DayOfWeek.Thursday => "Perşembe",
        // Cuma gununu dondurur.
        DayOfWeek.Friday => "Cuma",
        // Cumartesi gununu dondurur.
        DayOfWeek.Saturday => "Cumartesi",
        // Pazar gununu dondurur.
        DayOfWeek.Sunday => "Pazar",
        // Beklenmeyen bir enum degeri gelirse varsayilan metin karsiligini dondurur.
        _ => gun.ToString()
    };
}
