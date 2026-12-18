namespace VeterinerKlinik.DTOs.Common; // Ortak veri aktarım ve sonuç sarmalayıcı sınıflarının ad alanı

/// <summary>
/// Servis katmanının standart dönüş sarmalayıcısı (Result Pattern).
/// İş kuralı hatalarını (çakışma=409, yetkisiz erişim/IDOR=403, bulunamadı=404, doğrulama=400)
/// exception fırlatmadan temiz şekilde hem MVC Controller'lara, hem REST API'ye, hem MCP araçlarına taşır.
/// </summary>
public class ServiceResult
{
    public bool Succeeded { get; protected init; } // İşlemin başarılı olup olmadığını gösterir (yalnızca nesne oluşurken atanır)
    public string? ErrorMessage { get; protected init; } // Başarısız durumda kullanıcıya/istemciye döndürülecek açıklayıcı hata mesajı
    public int StatusCode { get; protected init; } = 200; // Sonuca karşılık gelen HTTP durum kodu (varsayılan 200 OK)

    // Başarılı ve veri döndürmeyen bir sonuç nesnesi oluşturur (varsayılan 200 OK)
    public static ServiceResult Ok(int statusCode = 200) => new()
    {
        Succeeded = true, // İşlem başarılı olarak işaretlenir
        StatusCode = statusCode // İstenen HTTP durum kodu atanır
    };

    // Belirtilen hata mesajı ve HTTP durum koduyla başarısız sonuç oluşturur (varsayılan 400 Bad Request)
    public static ServiceResult Fail(string errorMessage, int statusCode = 400) => new()
    {
        Succeeded = false, // İşlem başarısız olarak işaretlenir
        ErrorMessage = errorMessage, // Hata açıklaması atanır
        StatusCode = statusCode // İlgili HTTP hata kodu atanır
    };

    // Aranan kayıt veritabanında bulunamadığında 404 Not Found sonucu döndürür
    public static ServiceResult NotFound(string errorMessage = "Kayıt bulunamadı.") =>
        Fail(errorMessage, 404); // 404 durum koduyla Fail metodunu çağırır

    // Kullanıcının ilgili kayıt/işlem üzerinde yetkisi olmadığında (IDOR vb.) 403 Forbidden sonucu döndürür
    public static ServiceResult Forbidden(string errorMessage = "Bu işlem için yetkiniz bulunmamaktadır.") =>
        Fail(errorMessage, 403); // 403 durum koduyla Fail metodunu çağırır

    // Randevu çakışması veya tekillik ihlali gibi durumlarda 409 Conflict sonucu döndürür
    public static ServiceResult Conflict(string errorMessage) =>
        Fail(errorMessage, 409); // 409 durum koduyla Fail metodunu çağırır
}

/// <summary>
/// Başarılı durumda yanında veri (Data) de taşıyan genel (generic) ServiceResult sınıfı.
/// </summary>
public class ServiceResult<T> : ServiceResult
{
    public T? Data { get; private init; } // İşlem başarılı olduğunda döndürülen tipli veri yükü

    // Başarılı durumda sonuç verisini ve HTTP durum kodunu (varsayılan 200) saran sonuç nesnesi üretir
    public static ServiceResult<T> Ok(T data, int statusCode = 200) => new()
    {
        Succeeded = true, // İşlem başarılı
        Data = data, // Dönen sonuç verisi atanır
        StatusCode = statusCode // HTTP durum kodu atanır (ör. 200 veya 201 Created)
    };

    // Veri taşımayan başarısız tipli sonuç nesnesi üretir (taban sınıftaki Fail metodunu gizleyerek tipli döner)
    public static new ServiceResult<T> Fail(string errorMessage, int statusCode = 400) => new()
    {
        Succeeded = false, // İşlem başarısız
        ErrorMessage = errorMessage, // Hata mesajı atanır
        StatusCode = statusCode // HTTP hata kodu atanır
    };

    // Tipli servis metotlarında kayıt bulunamadığında 404 Not Found sonucu döndürür
    public static new ServiceResult<T> NotFound(string errorMessage = "Kayıt bulunamadı.") =>
        Fail(errorMessage, 404); // Tipli 404 hatası üretir

    // Tipli servis metotlarında yetkisiz erişim (IDOR) durumunda 403 Forbidden sonucu döndürür
    public static new ServiceResult<T> Forbidden(string errorMessage = "Bu işlem için yetkiniz bulunmamaktadır.") =>
        Fail(errorMessage, 403); // Tipli 403 hatası üretir

    // Tipli servis metotlarında iş kuralı çakışması durumunda 409 Conflict sonucu döndürür
    public static new ServiceResult<T> Conflict(string errorMessage) =>
        Fail(errorMessage, 409); // Tipli 409 hatası üretir
}
