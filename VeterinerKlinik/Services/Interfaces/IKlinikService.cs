// Ortak servis donus zarfi (ServiceResult) icin ad alanini dahil eder.
using VeterinerKlinik.DTOs.Common;
// Klinik veritabani varlik modelini iceren ad alanini dahil eder.
using VeterinerKlinik.Models;

// Servis arayuzlerinin bulundugu ad alanini tanimlar.
namespace VeterinerKlinik.Services.Interfaces;

// Veteriner klinigi (sube) tanimlari uzerinde CRUD islemlerini tanimlayan servis arayuzudur.
public interface IKlinikService
{
    // Tum klinikleri, opsiyonel olarak sadece aktif olanlarla sinirlayarak listeler.
    Task<List<Klinik>> TumKlinikleriGetirAsync(bool sadeceAktif = false);
    // Verilen ID'ye sahip klinigi veterinerleri ve hizmetleriyle birlikte getirir; yoksa null doner.
    Task<Klinik?> IdIleGetirAsync(int id);
    // Yeni bir klinik kaydi olusturur ve veritabanina kaydeder.
    Task<ServiceResult<Klinik>> OlusturAsync(Klinik klinik);
    // Mevcut bir klinigin ad, adres, telefon, e-posta, calisma saatleri ve aktiflik bilgilerini gunceller.
    Task<ServiceResult<Klinik>> GuncelleAsync(Klinik klinik);
    // Bagli veteriner veya hizmet bulunmuyorsa verilen ID'deki klinigi siler.
    Task<ServiceResult> SilAsync(int id);
}
