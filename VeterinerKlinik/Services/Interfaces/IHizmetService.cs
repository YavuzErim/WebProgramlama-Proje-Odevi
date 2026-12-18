// HizmetOzetDto gibi veri transfer nesnelerini iceren ad alanini dahil eder.
using VeterinerKlinik.DTOs;
// Ortak servis sonuc modeli (ServiceResult) ad alanini dahil eder.
using VeterinerKlinik.DTOs.Common;
// Hizmet veritabani varlik modelini iceren ad alanini dahil eder.
using VeterinerKlinik.Models;

// Servis arayuzlerinin bulundugu ad alanini tanimlar.
namespace VeterinerKlinik.Services.Interfaces;

// Klinik hizmetlerinin listeleme ve yonetim (CRUD) islemlerini tanimlayan servis arayuzudur.
public interface IHizmetService
{
    // Tum hizmetleri, opsiyonel olarak sadece aktif olanlar ve belirli klinik ID filtresiyle getirir.
    Task<List<Hizmet>> TumHizmetleriGetirAsync(bool sadeceAktif = false, int? klinikId = null);
    // API veya ozet listelemeler icin hafifletilmis hizmet ozet DTO listesini dondurur.
    Task<List<HizmetOzetDto>> HizmetOzetleriniGetirAsync(bool sadeceAktif = true);
    // Verilen ID'ye sahip hizmeti klinik bilgisiyle birlikte getirir; bulunamazsa null doner.
    Task<Hizmet?> IdIleGetirAsync(int id);
    // Yeni bir klinik hizmeti olusturur ve veritabanina kaydeder.
    Task<ServiceResult<Hizmet>> OlusturAsync(Hizmet hizmet);
    // Mevcut bir hizmet kaydinin ad, aciklama, ucret, sure, klinik ve aktiflik bilgilerini gunceller.
    Task<ServiceResult<Hizmet>> GuncelleAsync(Hizmet hizmet);
    // Verilen ID'deki hizmeti bagli randevu yoksa veritabanindan siler.
    Task<ServiceResult> SilAsync(int id);
}
