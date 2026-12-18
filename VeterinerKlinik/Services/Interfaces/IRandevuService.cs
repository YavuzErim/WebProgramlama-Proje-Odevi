// RandevuDto, UygunHekimDto gibi veri transfer nesnelerini dahil eder.
using VeterinerKlinik.DTOs;
// Ortak servis donus zarfi (ServiceResult) icin ad alanini dahil eder.
using VeterinerKlinik.DTOs.Common;
// Randevu ve RandevuDurumu gibi varlik/enum modellerini dahil eder.
using VeterinerKlinik.Models;

// Servis arayuzlerinin bulundugu ad alanini tanimlar.
namespace VeterinerKlinik.Services.Interfaces;

// Randevu olusturma, uygun saat hesaplama, guncelleme, iptal ve muayene sureclerini tanimlayan arayuzdur.
public interface IRandevuService
{
    // Secilen hizmet ve tarih icin uygun veteriner hekimleri ve bos randevu slotlarini hesaplar.
    Task<ServiceResult<List<UygunHekimDto>>> UygunSaatleriGetirAsync(int hizmetId, DateOnly tarih);
    // Kullanicinin kendi hayvanlarina ait (admin ise tum) randevulari DTO listesi olarak getirir.
    Task<List<RandevuDto>> KullanicininRandevulariniGetirAsync(string userId, bool isAdmin = false);
    // Giris yapmis veteriner hekime atanmis tum randevulari DTO listesi olarak getirir.
    Task<List<RandevuDto>> VeterinerinRandevulariniGetirAsync(string veterinerUserId);
    // Tum randevulari opsiyonel durum ve veteriner ID filtreleriyle getirir (genellikle admin/raporlama icin).
    Task<List<RandevuDto>> TumRandevulariGetirAsync(RandevuDurumu? durum = null, int? veterinerId = null);
    // Tek bir randevuyu DTO formatinda getirir ve sahip/veteriner/admin yetkisini dogrular.
    Task<ServiceResult<RandevuDto>> IdIleGetirYetkiliAsync(int id, string userId, bool isAdmin, bool isVeteriner);
    // Tek bir randevuyu ham veritabani entity'si olarak yetki kontroluyle getirir.
    Task<ServiceResult<Randevu>> EntityIleGetirYetkiliAsync(int id, string userId, bool isAdmin, bool isVeteriner);

    // DTO uzerinden hayvan, hizmet, veteriner ve cakisma kontrollerini yaparak yeni randevu olusturur.
    Task<ServiceResult<RandevuDto>> RandevuOlusturAsync(RandevuOlusturDto dto, string userId, bool isAdmin = false);
    // Hayvan adini kullanarak (ornegin MCP/AI asistan akislarinda) randevu olusturur.
    Task<ServiceResult<RandevuDto>> RandevuOlusturByHayvanAdiAsync(string userId, string hayvanAdi, int hizmetId, int veterinerId, DateTime baslangicZamani, string? sahipNotu = null);
    // Mevcut bir randevunun tarih, hekim, hizmet veya sahip notunu yetki ve cakisma kontroluyle gunceller.
    Task<ServiceResult<RandevuDto>> RandevuGuncelleAsync(RandevuGuncelleDto dto, string userId, bool isAdmin = false);
    // Randevuyu silmeden durumunu IptalEdildi olarak isaretler (sahiplik/admin kontroluyle).
    Task<ServiceResult> RandevuIptalEtAsync(int id, string userId, bool isAdmin = false);
    // Randevu kaydini yetki kontrolu yaparak veritabanindan kalici olarak siler.
    Task<ServiceResult> RandevuSilAsync(int id, string userId, bool isAdmin = false);

    // Veteriner & Admin aksiyonlari
    // Randevunun durumunu (Onaylandi, Tamamlandi, Gelmedi vb.) ve opsiyonel muayene notunu gunceller.
    Task<ServiceResult<RandevuDto>> DurumGuncelleAsync(int id, RandevuDurumu yeniDurum, string userId, bool isAdmin, bool isVeteriner, string? muayeneNotu = null);
    // Veteriner hekimin veya adminin randevuya ait muayene notunu kaydetmesini saglar.
    Task<ServiceResult<RandevuDto>> MuayeneNotuKaydetAsync(int id, string muayeneNotu, string userId, bool isAdmin, bool isVeteriner);
}
