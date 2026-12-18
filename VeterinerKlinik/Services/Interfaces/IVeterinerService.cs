// VeterinerListDto gibi veri transfer nesnelerini dahil eder.
using VeterinerKlinik.DTOs;
// Ortak servis sonuc zarfi (ServiceResult) ad alanini dahil eder.
using VeterinerKlinik.DTOs.Common;
// Veteriner ve VeterinerMusaitlik gibi veritabani varlik modellerini dahil eder.
using VeterinerKlinik.Models;

// Servis arayuzlerinin bulundugu ad alanini tanimlar.
namespace VeterinerKlinik.Services.Interfaces;

// Veteriner hekim profil yonetimi, hizmet eslestirme ve haftalik musaitlik islemlerini tanimlayan arayuzdur.
public interface IVeterinerService
{
    // Tum veteriner hekimleri iliskili klinik, hizmet ve musaitlik kayitlariyla listeler.
    Task<List<Veteriner>> TumVeterinerleriGetirAsync(bool sadeceAktif = false);
    // Uzmanlik alani, klinik ID ve aktiflik filtrelerine gore veteriner DTO listesini getirir.
    Task<List<VeterinerListDto>> VeterinerDtoListesiGetirAsync(string? uzmanlik = null, int? klinikId = null, bool sadeceAktif = true);
    // Verilen ID'ye sahip veteriner hekimi tum iliskili alt kayitlariyla getirir; yoksa null doner.
    Task<Veteriner?> IdIleGetirAsync(int id);
    // ASP.NET Identity kullanici ID'sine (UserId) bagli veteriner hekim profilini getirir.
    Task<Veteriner?> UserIdIleGetirAsync(string userId);
    // Yeni veteriner hekim kaydi olusturur ve verebilecegi hizmet ID'lerini iliskilendirir.
    Task<ServiceResult<Veteriner>> OlusturAsync(Veteriner veteriner, IEnumerable<int> hizmetIds);
    // Mevcut veteriner bilgilerini ve verdigi hizmet eslestirmelerini (coktan-coka) gunceller.
    Task<ServiceResult<Veteriner>> GuncelleAsync(Veteriner veteriner, IEnumerable<int> hizmetIds);
    // Bagli randevusu bulunmayan veteriner hekim kaydini veritabanindan siler.
    Task<ServiceResult> SilAsync(int id);

    // Musaitlik yonetimi
    // Belirli bir veterinerin haftalik gun ve saat bazli calisma musaitliklerini getirir.
    Task<List<VeterinerMusaitlik>> MusaitlikleriGetirAsync(int veterinerId);
    // Veteriner icin yeni bir gun/saat araligi musaitlik kaydi ekler (cakisma ve aralik kontroluyle).
    Task<ServiceResult<VeterinerMusaitlik>> MusaitlikEkleAsync(VeterinerMusaitlik musaitlik);
    // Belirli bir veterinere ait musaitlik kaydini ID ve veteriner sahiplik kontroluyle siler.
    Task<ServiceResult> MusaitlikSilAsync(int musaitlikId, int veterinerId);
}
