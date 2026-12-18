// Veri transfer nesnelerini (DTO) iceren ad alanini dahil eder.
using VeterinerKlinik.DTOs;
// Ortak servis sonuc modeli (ServiceResult) icin ad alanini dahil eder.
using VeterinerKlinik.DTOs.Common;
// Veritabani varlik (entity) modellerini iceren ad alanini dahil eder.
using VeterinerKlinik.Models;

// Servis arayuzlerinin (interface) bulundugu ad alanini tanimlar.
namespace VeterinerKlinik.Services.Interfaces;

// Asi kayitlari ve asi takvimi is mantigini tanimlayan servis arayuzudur.
public interface IAsiService
{
    // Kullaniciya ait (veya admin ise tum) asi kayitlarini, opsiyonel hayvan filtresiyle getirir.
    Task<List<AsiKaydi>> KullanicininAsilariniGetirAsync(string userId, bool isAdmin = false, int? hayvanId = null);
    // Belirli bir asi kaydini ID ile getirir ve cagiran kullanicinin yetkisini (IDOR korumasi) dogrular.
    Task<ServiceResult<AsiKaydi>> IdIleGetirYetkiliAsync(int id, string userId, bool isAdmin = false);
    // Hayvan ID'sine gore gecmis ve yaklasan asilari iceren asi takvimi DTO'sunu yetki kontroluyle dondurur.
    Task<ServiceResult<HayvanAsiTakvimiDto>> HayvanIdIleAsiTakvimiGetirAsync(int hayvanId, string userId, bool isAdmin = false, bool isVeteriner = false);
    // Hayvan adina gore (ozellikle MCP/asistan araclari icin) asi takvimini yetki kontroluyle getirir.
    Task<ServiceResult<HayvanAsiTakvimiDto>> HayvanAdinaGoreAsiTakvimiGetirAsync(string userId, string hayvanAdi, bool isAdmin = false);
    // Yeni bir asi kaydi olusturur; sahip, veteriner veya admin yetkisini kontrol eder.
    Task<ServiceResult<AsiKaydi>> OlusturAsync(AsiKaydi asi, string userId, bool isAdmin = false, bool isVeteriner = false);
    // Mevcut bir asi kaydini sahiplik veya admin yetkisini dogrulayarak gunceller.
    Task<ServiceResult<AsiKaydi>> GuncelleAsync(AsiKaydi asi, string userId, bool isAdmin = false);
    // Belirli bir asi kaydini sahiplik veya admin yetkisini dogrulayarak veritabanindan siler.
    Task<ServiceResult> SilAsync(int id, string userId, bool isAdmin = false);
}
