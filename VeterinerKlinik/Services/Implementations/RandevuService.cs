// Entity Framework Core sorgulama, Include ve asenkron calistirma uzanti metotlarini dahil eder.
using Microsoft.EntityFrameworkCore;
// ApplicationDbContext veritabani baglami sinifini dahil eder.
using VeterinerKlinik.Data;
// RandevuDto, UygunHekimDto, RandevuOlusturDto ve RandevuGuncelleDto siniflarini dahil eder.
using VeterinerKlinik.DTOs;
// Ortak servis sonuc zarfi (ServiceResult) ad alanini dahil eder.
using VeterinerKlinik.DTOs.Common;
// Randevu, Hizmet, Veteriner ve RandevuDurumu gibi model ve enum tiplerini dahil eder.
using VeterinerKlinik.Models;
// IRandevuService arayuzunu dahil eder.
using VeterinerKlinik.Services.Interfaces;

// Servis gerceklestirimlerinin bulundugu ad alanini tanimlar.
namespace VeterinerKlinik.Services.Implementations;

/// <summary>
/// Sistemin kalbi olan ortak Randevu Servisi.
/// Uygun saat hesaplama, hizmet süresi dahil çakışma kontrolü, onay/red/muayene notu
/// ve IDOR koruması tek bir merkezde yazılmıştır.
/// MVC (RandevularController, VeterinerPanelController, Admin), REST API ve MCP Araçları aynı koddan beslenir.
/// </summary>
// Primary constructor ile veritabani baglamini (db) alir ve IRandevuService arayuzunu uygular.
public class RandevuService(ApplicationDbContext db) : IRandevuService
{
    /// <summary>
    /// Seçilen hizmet ve tarih için uygun veteriner hekimleri ve boş saat dilimlerini hesaplar.
    /// Hem /api/veterinerler/uygun hem MCP 'uygun_saatler' aracı hem de Randevu Al ekranındaki AJAX bu metodu çağırır.
    /// </summary>
    // Belirtilen hizmet ve tarih icin tum uygun hekimlerin bos randevu slotlarini hesaplar.
    public async Task<ServiceResult<List<UygunHekimDto>>> UygunSaatleriGetirAsync(int hizmetId, DateOnly tarih)
    {
        // Bugunun tarihini saat bilgisinden bagimsiz DateOnly tipinde alir.
        var bugun = DateOnly.FromDateTime(DateTime.Today);
        // Sorgulanan tarih bugunden onceyse gecmis tarihe randevu bakilamayacagi icin hata doner.
        if (tarih < bugun)
        {
            // Gecmis tarih engeli icin 400 BadRequest dondurur.
            return ServiceResult<List<UygunHekimDto>>.Fail("Geçmiş bir tarih için uygun saat sorgulanamaz.");
        }

        // 1. Hizmet aktif mi? (Hizmet süresi slot hesaplamasında doğrudan kullanılır)
        // Secilen hizmetin varligini ve aktifligini bagli klinigiyle birlikte salt okunur olarak sorgular.
        var hizmet = await db.Hizmetler
            // Hizmetin ait oldugu Klinik bilgisini sorguya dahil eder.
            .Include(h => h.Klinik)
            // Salt okuma oldugu icin degisiklik takibini kapatir.
            .AsNoTracking()
            // ID'si eslesen ve aktif olan ilk hizmeti getirir; yoksa null doner.
            .FirstOrDefaultAsync(h => h.Id == hizmetId && h.AktifMi);

        // Hizmet bulunamazsa veya pasifse 404 NotFound doner.
        if (hizmet is null)
        {
            // Gecersiz veya pasif hizmet hatasi dondurur.
            return ServiceResult<List<UygunHekimDto>>.NotFound("Seçilen hizmet bulunamadı veya aktif değil.");
        }

        // Secilen tarihin baslangic anini (00:00:00) DateTime olarak hesaplar.
        var gunBaslangic = tarih.ToDateTime(TimeOnly.MinValue);
        // Secilen tarihin bitis anini (23:59:59.9999999) DateTime olarak hesaplar.
        var gunBitis = tarih.ToDateTime(TimeOnly.MaxValue);
        // Secilen tarihin haftanin hangi gunune (Pazartesi..Pazar) denk geldigini bulur.
        var hedefGun = tarih.DayOfWeek;

        // 2. Bu hizmeti verebilen tüm aktif veteriner hekimleri müsaitlikleriyle birlikte çek
        // Secilen hizmeti verebilen aktif hekimleri klinikleri, musaitlikleri ve hizmet iliskileriyle ceker.
        var veterinerler = await db.Veterinerler
            // Klinik acilis/kapanis saatleri ve adi icin Klinik iliskisini yukler.
            .Include(v => v.Klinik)
            // Hekimin haftalik calisma bloklarini hesaplamak icin Musaitlikler iliskisini yukler.
            .Include(v => v.Musaitlikler)
            // Hizmet eslesmesi kontrolu icin VeterinerHizmetler ara tablosunu yukler.
            .Include(v => v.VeterinerHizmetler)
            // Hekim aktif, klinigi aktif ve ilgili hizmetId'yi verebilen veterinerleri filtreler.
            .Where(v => v.AktifMi &&
                        v.Klinik != null && v.Klinik.AktifMi &&
                        v.VeterinerHizmetler.Any(vh => vh.HizmetId == hizmetId))
            // Sadece okuma yapilacagi icin degisiklik izlemeyi kapatir.
            .AsNoTracking()
            // Sonuclari hekim ad soyadina gore alfabetik siralar.
            .OrderBy(v => v.AdSoyad)
            // Uygun aday veteriner listesini veritabanindan ceker.
            .ToListAsync();

        // Tek sorguda dolu randevulari cekebilmek icin aday veterinerlerin ID listesini cikarir.
        var vetIds = veterinerler.Select(v => v.Id).ToList();

        // 3. O gün için bu hekimlerin dolu (Reddedildi/İptalEdildi olmayan) tüm randevularını tek sorguda getir
        // N+1 sorgu sorununu onlemek icin tum aday hekimlerin o gundeki gecerli randevularini tek SQL sorgusuyla alir.
        var doluRandevular = await db.Randevular
            // Yalnizca secilen hekimlere ait, hedef gun araliginda ve red/iptal edilmemis randevulari filtreler.
            .Where(r => vetIds.Contains(r.VeterinerId) &&
                        r.BaslangicZamani >= gunBaslangic &&
                        r.BaslangicZamani <= gunBitis &&
                        r.Durum != RandevuDurumu.Reddedildi &&
                        r.Durum != RandevuDurumu.IptalEdildi)
            // Salt okuma oldugu icin degisiklik takibini kapatir.
            .AsNoTracking()
            // Dolu randevulari bellege liste olarak ceker.
            .ToListAsync();

        // Bos saati olan hekimleri toplayacagimiz sonuc listesini baslatir.
        var sonuc = new List<UygunHekimDto>();
        // Gecmis saatleri elemek icin sunucunun mevcut tarih/saat degerini alir.
        var simdi = DateTime.Now;
        // Slot uretim adim araligi: Hizmet suresi 30 dakikadan kisaysa 20 dk, degilse 30 dk araliklarla slot uretir.
        var adimDakika = hizmet.SureDakika < 30 ? 20 : 30; // Slot ızgara aralığı (20 veya 30 dk)

        // Her aday veteriner hekim icin o gundeki uygun saat dilimlerini tek tek hesaplar.
        foreach (var vet in veterinerler)
        {
            // Hekimin ilgili haftanın günündeki çalışma blokları
            // Veterinerin hedef gune ait aktif musaitlik bloklarini baslangic saatine gore siralayarak alir.
            var gunlukMusaitlikler = vet.Musaitlikler
                // Sadece aktif ve hedef gun (DayOfWeek) ile eslesen bloklari secer.
                .Where(m => m.AktifMi && m.Gun == hedefGun)
                // Bloklari erken saatten gec saate dogru artan siralar.
                .OrderBy(m => m.BaslangicSaati)
                // Bellek ici filtre sonucunu listeye cevirir.
                .ToList();

            // Hekimin hedef gunde hic calisma blogu yoksa sonraki hekime gecer.
            if (gunlukMusaitlikler.Count == 0)
            {
                // Bu hekim o gun calismadigi icin dongunun bu adimini atlar.
                continue; // Hekim o gün çalışmıyorsa atla
            }

            // O gunun tum dolu randevularindan sadece bu veteriner hekime ait olanlari ayirir.
            var vetRandevulari = doluRandevular.Where(r => r.VeterinerId == vet.Id).ToList();
            // Bu hekim icin bulunacak musait "HH:mm" saat etiketlerini tutacak listeyi olusturur.
            var uygunSaatler = new List<string>();

            // Hekimin o gundeki her calisma blogu (ornegin 09:00-12:00 ve 13:00-17:00) uzerinde doner.
            foreach (var blok in gunlukMusaitlikler)
            {
                // Hekim müsaitliği ile kliniğin açılış/kapanış saatlerinin kesişimini al
                // Klinigin acilis saatini alir; klinik null ise gunun en basi (00:00) kabul edilir.
                var klinikAcilis = vet.Klinik?.AcilisSaati ?? TimeOnly.MinValue;
                // Klinigin kapanis saatini alir; klinik null ise gunun en sonu kabul edilir.
                var klinikKapanis = vet.Klinik?.KapanisSaati ?? TimeOnly.MaxValue;

                // Kesisim baslangici: Hekim blogunun baslangici ile klinik acilisindan hangisi daha gecse onu alir (Max).
                var blokBaslangic = blok.BaslangicSaati > klinikAcilis ? blok.BaslangicSaati : klinikAcilis;
                // Kesisim bitisi: Hekim blogunun bitisi ile klinik kapanisindan hangisi daha erkense onu alir (Min).
                var blokBitis = blok.BitisSaati < klinikKapanis ? blok.BitisSaati : klinikKapanis;

                // Kesisim bos ise (baslangic >= bitis) bu blokta calisilamaz, sonraki bloga gecer.
                if (blokBaslangic >= blokBitis)
                {
                    // Gecerli saat araligi kalmadigi icin bu blogu atlar.
                    continue;
                }

                // Aday saat dilimlerini hizmet süresi (SureDakika) blok bitişini aşmayacak şekilde üret
                // Slot taramasi icin blok baslangicini tarihle birlestirerek tam DateTime degerine cevirir.
                var adayBaslangicDt = tarih.ToDateTime(blokBaslangic);
                // Blok bitisini tarihle birlestirerek ust sinir DateTime degerine cevirir.
                var blokBitisDt = tarih.ToDateTime(blokBitis);

                // Aday randevunun bitis saati (adayBaslangicDt + SureDakika) blok bitisini asmadigi surece slot uretir.
                while (adayBaslangicDt.AddMinutes(hizmet.SureDakika) <= blokBitisDt)
                {
                    // Bu aday slotun hizmet suresi eklendikten sonraki tam bitis zamanini hesaplar.
                    var adayBitisDt = adayBaslangicDt.AddMinutes(hizmet.SureDakika);

                    // Bugün için geçmiş saatleri ele; yalnızca gelecekteki saatleri değerlendir
                    // Anlik saatten en az 5 dakika ileride olan slotlari gecerli kabul eder (son dakika tamponu).
                    if (adayBaslangicDt > simdi.AddMinutes(5))
                    {
                        // Çakışma formülü: Mevcut randevu ile [adayBaslangicDt, adayBitisDt] kesişiyor mu?
                        // Mevcut randevu [r.BaslangicZamani, r.BitisZamani] ile aday [adayBaslangicDt, adayBitisDt] kesisiyorsa cakisma vardir.
                        var cakismaVar = vetRandevulari.Any(r =>
                            r.BaslangicZamani < adayBitisDt && r.BitisZamani > adayBaslangicDt);

                        // Hicbir mevcut randevu ile cakisma yoksa bu saat dilimini uygun saatler listesine ekler.
                        if (!cakismaVar)
                        {
                            // Saati "HH:mm" (ornegin "10:30") formatinda listeye ekler.
                            uygunSaatler.Add(adayBaslangicDt.ToString("HH:mm"));
                        }
                    }

                    // Sonraki aday slotu test etmek icin baslangic zamanini adimDakika (20 veya 30 dk) ileri tasir.
                    adayBaslangicDt = adayBaslangicDt.AddMinutes(adimDakika);
                }
            }

            // Hekimin o gun icin en az bir bos saat dilimi varsa sonuc DTO listesine ekler.
            if (uygunSaatler.Count > 0)
            {
                // Hekim, hizmet, tarih ve uygun saat dizisini iceren UygunHekimDto nesnesini olusturup ekler.
                sonuc.Add(new UygunHekimDto
                {
                    // Veteriner ID bilgisini atar.
                    VeterinerId = vet.Id,
                    // Unvan ve ad soyadi birlestirip kenar bosluklarini temizler.
                    VeterinerTamAd = $"{vet.Unvan} {vet.AdSoyad}".Trim(),
                    // Hekimin uzmanlik alanini atar.
                    UzmanlikAlani = vet.UzmanlikAlani,
                    // Klinigin adini (yoksa bos string) atar.
                    KlinikAdi = vet.Klinik?.Ad ?? string.Empty,
                    // Secilen hizmetin ID'sini atar.
                    HizmetId = hizmet.Id,
                    // Secilen hizmetin adini atar.
                    HizmetAdi = hizmet.Ad,
                    // Secilen hizmetin suresini (dakika) atar.
                    SureDakika = hizmet.SureDakika,
                    // Secilen hizmetin ucretini atar.
                    Ucret = hizmet.Ucret,
                    // Tarihi ISO "yyyy-MM-dd" formatinda metne cevirip atar.
                    Tarih = tarih.ToString("yyyy-MM-dd"),
                    // Hesaplanan bos saat dilimleri listesini atar.
                    UygunSaatler = uygunSaatler
                });
            }
        }

        // Uygun hekimler ve bos saatler listesini 200 OK ile dondurur.
        return ServiceResult<List<UygunHekimDto>>.Ok(sonuc);
    }

    // Kullanicinin kendi hayvanlarina ait (admin ise tum) randevulari DTO listesi olarak getirir.
    public async Task<List<RandevuDto>> KullanicininRandevulariniGetirAsync(string userId, bool isAdmin = false)
    {
        // Ortak Include zincirine sahip salt okunur temel randevu sorgusunu baslatir.
        var query = BaseRandevuQuery();
        // IDOR sahiplik filtresi: Admin degilse yalnizca kullanicinin kendi hayvanlarina ait randevulari getirir.
        if (!isAdmin)
        {
            // EvcilHayvan'in SahipId'si giris yapan kullaniciyla eslesen randevulari filtreler.
            query = query.Where(r => r.EvcilHayvan != null && r.EvcilHayvan.SahipId == userId);
        }

        // Randevulari en yeni baslangic zamanindan eskiye dogru azalan siralayip veritabanindan ceker.
        var liste = await query.OrderByDescending(r => r.BaslangicZamani).ToListAsync();
        // Her Randevu varligini ToDto yardimcisi ile RandevuDto'ya donusturup dondurur.
        return liste.Select(ToDto).ToList();
    }

    /// <summary>
    /// Veteriner hekime YALNIZCA kendisine atanmış randevuları döner (başka hekimin randevularını gizler).
    /// </summary>
    // Oturum acmis veteriner hekimin kendi randevularini IDOR korumasiyla getirir.
    public async Task<List<RandevuDto>> VeterinerinRandevulariniGetirAsync(string veterinerUserId)
    {
        // Temel sorgu uzerinden sadece ilgili veterinerin Identity UserId'sine atanmis randevulari ceker.
        var liste = await BaseRandevuQuery()
            // IDOR korumasi: Veteriner null degil ve UserId oturumdaki veterinerle eslesiyor olmalidir.
            .Where(r => r.Veteriner != null && r.Veteriner.UserId == veterinerUserId)
            // En yeni randevu ustte gorunecek sekilde BaslangicZamani'na gore azalan siralar.
            .OrderByDescending(r => r.BaslangicZamani)
            // Sorguyu veritabaninda calistirip liste olarak ceker.
            .ToListAsync();

        // Entity listesini DTO listesine cevirerek dondurur.
        return liste.Select(ToDto).ToList();
    }

    // Admin veya raporlama amacli tum randevulari opsiyonel durum ve veteriner filtreleriyle getirir.
    public async Task<List<RandevuDto>> TumRandevulariGetirAsync(RandevuDurumu? durum = null, int? veterinerId = null)
    {
        // Ortak iliskileri yukleyen temel randevu sorgusunu olusturur.
        var query = BaseRandevuQuery();

        // Durum filtresi verildiyse sadece o durumdaki randevulari secer.
        if (durum.HasValue)
        {
            // Randevu durumu parametreye esit olan kayitlari filtreler.
            query = query.Where(r => r.Durum == durum.Value);
        }

        // Veteriner ID filtresi verildiyse sadece o hekime ait randevulari secer.
        if (veterinerId.HasValue)
        {
            // VeterinerId degeri parametreye esit olan kayitlari filtreler.
            query = query.Where(r => r.VeterinerId == veterinerId.Value);
        }

        // Filtrelenmis randevulari en yeni tarihten eskiye dogru siralayip ceker.
        var liste = await query.OrderByDescending(r => r.BaslangicZamani).ToListAsync();
        // Entity listesini RandevuDto listesine donusturup dondurur.
        return liste.Select(ToDto).ToList();
    }

    // Tek bir randevuyu IDOR yetki kontroluyle cekip RandevuDto olarak dondurur.
    public async Task<ServiceResult<RandevuDto>> IdIleGetirYetkiliAsync(int id, string userId, bool isAdmin, bool isVeteriner)
    {
        // Once entity seviyesinde yetki ve varlik kontrolunu gerceklestiren metodu cagirir.
        var entityResult = await EntityIleGetirYetkiliAsync(id, userId, isAdmin, isVeteriner);
        // Yetki reddedildiyse veya kayit bulunamadiysa ayni durum kodu ve hata mesajiyla basarisiz doner.
        if (!entityResult.Succeeded || entityResult.Data is null)
        {
            // Alt metodun dondurdugu hata mesajini ve HTTP durum kodunu (403/404) aynen iletir.
            return ServiceResult<RandevuDto>.Fail(entityResult.ErrorMessage ?? "Randevu bulunamadı.", entityResult.StatusCode);
        }

        // Yetkili erisim basarili oldugundan entity'yi DTO'ya donusturup 200 OK ile dondurur.
        return ServiceResult<RandevuDto>.Ok(ToDto(entityResult.Data));
    }

    /// <summary>
    /// IDOR Korumalı tekil randevu erişimi:
    /// Yalnızca hayvanın sahibi, randevunun atandığı veteriner hekim veya Admin kaydı görüntüleyebilir.
    /// </summary>
    // Tekil bir randevu entity'sini uclu rol/sahiplik kontrolunden (Admin, Sahip, Atanmis Veteriner) gecirerek getirir.
    public async Task<ServiceResult<Randevu>> EntityIleGetirYetkiliAsync(int id, string userId, bool isAdmin, bool isVeteriner)
    {
        // Gerekirse guncelleme yapilabilmesi icin izleme acik (asNoTracking: false) olarak randevuyu ceker.
        var randevu = await BaseRandevuQuery(asNoTracking: false).FirstOrDefaultAsync(r => r.Id == id);
        // Randevu veritabaninda yoksa 404 NotFound doner.
        if (randevu is null)
        {
            // Bulunamayan randevu icin hata dondurur.
            return ServiceResult<Randevu>.NotFound("Randevu bulunamadı.");
        }

        // Cagiran kullanicinin randevudaki hayvanin gercek sahibi olup olmadigini kontrol eder.
        var sahipMi = randevu.EvcilHayvan?.SahipId == userId;
        // Cagiran kullanicinin Veteriner rolunde ve bu randevuya atanmis hekim olup olmadigini kontrol eder.
        var ilgiliVeterinerMi = isVeteriner && randevu.Veteriner?.UserId == userId;

        // IDOR kontrolu: Admin, hayvan sahibi veya ilgili veteriner degilse erisimi 403 Forbidden ile engeller.
        if (!isAdmin && !sahipMi && !ilgiliVeterinerMi)
        {
            // Yetkisiz erisim girisimini reddeder.
            return ServiceResult<Randevu>.Forbidden("Başka bir kullanıcıya ait randevu kaydına erişemezsiniz.");
        }

        // Yetki kontrolu basarili oldugu icin randevu varligini dondurur.
        return ServiceResult<Randevu>.Ok(randevu);
    }

    /// <summary>
    /// Yeni randevu oluşturur. Önce evcil hayvan sahipliğini, ardından tüm çalışma saati ve çakışma kurallarını doğrular.
    /// Başarılı olursa randevu her zaman 'Bekliyor' durumunda kaydedilir.
    /// </summary>
    // DTO uzerinden sahiplik ve 7 asamali cakisma kurallarini dogrulayarak yeni randevu olusturur.
    public async Task<ServiceResult<RandevuDto>> RandevuOlusturAsync(RandevuOlusturDto dto, string userId, bool isAdmin = false)
    {
        // Randevu alinmak istenen evcil hayvani sahip bilgisiyle birlikte veritabanindan ceker.
        var hayvan = await db.EvcilHayvanlar
            // Sahip bilgisini sorguya dahil eder.
            .Include(e => e.Sahip)
            // EvcilHayvanId ile eslesen hayvani getirir.
            .FirstOrDefaultAsync(e => e.Id == dto.EvcilHayvanId);

        // Hayvan bulunamazsa 404 NotFound doner.
        if (hayvan is null)
        {
            // Gecersiz EvcilHayvanId durumunda hata doner.
            return ServiceResult<RandevuDto>.NotFound("Evcil hayvan bulunamadı.");
        }

        // IDOR: Üye başka birinin evcil hayvanı adına randevu alamaz
        // Kullanici Admin degilse ve secilen hayvanin sahibi de degilse 403 Forbidden dondurur.
        if (!isAdmin && hayvan.SahipId != userId)
        {
            // Baska uyenin hayvani icin yetkisiz randevu olusturulmasini engeller.
            return ServiceResult<RandevuDto>.Forbidden("Başka bir üyeye ait evcil hayvan için randevu oluşturamazsınız.");
        }

        // Ortak çakışma ve müsaitlik kontrol motoru
        // Yeni kayit oldugu icin excludeRandevuId null verilerek 7 asamali merkezi kontrol motoru calistirilir.
        var kontrol = await CakismaVeKurallariKontrolEtAsync(
            dto.VeterinerId,
            dto.HizmetId,
            dto.EvcilHayvanId,
            dto.BaslangicZamani,
            excludeRandevuId: null);

        // Herhangi bir is kurali veya cakisma ihlali varsa ilgili hata ve durum koduyla geri doner.
        if (!kontrol.Succeeded || kontrol.Data is null)
        {
            // Kontrol motorundan gelen hata mesajini ve HTTP durum kodunu (400/404/409) iletir.
            return ServiceResult<RandevuDto>.Fail(kontrol.ErrorMessage!, kontrol.StatusCode);
        }

        // Kontrol motorunun dondurdugu tuple'dan dogrulanmis hizmet, veteriner ve hesaplanmis bitis zamanini acar.
        var (hizmet, veteriner, bitisZamani) = kontrol.Data.Value;

        // Veritabanina kaydedilecek yeni Randevu varligini olusturur.
        var yeniRandevu = new Randevu
        {
            // Evcil hayvan ID'sini baglar.
            EvcilHayvanId = hayvan.Id,
            // Secilen hizmet ID'sini baglar.
            HizmetId = hizmet.Id,
            // Secilen veteriner ID'sini baglar.
            VeterinerId = veteriner.Id,
            // Randevu baslangic tarih ve saatini atar.
            BaslangicZamani = dto.BaslangicZamani,
            // Hizmet suresi eklenerek hesaplanmis bitis zamanini atar.
            BitisZamani = bitisZamani,
            // Hizmetin gelecekte sure/fiyat degisikliginden etkilenmemesi icin o anki suresini snapshot olarak saklar.
            SureDakika = hizmet.SureDakika, // O anki süre ve ücret snapshot olarak saklanır
            // Finansal rapor tutarliligi icin hizmetin o anki ucretini randevuya snapshot olarak yazar.
            Ucret = hizmet.Ucret,
            // Yeni olusturulan her randevu onay sureci geregi Bekliyor durumunda baslar.
            Durum = RandevuDurumu.Bekliyor, // Yeni randevu onay mekanizması gereği Bekliyor başlar
            // Sahip notu varsa bas/son bosluklarini temizleyerek kaydeder.
            SahipNotu = dto.SahipNotu?.Trim(),
            // Kaydin olusturulma zamanini UTC cinsinden damgalar.
            OlusturulmaTarihi = DateTime.UtcNow
        };

        // Yeni randevuyu EF Core ekleme kuyruguna alir.
        db.Randevular.Add(yeniRandevu);
        // Randevuyu veritabanina yazar (INSERT).
        await db.SaveChangesAsync();

        // DTO'daki tum iliskili adlari (klinik, sahip, hekim, hizmet) doldurmak icin kaydi BaseRandevuQuery ile yeniden ceker.
        var kaydedilen = await BaseRandevuQuery().FirstAsync(r => r.Id == yeniRandevu.Id);
        // Olusturulan randevuyu DTO formatinda ve 201 Created koduyla dondurur.
        return ServiceResult<RandevuDto>.Ok(ToDto(kaydedilen), 201);
    }

    /// <summary>
    /// MCP'deki 'randevu_olustur(hayvanAdi, ...)' aracı için kolaylaştırıcı metot.
    /// Hayvanı kullanıcının kendi hayvanları arasında adına göre bulur ve doğrudan RandevuOlusturAsync'e yönlendirir.
    /// </summary>
    // Hayvan adindan kullaniciya ait hayvani bulup standart RandevuOlusturAsync akisina yonlendirir.
    public async Task<ServiceResult<RandevuDto>> RandevuOlusturByHayvanAdiAsync(
        // Oturum acmis kullanicinin ID'si.
        string userId,
        // Randevu alinacak evcil hayvanin adi.
        string hayvanAdi,
        // Secilen hizmetin ID'si.
        int hizmetId,
        // Secilen veterinerin ID'si.
        int veterinerId,
        // Randevunun baslangic tarih ve saati.
        DateTime baslangicZamani,
        // Opsiyonel sahip notu.
        string? sahipNotu = null)
    {
        // Hayvan adi bos veya sadece bosluksa 400 BadRequest doner.
        if (string.IsNullOrWhiteSpace(hayvanAdi))
        {
            // Zorunlu alan uyarisi dondurur.
            return ServiceResult<RandevuDto>.Fail("Evcil hayvan adı zorunludur.");
        }

        // Buyuk/kucuk harf duyarsiz arama icin hayvan adini kirpip kucuk harfe cevirir.
        var aranan = hayvanAdi.Trim().ToLower();
        // IDOR korumasi: Yalnizca SahipId == userId olan hayvanlar icinde once tam, sonra kismi (Contains) ad eslesmesi arar.
        var hayvan = await db.EvcilHayvanlar
            .FirstOrDefaultAsync(e => e.SahipId == userId && e.Ad.ToLower() == aranan)
            ?? await db.EvcilHayvanlar
                .FirstOrDefaultAsync(e => e.SahipId == userId && e.Ad.ToLower().Contains(aranan));

        // Kullaniciya ait eslesen hayvan bulunamazsa kayitli hayvan adlarini ipucu vererek 404 doner.
        if (hayvan is null)
        {
            // Kullanicinin sistemde kayitli tum hayvan adlarini yalnizca kendi SahipId'si ile sinirlayarak ceker.
            var mevcutAdlar = await db.EvcilHayvanlar
                // Sadece oturum sahibinin hayvanlarini filtreler.
                .Where(e => e.SahipId == userId)
                // Yalnizca Ad alanini secerek hafif sorgu olusturur.
                .Select(e => e.Ad)
                // Ad listesini veritabanindan ceker.
                .ToListAsync();

            // Kayitli hayvan varsa isimlerini listeler, yoksa once hayvan eklemesi gerektigini bildirir.
            var ipucu = mevcutAdlar.Count > 0
                ? $" Kayıtlı evcil hayvanlarınız: {string.Join(", ", mevcutAdlar)}."
                : " Önce sisteme bir evcil hayvan eklemeniz gerekmektedir.";

            // Ipucu iceren 404 NotFound sonucunu dondurur.
            return ServiceResult<RandevuDto>.NotFound($"'{hayvanAdi}' adında size ait bir evcil hayvan bulunamadı.{ipucu}");
        }

        // Bulunan hayvanin ID'si ile standart RandevuOlusturAsync metodunu (isAdmin: false guvenligi ile) cagirir.
        return await RandevuOlusturAsync(new RandevuOlusturDto
        {
            // Bulunan hayvanin ID'sini atar.
            EvcilHayvanId = hayvan.Id,
            // Secilen hizmet ID'sini atar.
            HizmetId = hizmetId,
            // Secilen veteriner ID'sini atar.
            VeterinerId = veterinerId,
            // Randevu baslangic zamanini atar.
            BaslangicZamani = baslangicZamani,
            // Opsiyonel sahip notunu atar.
            SahipNotu = sahipNotu
        }, userId, isAdmin: false);
    }

    /// <summary>
    /// Randevuyu günceller (üye yalnızca 'Bekliyor' durumundaki kendi randevusunu düzenleyebilir).
    /// Çakışma kontrolünde kendisi (excludeRandevuId) hariç tutularak kontrol yapılır.
    /// </summary>
    // Mevcut randevuyu sahiplik, durum ve cakisma kurallarina gore gunceller.
    public async Task<ServiceResult<RandevuDto>> RandevuGuncelleAsync(RandevuGuncelleDto dto, string userId, bool isAdmin = false)
    {
        // Guncellenecek randevuyu sahiplik kontrolu icin EvcilHayvan bilgisiyle birlikte ceker.
        var mevcut = await db.Randevular
            // SahipId kontrolu icin EvcilHayvan iliskisini yukler.
            .Include(r => r.EvcilHayvan)
            // DTO'daki ID ile eslesen randevuyu bulur.
            .FirstOrDefaultAsync(r => r.Id == dto.Id);

        // Randevu bulunamazsa 404 NotFound doner.
        if (mevcut is null)
        {
            // Bulunamayan randevu icin hata dondurur.
            return ServiceResult<RandevuDto>.NotFound("Randevu bulunamadı.");
        }

        // IDOR sahiplik kontrolu: Admin degilse ve hayvanin sahibi de degilse 403 Forbidden doner.
        if (!isAdmin && mevcut.EvcilHayvan?.SahipId != userId)
        {
            // Baska uyeye ait randevunun duzenlenmesini engeller.
            return ServiceResult<RandevuDto>.Forbidden("Başka bir üyeye ait randevuyu düzenleyemezsiniz.");
        }

        // Is kurali: Normal uyeler yalnizca henuz onaylanmamis (Bekliyor) randevularini duzenleyebilir.
        if (!isAdmin && mevcut.Durum != RandevuDurumu.Bekliyor)
        {
            // Onaylanmis/tamamlanmis/iptal edilmis randevularda uye duzenlemesini reddeder.
            return ServiceResult<RandevuDto>.Fail("Yalnızca 'Bekliyor' durumundaki randevular düzenlenebilir.");
        }

        // Kendisini (excludeRandevuId: mevcut.Id) cakisma kontrolunden haric tutarak 7 asamali kontrol motorunu calistirir.
        var kontrol = await CakismaVeKurallariKontrolEtAsync(
            dto.VeterinerId,
            dto.HizmetId,
            mevcut.EvcilHayvanId,
            dto.BaslangicZamani,
            excludeRandevuId: mevcut.Id);

        // Kural veya cakisma ihlali varsa ilgili hata mesaji ve durum koduyla geri doner.
        if (!kontrol.Succeeded || kontrol.Data is null)
        {
            // Kontrol motorunun hata sonucunu iletir.
            return ServiceResult<RandevuDto>.Fail(kontrol.ErrorMessage!, kontrol.StatusCode);
        }

        // Kontrol sonucundaki dogrulanmis hizmet, veteriner ve yeni bitis zamanini cikarir.
        var (hizmet, veteriner, bitisZamani) = kontrol.Data.Value;

        // Randevunun hizmet ID'sini gunceller.
        mevcut.HizmetId = hizmet.Id;
        // Randevunun veteriner ID'sini gunceller.
        mevcut.VeterinerId = veteriner.Id;
        // Randevunun baslangic zamanini gunceller.
        mevcut.BaslangicZamani = dto.BaslangicZamani;
        // Yeni hizmet suresine gore hesaplanmis bitis zamanini gunceller.
        mevcut.BitisZamani = bitisZamani;
        // Yeni hizmetin suresini snapshot olarak gunceller.
        mevcut.SureDakika = hizmet.SureDakika;
        // Yeni hizmetin ucretini snapshot olarak gunceller.
        mevcut.Ucret = hizmet.Ucret;
        // Sahip notunu kirparak gunceller.
        mevcut.SahipNotu = dto.SahipNotu?.Trim();

        // Degisiklikleri veritabanina kaydeder (UPDATE).
        await db.SaveChangesAsync();

        // Guncel randevuyu tum iliskili adlarla yeniden cekip DTO olarak dondurur.
        var guncel = await BaseRandevuQuery().FirstAsync(r => r.Id == mevcut.Id);
        // Guncellenmis randevu DTO'sunu 200 OK ile dondurur.
        return ServiceResult<RandevuDto>.Ok(ToDto(guncel));
    }

    // Randevuyu silmek yerine durumunu IptalEdildi yaparak iptal eder.
    public async Task<ServiceResult> RandevuIptalEtAsync(int id, string userId, bool isAdmin = false)
    {
        // Iptal edilecek randevuyu sahiplik kontrolu icin EvcilHayvan ile birlikte ceker.
        var mevcut = await db.Randevular
            // SahipId dogrulamasi icin EvcilHayvan iliskisini yukler.
            .Include(r => r.EvcilHayvan)
            // ID'si eslesen randevuyu bulur.
            .FirstOrDefaultAsync(r => r.Id == id);

        // Randevu bulunamazsa 404 NotFound doner.
        if (mevcut is null)
        {
            // Bulunamayan randevu hatasini dondurur.
            return ServiceResult.NotFound("Randevu bulunamadı.");
        }

        // IDOR sahiplik kontrolu: Admin degilse yalnizca kendi hayvaninin randevusunu iptal edebilir.
        if (!isAdmin && mevcut.EvcilHayvan?.SahipId != userId)
        {
            // Baska uyenin randevusunu iptal etme girisimini 403 ile engeller.
            return ServiceResult.Forbidden("Başka bir üyeye ait randevuyu iptal edemezsiniz.");
        }

        // Is kurali: Muayenesi tamamlanmis bir randevu sonradan iptal edilemez.
        if (mevcut.Durum == RandevuDurumu.Tamamlandi)
        {
            // Tamamlanmis randevunun iptalini 400 BadRequest ile reddeder.
            return ServiceResult.Fail("Tamamlanmış bir randevu iptal edilemez.");
        }

        // Randevunun durumunu IptalEdildi olarak gunceller (slot tekrar bosa cikar).
        mevcut.Durum = RandevuDurumu.IptalEdildi;
        // Durum degisikligini veritabanina kaydeder (UPDATE).
        await db.SaveChangesAsync();
        // Basarili iptal sonucunu dondurur.
        return ServiceResult.Ok();
    }

    // Randevu kaydini sahiplik ve durum kurallarini kontrol ederek veritabanindan kalici olarak siler.
    public async Task<ServiceResult> RandevuSilAsync(int id, string userId, bool isAdmin = false)
    {
        // Silinecek randevuyu EvcilHayvan iliskisiyle birlikte veritabanindan ceker.
        var mevcut = await db.Randevular
            // Sahiplik kontrolu icin EvcilHayvan bilgisini yukler.
            .Include(r => r.EvcilHayvan)
            // ID'si eslesen randevuyu bulur.
            .FirstOrDefaultAsync(r => r.Id == id);

        // Randevu bulunamazsa 404 NotFound doner.
        if (mevcut is null)
        {
            // Bulunamayan randevu icin hata dondurur.
            return ServiceResult.NotFound("Randevu bulunamadı.");
        }

        // IDOR sahiplik kontrolu: Admin degilse baska uyeye ait randevuyu silemez.
        if (!isAdmin && mevcut.EvcilHayvan?.SahipId != userId)
        {
            // Yetkisiz silme denemesinde 403 Forbidden doner.
            return ServiceResult.Forbidden("Başka bir üyeye ait randevuyu silemezsiniz.");
        }

        // Is kurali: Normal uyeler finansal ve tibbi gecmis butunlugu icin tamamlanmis randevulari silemez.
        if (!isAdmin && mevcut.Durum == RandevuDurumu.Tamamlandi)
        {
            // Tamamlanmis randevunun silinmesini 400 BadRequest ile engeller.
            return ServiceResult.Fail("Tamamlanmış randevular silinemez.");
        }

        // Randevuyu EF Core silinecekler listesine ekler.
        db.Randevular.Remove(mevcut);
        // Silme islemini veritabanina yansitir (DELETE).
        await db.SaveChangesAsync();
        // Basarili silme sonucunu dondurur.
        return ServiceResult.Ok();
    }

    /// <summary>
    /// Onay/Red/Tamamlandı geçişini yönetir.
    /// Yalnızca Admin veya randevuya atanmış Veteriner hekimin kendisi bu işlemi yapabilir.
    /// </summary>
    // Randevunun durumunu ve opsiyonel muayene notunu veteriner/admin yetki kontroluyle gunceller.
    public async Task<ServiceResult<RandevuDto>> DurumGuncelleAsync(
        // Guncellenecek randevunun ID'si.
        int id,
        // Randevuya atanacak yeni durum (Onaylandi, Reddedildi, Tamamlandi vb.).
        RandevuDurumu yeniDurum,
        // Istegi yapan kullanicinin Identity ID'si.
        string userId,
        // Kullanicinin Admin olup olmadigi.
        bool isAdmin,
        // Kullanicinin Veteriner rolunde olup olmadigi.
        bool isVeteriner,
        // Opsiyonel olarak kaydedilecek muayene notu.
        string? muayeneNotu = null)
    {
        // Randevuyu veteriner yetki kontrolu yapabilmek icin Veteriner iliskisiyle birlikte ceker.
        var randevu = await db.Randevular
            // Atanan veterinerin UserId'sini kontrol etmek icin Veteriner iliskisini yukler.
            .Include(r => r.Veteriner)
            // ID'si eslesen randevuyu bulur.
            .FirstOrDefaultAsync(r => r.Id == id);

        // Randevu bulunamazsa 404 NotFound doner.
        if (randevu is null)
        {
            // Bulunamayan randevu hatasi dondurur.
            return ServiceResult<RandevuDto>.NotFound("Randevu bulunamadı.");
        }

        // Hekim IDOR kontrolü: Başka bir hekimin randevusunu onaylayamaz/reddedemez
        // Kullanicinin veteriner rolunde ve bu randevuya atanmis hekim olup olmadigini dogrular.
        var ilgiliVeterinerMi = isVeteriner && randevu.Veteriner?.UserId == userId;
        // Admin veya randevunun kendi hekimi degilse 403 Forbidden doner.
        if (!isAdmin && !ilgiliVeterinerMi)
        {
            // Baska bir hekimin randevusuna mudahale edilmesini engeller.
            return ServiceResult<RandevuDto>.Forbidden("Yalnızca kendi randevularınızın durumunu güncelleyebilirsiniz.");
        }

        // Randevu durumunu yeni durum degeriyle gunceller.
        randevu.Durum = yeniDurum;
        // Eger bos olmayan bir muayene notu gonderildiyse kirparak kaydeder.
        if (!string.IsNullOrWhiteSpace(muayeneNotu))
        {
            // Muayene notunu kenar bosluklarindan arindirarak atar.
            randevu.MuayeneNotu = muayeneNotu.Trim();
        }

        // Degisiklikleri veritabanina yazar (UPDATE).
        await db.SaveChangesAsync();
        // Guncel randevuyu iliskili tum alanlarla birlikte yeniden ceker.
        var guncel = await BaseRandevuQuery().FirstAsync(r => r.Id == randevu.Id);
        // Guncellenmis randevuyu DTO formatinda dondurur.
        return ServiceResult<RandevuDto>.Ok(ToDto(guncel));
    }

    /// <summary>
    /// Muayene notu kaydeder ve randevuyu otomatik olarak 'Tamamlandı' durumuna çeker.
    /// </summary>
    // Onayli veya tamamlanmis bir randevuya veteriner muayene notu ekler ve durumu Tamamlandi yapar.
    public async Task<ServiceResult<RandevuDto>> MuayeneNotuKaydetAsync(
        // Muayene notu eklenecek randevunun ID'si.
        int id,
        // Veterinerin girdigi muayene notu metni.
        string muayeneNotu,
        // Istegi yapan kullanicinin Identity ID'si.
        string userId,
        // Kullanicinin Admin olup olmadigi.
        bool isAdmin,
        // Kullanicinin Veteriner olup olmadigi.
        bool isVeteriner)
    {
        // Randevuyu atanan veteriner bilgisiyle birlikte veritabanindan ceker.
        var randevu = await db.Randevular
            // Veteriner IDOR kontrolu icin Veteriner iliskisini yukler.
            .Include(r => r.Veteriner)
            // ID'si eslesen randevuyu bulur.
            .FirstOrDefaultAsync(r => r.Id == id);

        // Randevu bulunamazsa 404 NotFound doner.
        if (randevu is null)
        {
            // Bulunamayan randevu icin hata doner.
            return ServiceResult<RandevuDto>.NotFound("Randevu bulunamadı.");
        }

        // Hekim IDOR kontrolu: Kullanici veteriner rolunde ve bu randevunun kendi hekimi mi dogrular.
        var ilgiliVeterinerMi = isVeteriner && randevu.Veteriner?.UserId == userId;
        // Admin veya randevunun atanmis hekimi degilse 403 Forbidden doner.
        if (!isAdmin && !ilgiliVeterinerMi)
        {
            // Baska hekimin randevusuna muayene notu girilmesini engeller.
            return ServiceResult<RandevuDto>.Forbidden("Yalnızca kendi randevularınıza muayene notu girebilirsiniz.");
        }

        // Is kurali: Bekleyen, reddedilen veya iptal edilen randevulara muayene notu girilemez.
        if (randevu.Durum != RandevuDurumu.Tamamlandi && randevu.Durum != RandevuDurumu.Onaylandi)
        {
            // Uygun olmayan durum icin 400 BadRequest doner.
            return ServiceResult<RandevuDto>.Fail("Muayene notu yalnızca onaylı veya tamamlanmış randevulara girilebilir.");
        }

        // Muayene notunu bas/son bosluklarindan temizleyerek kaydeder.
        randevu.MuayeneNotu = muayeneNotu.Trim();
        // Muayene notu girildiginde randevunun tamamlandigi kabul edilerek durum Tamamlandi'ya cekilir.
        randevu.Durum = RandevuDurumu.Tamamlandi;
        // Degisiklikleri veritabanina kaydeder (UPDATE).
        await db.SaveChangesAsync();

        // Guncel randevuyu tum iliskileriyle birlikte yeniden ceker.
        var guncel = await BaseRandevuQuery().FirstAsync(r => r.Id == randevu.Id);
        // Guncellenmis DTO'yu 200 OK ile dondurur.
        return ServiceResult<RandevuDto>.Ok(ToDto(guncel));
    }

    /// <summary>
    /// 7 Aşamalı Merkezi Çakışma ve İş Kuralı Kontrol Motoru:
    /// 1) Geçmiş zaman engeli
    /// 2) Aktif hizmet ve veteriner kontrolü
    /// 3) Hekimin ilgili hizmeti verme yetkisi (VeterinerHizmet)
    /// 4) Klinik çalışma saatleri kontrolü
    /// 5) Hekimin ilgili gündeki müsaitlik saatleri kontrolü
    /// 6) Hekimin diğer randevularıyla (hizmet süresi dahil) zaman çakışması kontrolü
    /// 7) Aynı evcil hayvanın aynı saatte başka randevusu olma kontrolü
    /// </summary>
    // Randevu olusturma ve guncelleme islemlerinde ortak kullanilan 7 asamali merkezi dogrulama motorudur.
    private async Task<ServiceResult<(Hizmet Hizmet, Veteriner Veteriner, DateTime BitisZamani)?>> CakismaVeKurallariKontrolEtAsync(
        // Secilen veterinerin ID'si.
        int veterinerId,
        // Secilen hizmetin ID'si.
        int hizmetId,
        // Randevu alinacak evcil hayvanin ID'si.
        int evcilHayvanId,
        // Talep edilen baslangic tarih/saati.
        DateTime baslangicZamani,
        // Guncelleme sirasinda randevunun kendisini cakisma kontrolunden haric tutmak icin kullanilan opsiyonel ID.
        int? excludeRandevuId)
    {
        // Kural 1: Geçmiş tarih/saat engeli
        // Talep edilen baslangic zamani su andan once veya su ana esitse gecersiz sayar.
        if (baslangicZamani <= DateTime.Now)
        {
            // Gecmis zamana randevu acilmasini 400 BadRequest ile engeller.
            return ServiceResult<(Hizmet, Veteriner, DateTime)?>.Fail("Geçmiş bir tarih veya saat için randevu oluşturulamaz.");
        }

        // Kural 2: Aktif hizmet kontrolü
        // Hizmetin veritabaninda mevcut ve aktif oldugunu klinigiyle birlikte kontrol eder.
        var hizmet = await db.Hizmetler
            // Hizmetin bagli oldugu klinigi yukler.
            .Include(h => h.Klinik)
            // ID'si eslesen ve aktif olan ilk hizmeti getirir.
            .FirstOrDefaultAsync(h => h.Id == hizmetId && h.AktifMi);

        // Hizmet yoksa veya pasifse 404 NotFound doner.
        if (hizmet is null)
        {
            // Gecersiz veya pasif hizmet hatasini dondurur.
            return ServiceResult<(Hizmet, Veteriner, DateTime)?>.NotFound("Seçilen hizmet bulunamadı veya pasif durumda.");
        }

        // Kural 2b: Aktif veteriner kontrolü
        // Veterinerin veritabaninda mevcut ve aktif oldugunu klinik, hizmet yetkileri ve musaitlikleriyle birlikte ceker.
        var veteriner = await db.Veterinerler
            // Klinik acilis/kapanis kontrolu icin Klinik iliskisini yukler.
            .Include(v => v.Klinik)
            // Hizmet verme yetkisini dogrulamak icin VeterinerHizmetler iliskisini yukler.
            .Include(v => v.VeterinerHizmetler)
            // Gunluk calisma saatlerini kontrol etmek icin Musaitlikler iliskisini yukler.
            .Include(v => v.Musaitlikler)
            // ID'si eslesen ve aktif olan ilk veterineri getirir.
            .FirstOrDefaultAsync(v => v.Id == veterinerId && v.AktifMi);

        // Veteriner yoksa veya pasifse 404 NotFound doner.
        if (veteriner is null)
        {
            // Gecersiz veya pasif veteriner hatasini dondurur.
            return ServiceResult<(Hizmet, Veteriner, DateTime)?>.NotFound("Seçilen veteriner hekim bulunamadı veya pasif durumda.");
        }

        // Kural 3: Seçilen hekim bu hizmeti verebiliyor mu?
        // Hekimin VeterinerHizmetler listesinde secilen hizmetId yoksa islemi reddeder.
        if (!veteriner.VeterinerHizmetler.Any(vh => vh.HizmetId == hizmetId))
        {
            // Uzmanlik/hizmet uyumsuzlugu icin 400 BadRequest doner.
            return ServiceResult<(Hizmet, Veteriner, DateTime)?>.Fail(
                $"{veteriner.Unvan} {veteriner.AdSoyad} seçilen '{hizmet.Ad}' hizmetini vermemektedir.");
        }

        // Hizmet süresi eklenerek randevunun bitiş zamanı hesaplanır
        // Baslangic zamanina hizmetin dakika cinsinden suresi eklenerek tam bitis zamani bulunur.
        var bitisZamani = baslangicZamani.AddMinutes(hizmet.SureDakika);
        // Randevunun gece yarisini asip ertesi gune tasmamasini saglar.
        if (bitisZamani.Date != baslangicZamani.Date)
        {
            // Gun tasmasi durumunda 400 BadRequest doner.
            return ServiceResult<(Hizmet, Veteriner, DateTime)?>.Fail("Randevu aynı gün içinde tamamlanmalıdır.");
        }

        // Saat karsilastirmalari icin baslangic zamaninin yalnizca saat (TimeOnly) kismini ayirir.
        var baslangicSaat = TimeOnly.FromDateTime(baslangicZamani);
        // Saat karsilastirmalari icin bitis zamaninin yalnizca saat (TimeOnly) kismini ayirir.
        var bitisSaat = TimeOnly.FromDateTime(bitisZamani);

        // Kural 4: Klinik çalışma saatleri sınır kontrolü
        // Veterinerin klinigi tanimliysa randevunun tamamı [AcilisSaati, KapanisSaati] icinde olmalidir.
        if (veteriner.Klinik is not null &&
            (baslangicSaat < veteriner.Klinik.AcilisSaati || bitisSaat > veteriner.Klinik.KapanisSaati))
        {
            // Klinik mesai saatleri disina tasan randevu icin 409 Conflict doner.
            return ServiceResult<(Hizmet, Veteriner, DateTime)?>.Conflict(
                $"Seçilen saat ({baslangicSaat:HH:mm}-{bitisSaat:HH:mm}), {veteriner.Klinik.Ad} çalışma saatleri ({veteriner.Klinik.AcilisSaati:HH:mm}-{veteriner.Klinik.KapanisSaati:HH:mm}) dışındadır.");
        }

        // Kural 5: Veterinerin ilgili haftanın günündeki müsaitlik aralığı kontrolü
        // Veterinerin randevu gunune (DayOfWeek) ait aktif musaitlik bloklarini filtreler.
        var gunMusaitlikleri = veteriner.Musaitlikler
            // Sadece aktif ve ayni gundeki musaitlik bloklarini secer.
            .Where(m => m.AktifMi && m.Gun == baslangicZamani.DayOfWeek)
            // Sonucu listeye cevirir.
            .ToList();

        // Hekimin o gunde hic aktif calisma blogu yoksa 409 Conflict doner.
        if (gunMusaitlikleri.Count == 0)
        {
            // Hekimin o gun calismadigini Turkce gun adiyla birlikte bildirir.
            return ServiceResult<(Hizmet, Veteriner, DateTime)?>.Conflict(
                $"{veteriner.Unvan} {veteriner.AdSoyad}, {VeterinerService.GunAdiGetir(baslangicZamani.DayOfWeek)} günü çalışmamaktadır.");
        }

        // Talep edilen [baslangicSaat, bitisSaat] araligini tamamen kapsayan en az bir musaitlik blogu var mi kontrol eder.
        var musaitBlokVar = gunMusaitlikleri.Any(m =>
            m.BaslangicSaati <= baslangicSaat && m.BitisSaati >= bitisSaat);

        // Randevuyu tamamen kapsayan bir musaitlik blogu bulunamazsa mevcut bloklari gostererek 409 Conflict doner.
        if (!musaitBlokVar)
        {
            // Kullaniciya rehberlik etmek icin hekimin o gundeki gecerli saat araliklarini virgul ile birlestirir.
            var araliklar = string.Join(", ", gunMusaitlikleri.Select(m => $"{m.BaslangicSaati:HH:mm}-{m.BitisSaati:HH:mm}"));
            // Musaitlik saatleri disindaki secim icin aciklayici 409 Conflict hatasi dondurur.
            return ServiceResult<(Hizmet, Veteriner, DateTime)?>.Conflict(
                $"Seçilen saat aralığı ({baslangicSaat:HH:mm}-{bitisSaat:HH:mm}, {hizmet.SureDakika} dk), hekimin {VeterinerService.GunAdiGetir(baslangicZamani.DayOfWeek)} müsaitlik saatleri ({araliklar}) dışındadır.");
        }

        // Kural 6: Hekimin mevcut aktif randevuları ile zaman kesişimi kontrolü
        // İki aralık [S1, E1] ve [S2, E2], S1 < E2 && E1 > S2 ise çakışır.
        // Ayni veterinerin red/iptal edilmemis diger randevularindan [baslangicZamani, bitisZamani] ile kesisen ilk kaydi arar.
        var cakisanHekimRandevusu = await db.Randevular
            // Salt okuma kontrolu oldugu icin degisiklik takibini kapatir.
            .AsNoTracking()
            // Cakisma kosullarini saglayan ilk randevuyu veritabaninda sorgular.
            .FirstOrDefaultAsync(r =>
                // Ayni veteriner hekime ait randevulari kontrol eder.
                r.VeterinerId == veterinerId &&
                // Guncelleme islemindeysek randevunun kendi ID'sini cakisma kontrolunden haric tutar.
                (!excludeRandevuId.HasValue || r.Id != excludeRandevuId.Value) &&
                // Reddedilmis randevular zamani bloke etmedigi icin haric tutulur.
                r.Durum != RandevuDurumu.Reddedildi &&
                // Iptal edilmis randevular zamani bloke etmedigi icin haric tutulur.
                r.Durum != RandevuDurumu.IptalEdildi &&
                // Aralik kesisim formulu (S1 < E2): Mevcut randevunun baslangici yeni randevunun bitisinden kucukse VE
                r.BaslangicZamani < bitisZamani &&
                // Aralik kesisim formulu (E1 > S2): Mevcut randevunun bitisi yeni randevunun baslangicindan buyukse cakisir.
                r.BitisZamani > baslangicZamani);

        // Hekimin o zaman diliminde baska bir randevusu varsa detayli 409 Conflict hatasi doner.
        if (cakisanHekimRandevusu is not null)
        {
            // Hangi saat araliginin dolu oldugunu ve hizmet suresini belirterek 409 Conflict dondurur.
            return ServiceResult<(Hizmet, Veteriner, DateTime)?>.Conflict(
                $"Çakışma tespit edildi: {veteriner.Unvan} {veteriner.AdSoyad} hekiminin {cakisanHekimRandevusu.BaslangicZamani:HH:mm}-{cakisanHekimRandevusu.BitisZamani:HH:mm} arasında başka bir randevusu bulunmaktadır. '{hizmet.Ad}' hizmeti {hizmet.SureDakika} dakika sürdüğü için {baslangicSaat:HH:mm}-{bitisSaat:HH:mm} aralığı uygun değildir.");
        }

        // Kural 7: Aynı evcil hayvanın aynı zaman diliminde çift randevusu olamaz
        // Ayni hayvanin farkli bir hekimde dahi olsa ayni saat araliginda aktif baska randevusu olup olmadigini sorgular.
        var cakisanHayvanRandevusu = await db.Randevular
            // Salt okuma kontrolu icin degisiklik izlemeyi kapatir.
            .AsNoTracking()
            // Hayvan bazli zaman kesisimini kontrol eden sorguyu calistirir.
            .FirstOrDefaultAsync(r =>
                // Ayni evcil hayvana ait randevulari kontrol eder.
                r.EvcilHayvanId == evcilHayvanId &&
                // Guncelleme sirasinda randevunun kendi ID'sini haric tutar.
                (!excludeRandevuId.HasValue || r.Id != excludeRandevuId.Value) &&
                // Reddedilmis randevulari haric tutar.
                r.Durum != RandevuDurumu.Reddedildi &&
                // Iptal edilmis randevulari haric tutar.
                r.Durum != RandevuDurumu.IptalEdildi &&
                // Aralik kesisim formulu (S1 < E2): Mevcut randevu yeni bitisten once basliyorsa VE
                r.BaslangicZamani < bitisZamani &&
                // Aralik kesisim formulu (E1 > S2): Mevcut randevu yeni baslangictan sonra bitiyorsa cakisir.
                r.BitisZamani > baslangicZamani);

        // Ayni hayvanin cift randevusu tespit edilirse 409 Conflict doner.
        if (cakisanHayvanRandevusu is not null)
        {
            // Hayvanin mevcut cakisan saat araligini bildirerek 409 Conflict dondurur.
            return ServiceResult<(Hizmet, Veteriner, DateTime)?>.Conflict(
                $"Bu evcil hayvanın {cakisanHayvanRandevusu.BaslangicZamani:HH:mm}-{cakisanHayvanRandevusu.BitisZamani:HH:mm} saatleri arasında zaten başka bir randevusu bulunmaktadır.");
        }

        // Tum 7 kuraldan gecildigi icin dogrulanmis hizmet, veteriner ve hesaplanmis bitis zamanini basariyla dondurur.
        return ServiceResult<(Hizmet, Veteriner, DateTime)?>.Ok((hizmet, veteriner, bitisZamani));
    }

    /// <summary>Randevu sorgularında sık kullanılan Include zincirini tek yerde toplar.</summary>
    // Randevu sorgulari icin gerekli tum navigation (EvcilHayvan->Sahip, Hizmet->Klinik, Veteriner->Klinik) zincirini kurar.
    private IQueryable<Randevu> BaseRandevuQuery(bool asNoTracking = true)
    {
        // Randevular tablosu uzerinden iliskili tum varliklari JOIN ile yukleyen temel sorguyu hazirlar.
        var query = db.Randevular
            // Randevuya ait EvcilHayvan kaydini yukler.
            .Include(r => r.EvcilHayvan)
                // EvcilHayvan uzerinden Sahip (kullanici) bilgilerini yukler.
                .ThenInclude(e => e!.Sahip)
            // Randevuya ait Hizmet kaydini yukler.
            .Include(r => r.Hizmet)
                // Hizmetin bagli oldugu Klinik kaydini yukler.
                .ThenInclude(h => h!.Klinik)
            // Randevuya atanan Veteriner kaydini yukler.
            .Include(r => r.Veteriner)
                // Veterinerin bagli oldugu Klinik kaydini yukler.
                .ThenInclude(v => v!.Klinik)
            // Sorguyu uzerine ek Where/OrderBy eklenebilecek IQueryable<Randevu> olarak hazirlar.
            .AsQueryable();

        // Salt okuma modundaysa (varsayilan true) AsNoTracking uygular; guncelleme yapilacaksa tracking'i acik birakir.
        return asNoTracking ? query.AsNoTracking() : query;
    }

    /// <summary>Randevu entity nesnesini düzleştirilmiş ve güvenli RandevuDto nesnesine çevirir.</summary>
    // Veritabani Randevu varligini dongusel referanslardan arindirilmis duz RandevuDto nesnesine donusturur.
    public static RandevuDto ToDto(Randevu r) => new()
    {
        // Randevu birincil anahtar ID'sini atar.
        Id = r.Id,
        // Bagli evcil hayvan ID'sini atar.
        EvcilHayvanId = r.EvcilHayvanId,
        // Evcil hayvan adini (null ise bos string) atar.
        EvcilHayvanAdi = r.EvcilHayvan?.Ad ?? string.Empty,
        // Evcil hayvan turunu (null ise bos string) atar.
        EvcilHayvanTuru = r.EvcilHayvan?.Tur ?? string.Empty,
        // Hayvan sahibinin kullanici ID'sini atar.
        HayvanSahibiId = r.EvcilHayvan?.SahipId ?? string.Empty,
        // Hayvan sahibinin ad soyad bilgisini atar.
        HayvanSahibiAdi = r.EvcilHayvan?.Sahip?.AdSoyad ?? string.Empty,
        // Secilen hizmetin ID'sini atar.
        HizmetId = r.HizmetId,
        // Secilen hizmetin adini atar.
        HizmetAdi = r.Hizmet?.Ad ?? string.Empty,
        // Atanan veterinerin ID'sini atar.
        VeterinerId = r.VeterinerId,
        // Veterinerin unvan ve ad soyadini birlestirip kirparak atar.
        VeterinerTamAd = r.Veteriner != null ? $"{r.Veteriner.Unvan} {r.Veteriner.AdSoyad}".Trim() : string.Empty,
        // Once veterinerin klinigini, yoksa hizmetin klinigini, o da yoksa bos string degerini atar.
        KlinikAdi = r.Veteriner?.Klinik?.Ad ?? r.Hizmet?.Klinik?.Ad ?? string.Empty,
        // Randevunun baslangic tarih ve saatini atar.
        BaslangicZamani = r.BaslangicZamani,
        // Randevunun bitis tarih ve saatini atar.
        BitisZamani = r.BitisZamani,
        // Randevu suresini (dakika) atar.
        SureDakika = r.SureDakika,
        // Randevu aninda kaydedilmis ucreti atar.
        Ucret = r.Ucret,
        // Randevunun enum durum degerini atar.
        Durum = r.Durum,
        // Randevu durumunun Turkce metin karsiligini atar.
        DurumMetni = DurumMetniGetir(r.Durum),
        // Hayvan sahibinin notunu atar.
        SahipNotu = r.SahipNotu,
        // Veterinerin girdigi muayene notunu atar.
        MuayeneNotu = r.MuayeneNotu,
        // Randevunun olusturulma tarihini atar.
        OlusturulmaTarihi = r.OlusturulmaTarihi
    };

    // RandevuDurumu enum degerini kullanici arayuzunde gosterilecek Turkce metne cevirir.
    public static string DurumMetniGetir(RandevuDurumu durum) => durum switch
    {
        // Bekliyor durumunun metin karsiligini dondurur.
        RandevuDurumu.Bekliyor => "Bekliyor",
        // Onaylandi durumunun metin karsiligini dondurur.
        RandevuDurumu.Onaylandi => "Onaylandı",
        // Reddedildi durumunun metin karsiligini dondurur.
        RandevuDurumu.Reddedildi => "Reddedildi",
        // Tamamlandi durumunun metin karsiligini dondurur.
        RandevuDurumu.Tamamlandi => "Tamamlandı",
        // IptalEdildi durumunun metin karsiligini dondurur.
        RandevuDurumu.IptalEdildi => "İptal Edildi",
        // Tanimsiz bir enum degeri gelirse varsayilan adini dondurur.
        _ => durum.ToString()
    };
}
