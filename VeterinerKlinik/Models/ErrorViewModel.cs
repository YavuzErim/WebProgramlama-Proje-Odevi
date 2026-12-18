namespace VeterinerKlinik.Models; // Uygulama modelleri ad alanı

// MVC hata sayfasında (/Home/Error) istek takip kimliğini göstermek için kullanılan model
public class ErrorViewModel
{
    // Hatanın oluştuğu HTTP isteğinin benzersiz izleme kimliği (Activity.Current?.Id veya HttpContext.TraceIdentifier)
    public string? RequestId { get; set; }

    // RequestId boş değilse hata görünümünde bu kimliğin kullanıcıya gösterilip gösterilmeyeceğini belirler
    public bool ShowRequestId => !string.IsNullOrEmpty(RequestId);
}
