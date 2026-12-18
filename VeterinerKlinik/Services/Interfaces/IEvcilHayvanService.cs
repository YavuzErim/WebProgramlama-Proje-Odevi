// Ortak servis donus zarfi (ServiceResult) icin ad alanini dahil eder.
using VeterinerKlinik.DTOs.Common;
// EvcilHayvan gibi veritabani varlik modellerini iceren ad alanini dahil eder.
using VeterinerKlinik.Models;

// Servis arayuzlerinin (interface) bulundugu ad alanini tanimlar.
namespace VeterinerKlinik.Services.Interfaces;

// Evcil hayvan CRUD ve sahiplik dogrulama islemlerini tanimlayan servis arayuzudur.
public interface IEvcilHayvanService
{
    // Kullaniciya ait (admin ise tum) evcil hayvanlari iliskili bilgileriyle listeler.
    Task<List<EvcilHayvan>> KullanicininHayvanlariniGetirAsync(string userId, bool isAdmin = false);
    // Verilen ID'deki evcil hayvani yetki/sahiplik kontrolu yaparak getirir.
    Task<ServiceResult<EvcilHayvan>> IdIleGetirYetkiliAsync(int id, string userId, bool isAdmin = false);
    // Yeni bir evcil hayvani belirtilen sahip kullanici ID'sine baglayarak veritabanina ekler.
    Task<ServiceResult<EvcilHayvan>> OlusturAsync(EvcilHayvan hayvan, string sahipId);
    // Mevcut evcil hayvan bilgilerini sahip veya admin yetkisini kontrol ederek gunceller.
    Task<ServiceResult<EvcilHayvan>> GuncelleAsync(EvcilHayvan hayvan, string userId, bool isAdmin = false);
    // Belirli bir evcil hayvani sahip veya admin yetkisini kontrol ederek siler.
    Task<ServiceResult> SilAsync(int id, string userId, bool isAdmin = false);
}
