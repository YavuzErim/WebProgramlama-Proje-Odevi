// Entity Framework Core sorgulama ve toplama (CountAsync, Include, AsNoTracking) metotlarini dahil eder.
using Microsoft.EntityFrameworkCore;
// ApplicationDbContext veritabani baglamini dahil eder.
using VeterinerKlinik.Data;
// Raporlama DTO modellerini (HizmetCiroRaporDto, GenelOzetRaporDto) dahil eder.
using VeterinerKlinik.DTOs;
// RandevuDurumu enum'unu ve veritabani varlik modellerini dahil eder.
using VeterinerKlinik.Models;
// IRaporService arayuzunu dahil eder.
using VeterinerKlinik.Services.Interfaces;

// Servis gerceklestirimlerinin bulundugu ad alanini tanimlar.
namespace VeterinerKlinik.Services.Implementations;

/// <summary>
/// Admin Paneli ve GET /api/raporlar/hizmet-ciro ucu için LINQ tabanlı
/// hizmet bazlı randevu sayısı ve ciro istatistiklerini hesaplayan servis.
/// </summary>
// Primary constructor ile veritabani baglamini (db) alir ve IRaporService arayuzunu uygular.
public class RaporService(ApplicationDbContext db) : IRaporService
{
    /// <summary>
    /// İsteğe bağlı tarih aralığına göre her hizmet için toplam/tamamlanan/onaylı/bekleyen
    /// randevu sayılarını, toplam ciroyu ve gerçekleşen ciroyu LINQ ile hesaplar.
    /// </summary>
    // Hizmet bazli randevu dagilimi ve ciro (potansiyel/gerceklesen) raporunu hesaplayip dondurur.
    public async Task<List<HizmetCiroRaporDto>> HizmetCiroRaporuGetirAsync(DateTime? baslangic = null, DateTime? bitis = null)
    {
        // Tum hizmetleri bagli klinik adlariyla birlikte salt okunur olarak veritabanindan ceker.
        var hizmetler = await db.Hizmetler
            // Raporda klinik adini gostermek icin Klinik iliskisini sorguya dahil eder.
            .Include(h => h.Klinik)
            // Sadece raporlama okumasi yapilacagi icin EF Core degisiklik izlemeyi kapatir.
            .AsNoTracking()
            // Tum hizmetleri bellege liste olarak ceker.
            .ToListAsync();

        // Randevular tablosu uzerinde dinamik tarih filtresi eklenebilir salt okunur sorgu olusturur.
        var randevuQuery = db.Randevular.AsNoTracking().AsQueryable();

        // Tarih filtresi verilmişse randevuları başlangıç/bitiş aralığına daralt
        // Baslangic tarihi belirtilmisse bu tarih ve sonrasindaki randevulari filtreler.
        if (baslangic.HasValue)
        {
            // Randevu baslangic zamani secilen baslangic tarihinden buyuk veya esit olanlari alir.
            randevuQuery = randevuQuery.Where(r => r.BaslangicZamani >= baslangic.Value);
        }

        // Bitis tarihi belirtilmisse o gunun son anina kadar olan randevulari filtreler.
        if (bitis.HasValue)
        {
            // Bitiş gününün tamamını (23:59:59.9999999) dahil etmek için gün sonu hesaplanır
            // Gunun 00:00:00 degerine 1 gun ekleyip 1 tick (100 nanosaniye) cikararak 23:59:59.9999999 elde eder.
            var bitisSon = bitis.Value.Date.AddDays(1).AddTicks(-1);
            // Randevu baslangic zamani hesaplanan gun sonundan kucuk veya esit olanlari secer.
            randevuQuery = randevuQuery.Where(r => r.BaslangicZamani <= bitisSon);
        }

        // Tarih filtresinden gecen tum randevulari tek seferde veritabanindan bellege ceker.
        var randevular = await randevuQuery.ToListAsync();

        // Hiç randevusu olmayan hizmetler de 0 değerleriyle raporda görünecek şekilde sol birleştirme mantığı
        // Her bir hizmet uzerinde LINQ Select ile sol birlestirme (left join) benzeri istatistik projeksiyonu yapar.
        var rapor = hizmetler.Select(h =>
        {
            // Bellek icindeki randevular arasindan yalnizca bu hizmete ait olanlari (HizmetId == h.Id) suzer.
            var hRandevular = randevular.Where(r => r.HizmetId == h.Id).ToList();
            // Reddedilen ve iptal edilen randevular ciro hesabına dahil edilmez
            // Ciroya katki saglayan aktif/gecerli randevulari (Bekliyor, Onaylandi, Tamamlandi) ayirir.
            var gecerliRandevular = hRandevular
                // Durumu Reddedildi ve IptalEdildi olmayan tum randevulari filtreler.
                .Where(r => r.Durum != RandevuDurumu.Reddedildi && r.Durum != RandevuDurumu.IptalEdildi)
                // Gecerli randevulari liste olarak materyalize eder.
                .ToList();

            // Bu hizmete ait tum adet ve ciro metriklerini DTO nesnesine doldurur.
            return new HizmetCiroRaporDto
            {
                // Hizmetin ID bilgisini atar.
                HizmetId = h.Id,
                // Hizmetin adini atar.
                HizmetAdi = h.Ad,
                // Hizmetin bagli oldugu klinik adini (yoksa bos string) atar.
                KlinikAdi = h.Klinik?.Ad ?? string.Empty,
                // Hizmetin guncel liste birim ucretini atar.
                BirimUcret = h.Ucret,
                // Bu hizmet icin alinan tum randevularin (iptal/red dahil) toplam sayisini atar.
                ToplamRandevuSayisi = hRandevular.Count,
                // Durumu Tamamlandi olan randevularin sayisini hesaplar.
                TamamlananSayisi = hRandevular.Count(r => r.Durum == RandevuDurumu.Tamamlandi),
                // Durumu Onaylandi olan randevularin sayisini hesaplar.
                OnaylananSayisi = hRandevular.Count(r => r.Durum == RandevuDurumu.Onaylandi),
                // Durumu Bekliyor olan randevularin sayisini hesaplar.
                BekleyenSayisi = hRandevular.Count(r => r.Durum == RandevuDurumu.Bekliyor),
                // Durumu Reddedildi veya IptalEdildi olan gecersiz randevularin toplam sayisini hesaplar.
                IptalRedSayisi = hRandevular.Count(r => r.Durum == RandevuDurumu.Reddedildi || r.Durum == RandevuDurumu.IptalEdildi),
                // Toplam Ciro formulu: Iptal ve red disindaki tum gecerli randevularin anlik Ucret toplami.
                ToplamCiro = gecerliRandevular.Sum(r => r.Ucret),
                // Gerceklesen Ciro formulu: Yalnizca muayenesi tamamlanmis (Tamamlandi) randevularin Ucret toplami.
                GerceklesenCiro = hRandevular
                    // Sadece durumu Tamamlandi olan randevulari secer.
                    .Where(r => r.Durum == RandevuDurumu.Tamamlandi)
                    // Secilen tamamlanmis randevularin ucretlerini toplar.
                    .Sum(r => r.Ucret)
            };
        })
        // En yuksek toplam ciro getiren hizmet ustte gorunecek sekilde azalan siralar.
        .OrderByDescending(x => x.ToplamCiro)
        // Cirosu esit olan hizmetleri toplam randevu sayisina gore azalan siralar.
        .ThenByDescending(x => x.ToplamRandevuSayisi)
        // Hesaplanan rapor satirlarini List<HizmetCiroRaporDto> olarak somutlastirir.
        .ToList();

        // Hazirlanan hizmet ciro raporunu dondurur.
        return rapor;
    }

    /// <summary>
    /// Admin Dashboard'daki KPI özet kartları için genel istatistikleri toplar.
    /// </summary>
    // Sistemin tum temel varlik sayilarini ve genel toplam cirosunu tek bir ozet DTO olarak getirir.
    public async Task<GenelOzetRaporDto> GenelOzetGetirAsync()
    {
        // Tarih filtresi olmadan tum zamanlarin hizmet bazli ciro raporunu hesaplatir.
        var hizmetRaporlari = await HizmetCiroRaporuGetirAsync();

        // Veritabanindan tablo bazli toplam sayimlari (COUNT(*)) cekip ozet DTO'sunu olusturur.
        return new GenelOzetRaporDto
        {
            // Sistemdeki toplam klinik sayisini veritabanindan sayar.
            ToplamKlinik = await db.Klinikler.CountAsync(),
            // Sistemdeki toplam hizmet sayisini veritabanindan sayar.
            ToplamHizmet = await db.Hizmetler.CountAsync(),
            // Sistemdeki toplam veteriner hekim sayisini veritabanindan sayar.
            ToplamVeteriner = await db.Veterinerler.CountAsync(),
            // Sistemdeki toplam kayitli evcil hayvan sayisini veritabanindan sayar.
            ToplamEvcilHayvan = await db.EvcilHayvanlar.CountAsync(),
            // Sistemdeki tum randevularin toplam sayisini veritabanindan sayar.
            ToplamRandevu = await db.Randevular.CountAsync(),
            // Onay bekleyen (Durum == Bekliyor) randevularin sayisini veritabaninda kosullu sayar.
            BekleyenRandevu = await db.Randevular.CountAsync(r => r.Durum == RandevuDurumu.Bekliyor),
            // Genel toplam ciro formulu: Tum hizmetlerin ToplamCiro degerlerinin genel toplami.
            ToplamCiro = hizmetRaporlari.Sum(h => h.ToplamCiro),
            // Detay tablosu icin hizmet bazli ciro listesini ozet DTO'ya ekler.
            HizmetBazliRaporlar = hizmetRaporlari
        };
    }
}
