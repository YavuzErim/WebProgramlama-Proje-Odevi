// Raporlama DTO modellerini (HizmetCiroRaporDto, GenelOzetRaporDto) dahil eder.
using VeterinerKlinik.DTOs;

// Servis arayuzlerinin bulundugu ad alanini tanimlar.
namespace VeterinerKlinik.Services.Interfaces;

// Finansal ciro raporlari ve klinik genel ozet istatistiklerini sunan servis arayuzudur.
public interface IRaporService
{
    // Opsiyonel baslangic ve bitis tarih araligina gore hizmet bazli ciro ve randevu adet raporunu getirir.
    Task<List<HizmetCiroRaporDto>> HizmetCiroRaporuGetirAsync(DateTime? baslangic = null, DateTime? bitis = null);
    // Sistemdeki toplam klinik, veteriner, hayvan, randevu, ciro ve yaklasan asi sayilarini ozet olarak getirir.
    Task<GenelOzetRaporDto> GenelOzetGetirAsync();
}
