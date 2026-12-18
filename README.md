# WebProgramlama-Proje-Odevi

# PatiDost Veteriner Kliniği Randevu ve Hasta Takip Sistemi

- **Öğrenci Numarası / Adı Soyadı:** `b241200024` - [Yavuz Selim Erim]
- **Ders / Grup:** Web Programlama
- **GitHub Reposu:** https://github.com/YavuzErim/WebProgramlama-Proje-Odevi

---

## 1. Proje Tanıtımı

**PatiDost Veteriner Kliniği Randevu ve Hasta Takip Sistemi**, ASP.NET Core MVC (.NET 10 LTS) kullanılarak geliştirilmiş; kliniklerin, hizmetlerin, veteriner hekimlerin, evcil hayvanların, aşı kayıtlarının ve randevuların uçtan uca yönetilmesini sağlayan tam kapsamlı bir web uygulamasıdır.

### Mimari Özellikler
- **Teknolojiler:** ASP.NET Core MVC (.NET 10 LTS), C#, Entity Framework Core (Code First + Migrations), SQLite, LINQ, ASP.NET Core Identity, Bootstrap 5, jQuery + jQuery Validation, Resmî MCP C# SDK (`ModelContextProtocol.AspNetCore`).
- **Ortak Servis Katmanı (Service Layer):** Tüm iş kuralları (randevu çakışma kontrolü, hizmet süresi hesabı, veteriner müsaitlik kontrolü, aşı takvimi hesaplama, IDOR sahiplik denetimi, ciro raporlaması) `Services/` katmanında tek bir merkezde yazılmıştır. MVC Controller'ları, REST API Controller'ları ve MCP Araçları aynı servisleri kullanır.
- **Rol Bazlı Yetkilendirme & IDOR Koruması:**
  - `Admin` (`b241200024@sakarya.edu.tr`): Klinik, hizmet, veteriner, müsaitlik, randevu ve ciro raporlarının tam yönetimi (`Areas/Admin`).
  - `Veteriner`: Yalnızca kendisine atanan randevuları görüntüleme, onaylama/reddetme ve tamamlanan randevulara muayene notu ekleme (`VeterinerPanel`).
  - `Uye` (Hayvan Sahibi): Üyelik kaydı, evcil hayvan CRUD (fotoğraf yükleme dahil), aşı takibi CRUD ve anlık uygun saat seçimiyle randevu oluşturma/yönetme.
  - Tüm üye ve hekim işlemlerinde **IDOR koruması** uygulanır; başka bir kullanıcıya ait ID ile erişim girişimleri `403 Forbidden` ile engellenir.
- **Güvenlik:** Bağlantı dizeleri, parolalar ve gizli bilgiler kaynak kodda yer almaz; `dotnet user-secrets` / ortam değişkenleri ve `.gitignore` ile korunur. Kişisel MCP belirteçleri veritabanında yalnızca SHA-256 özeti (hash) olarak saklanır.

---

## 2. Veritabanı Modeli (ER Diyagramı)

```mermaid
erDiagram
    ApplicationUser ||--o{ EvcilHayvan : "sahip olur"
    ApplicationUser ||--o| Veteriner : "hekim hesabi"
    Klinik ||--o{ Hizmet : "sunar"
    Klinik ||--o{ Veteriner : "calistirir"
    Veteriner ||--o{ VeterinerHizmet : "verebilir"
    Hizmet ||--o{ VeterinerHizmet : "kapsar"
    Veteriner ||--o{ VeterinerMusaitlik : "musaitlik"
    EvcilHayvan ||--o{ AsiKaydi : "asilari"
    EvcilHayvan ||--o{ Randevu : "randevulari"
    Hizmet ||--o{ Randevu : "hizmeti"
    Veteriner ||--o{ Randevu : "hekimi"

    ApplicationUser {
        string Id PK
        string Email
        string AdSoyad
        string Telefon
        string McpTokenHash
    }
    Klinik {
        int Id PK
        string Ad
        string Adres
        string Telefon
        time AcilisSaati
        time KapanisSaati
        bool AktifMi
    }
    Hizmet {
        int Id PK
        int KlinikId FK
        string Ad
        int SureDakika
        decimal Ucret
        bool AktifMi
    }
    Veteriner {
        int Id PK
        int KlinikId FK
        string UserId FK
        string AdSoyad
        string Unvan
        string UzmanlikAlani
        bool AktifMi
    }
    VeterinerHizmet {
        int VeterinerId PK,FK
        int HizmetId PK,FK
    }
    VeterinerMusaitlik {
        int Id PK
        int VeterinerId FK
        int Gun
        time BaslangicSaati
        time BitisSaati
    }
    EvcilHayvan {
        int Id PK
        string SahipId FK
        string Ad
        string Tur
        string Irk
        date DogumTarihi
        decimal KiloKg
        string FotografYolu
    }
    AsiKaydi {
        int Id PK
        int EvcilHayvanId FK
        string AsiAdi
        date YapildigiTarih
        date SonrakiDozTarihi
        string VeterinerAdi
    }
    Randevu {
        int Id PK
        int EvcilHayvanId FK
        int HizmetId FK
        int VeterinerId FK
        datetime BaslangicZamani
        datetime BitisZamani
        int SureDakika
        decimal Ucret
        int Durum
        string SahipNotu
        string MuayeneNotu
    }
```

---

## 3. Kurulum ve Çalıştırma

### Ön Koşullar
- .NET 10 SDK

### 1. User Secrets Yapılandırması
Bağlantı dizesi ve başlangıç (Seed) hesap parolaları güvenlik gereği kaynak kodda tutulmaz. Proje klasöründe aşağıdaki komutları çalıştırın:

```bash
cd VeterinerKlinik
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Data Source=veteriner.db"
dotnet user-secrets set "SeedAdmin:Email" "b241200024@sakarya.edu.tr"
dotnet user-secrets set "SeedAdmin:Password" "sau"
dotnet user-secrets set "SeedDemo:VeterinerPassword" "vet123"
dotnet user-secrets set "SeedDemo:UyePassword" "uye123"
```

### 2. Veritabanı Migration ve Çalıştırma
```bash
dotnet ef database update
dotnet run
```

Uygulama ilk açıldığında roller (`Admin`, `Veteriner`, `Uye`), örnek klinikler, hizmetler, veteriner hekimler (müsaitlikleriyle birlikte), demo hayvan sahibi (`uye@patidostvet.com`), örnek evcil hayvanlar (`Pamuk`, `Karabaş`) ve aşı/randevu verileri otomatik olarak oluşturulur.

---

## 4. REST API Uçları

Tüm REST API uçları Entity yerine **DTO** döndürür ve doğru HTTP durum kodlarını (`200`, `201`, `400`, `401`, `403`, `404`, `409`) kullanır.

| Metot | Uç Nokta | Yetki | Açıklama |
| :--- | :--- | :--- | :--- |
| `GET` | `/api/veterinerler?uzmanlik=...&klinikId=...` | Herkese Açık | Aktif veterinerleri, uzmanlıklarını, hizmetlerini ve müsaitliklerini listeler |
| `GET` | `/api/veterinerler/uygun?hizmetId=1&tarih=2026-12-21` | Herkese Açık | Belirli hizmet ve tarih için çakışmasız boş saatleri listeler |
| `GET` | `/api/hayvanlar/{id}/asilar` | Üye / Veteriner / Admin | Evcil hayvanın geçmiş, yaklaşan ve gecikmiş aşılarını döner (IDOR korumalı) |
| `GET` | `/api/randevular` | Giriş Yapmış Kullanıcı | Kullanıcının rolüne göre kendi randevularını listeler |
| `POST` | `/api/randevular` | Giriş Yapmış Kullanıcı | Yeni randevu oluşturur (`201 Created`, çakışmada `409 Conflict`) |
| `GET` | `/api/raporlar/hizmet-ciro?baslangic=...&bitis=...` | Yalnızca Admin | Hizmet türüne göre randevu sayısı ve toplam/gerçekleşen ciro raporu |
| `POST` | `/api/auth/mcp-token` | Herkese Açık (E-posta+Şifre) | MCP ve API istemcileri için kişisel Bearer Token üretir (`201 Created`) |

### Örnek REST API İstek ve Cevabı

**İstek:**
```http
GET /api/veterinerler/uygun?hizmetId=1&tarih=2026-12-21 HTTP/1.1
Host: localhost:5057
```

**Cevap (`200 OK`):**
```json
[
  {
    "veterinerId": 1,
    "veterinerTamAd": "Uzm. Vet. Hek. Ayşe Yılmaz",
    "uzmanlikAlani": "Küçük Hayvan & İç Hastalıkları",
    "klinikAdi": "PatiDost Merkez Veteriner Kliniği",
    "hizmetId": 1,
    "hizmetAdi": "Genel Muayene",
    "sureDakika": 30,
    "ucret": 650.0,
    "tarih": "2026-12-21",
    "uygunSaatler": ["09:00", "09:30", "10:00", "10:30", "11:00"]
  }
]
```

---

## 5. MCP (Model Context Protocol) Sunucusu ve Test Rehberi

Uygulama `ModelContextProtocol.AspNetCore` paketini kullanarak `/mcp` adresinde Streamable HTTP tabanlı bir MCP sunucusu yayınlar.

### Sunulan MCP Araçları (Tools)
1. **`hizmetleri_listele`**: Kliniklerdeki aktif hizmetlerin ID, süre ve ücret bilgilerini listeler.
2. **`uygun_saatler(hizmetId, tarih)`**: Belirli hizmet ve gün (`yyyy-MM-dd`) için uygun veteriner hekimleri ve boş saat dilimlerini döner.
3. **`asi_takvimi(hayvanAdi)`**: Kimliği doğrulanmış kullanıcının kendi evcil hayvanının geçmiş, yaklaşan ve gecikmiş aşılarını döner (IDOR korumalı).
4. **`randevu_olustur(hayvanAdi, hizmetId, veterinerId, tarihSaat, notlar?)`**: *(Veri yazan araç)* `Bekliyor` durumunda randevu oluşturur; saat/müsaitlik/hizmet süresi çakışması varsa nedenini açıkça döndürür.

### MCP Inspector ile Adım Adım Test Etme

1. **Uygulamayı başlatın:**
   ```bash
   cd VeterinerKlinik
   dotnet run
   ```
   (Varsayılan adres: `http://localhost:5057` veya `https://localhost:7278`.)

2. **Kişisel MCP Erişim Belirteci (Bearer Token) alın:**
   - **Yöntem A (Web Arayüzü):** Tarayıcıda giriş yapın (ör. `uye@patidostvet.com`) -> üst menüden **MCP Token** (`/Account/McpToken`) sayfasına gidin -> **Yeni Token Üret** butonuna tıklayıp `vet_mcp_...` token'ını kopyalayın.
   - **Yöntem B (REST API):**
     ```bash
     curl -X POST http://localhost:5057/api/auth/mcp-token ^
       -H "Content-Type: application/json" ^
       -d "{\"email\":\"uye@patidostvet.com\",\"password\":\"uye123\"}"
     ```

3. **MCP Inspector'ı başlatın:**
   ```bash
   npx @modelcontextprotocol/inspector
   ```

4. **Sunucuya bağlanın:**
   - **Transport Type:** `Streamable HTTP`
   - **URL:** `http://localhost:5057/mcp`
   - **Authentication / Custom Headers:**
     - Header Adı: `Authorization`
     - Header Değeri: `Bearer vet_mcp_<KOPYALADIGINIZ_TOKEN>`
   - **Connect** butonuna tıklayın. (Token olmadan bağlanmaya çalışıldığında sunucu `401 Unauthorized` döndürerek yetkilendirme korumasını kanıtlar.)

5. **Araçları (Tools) çağırın:**
   - **Tools -> List Tools** ile 4 aracın listelendiğini doğrulayın.
   - `asi_takvimi` aracını `{"hayvanAdi": "Pamuk"}` ile çağırın -> Pamuk'un geçmiş ve yaklaşan aşıları döner.
   - `uygun_saatler` aracını `{"hizmetId": 1, "tarih": "2026-12-21"}` ile çağırın -> boş hekim ve saatler döner.
   - `randevu_olustur` aracını `{"hayvanAdi": "Pamuk", "hizmetId": 1, "veterinerId": 1, "tarihSaat": "2026-12-21 14:00"}` ile çağırın -> `Bekliyor` durumunda randevu oluşur; aynı saate ikinci kez çağırıldığında çakışma nedeni açıkça döner.

---

## 6. Ekran Görüntüleri
