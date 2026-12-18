using Microsoft.AspNetCore.Identity.EntityFrameworkCore; // IdentityDbContext sınıfını kullanabilmek için
using Microsoft.EntityFrameworkCore; // DbContextOptions, DbSet, ModelBuilder ve DeleteBehavior sınıfları için
using VeterinerKlinik.Models; // Veritabanı tablolarına karşılık gelen domain varlık (entity) sınıfları için

namespace VeterinerKlinik.Data; // Veri erişim katmanı (Data Access Layer) ad alanı

/// <summary>
/// Entity Framework Core veritabanı bağlamı (DbContext).
/// IdentityDbContext'ten kalıtım aldığı için ASP.NET Core Identity tablolarını
/// (AspNetUsers, AspNetRoles vb.) ve kliniğe ait tüm domain tablolarını tek çatı altında yönetir.
/// </summary>
// Birincil kurucu (primary constructor) ile DI üzerinden gelen DbContextOptions yapılandırmasını alır
public class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
    // Taban IdentityDbContext sınıfına ApplicationUser kullanıcı tipini ve options nesnesini iletir
    : IdentityDbContext<ApplicationUser>(options)
{
    // Her DbSet<T> veritabanında karşılık gelen tabloyu temsil eder.
    public DbSet<Klinik> Klinikler => Set<Klinik>(); // Klinikler tablosu
    public DbSet<Hizmet> Hizmetler => Set<Hizmet>(); // Klinik hizmetleri tablosu
    public DbSet<Veteriner> Veterinerler => Set<Veteriner>(); // Veteriner hekim profilleri tablosu
    public DbSet<VeterinerHizmet> VeterinerHizmetler => Set<VeterinerHizmet>(); // Veteriner-Hizmet çoka-çok ara tablosu
    public DbSet<VeterinerMusaitlik> VeterinerMusaitlikler => Set<VeterinerMusaitlik>(); // Hekimlerin haftalık çalışma saatleri tablosu
    public DbSet<EvcilHayvan> EvcilHayvanlar => Set<EvcilHayvan>(); // Üyelere ait evcil hayvan kayıtları tablosu
    public DbSet<AsiKaydi> AsiKayitlari => Set<AsiKaydi>(); // Evcil hayvanların aşı geçmişi ve sonraki doz kayıtları tablosu
    public DbSet<Randevu> Randevular => Set<Randevu>(); // Randevu kayıtları tablosu

    /// <summary>
    /// Fluent API ile tablolar arası ilişkiler (Foreign Key), silme davranışları (Cascade/Restrict),
    /// hassas ondalık alanlar (decimal precision) ve sorgu hızlandıran indeksler tanımlanır.
    /// </summary>
    protected override void OnModelCreating(ModelBuilder builder)
    {
        // Identity tablolarının kendi anahtar ve indeks ayarları korunmalıdır.
        base.OnModelCreating(builder);

        // Klinik adına göre sıralama/arama için indeks
        builder.Entity<Klinik>(entity =>
        {
            // Klinik.Ad sütunu üzerinde arama/sıralama performansını artıran indeks oluşturur
            entity.HasIndex(k => k.Ad);
        });

        // Hizmet -> Klinik (1-N): Klinik silinirken bağlı hizmetler varsa veritabanı engeller (Restrict).
        builder.Entity<Hizmet>(entity =>
        {
            // Ucret decimal sütununu toplam 10 basamak ve virgülden sonra 2 ondalık basamak olarak sınırlar
            entity.Property(h => h.Ucret).HasPrecision(10, 2);
            // Her hizmetin tek bir kliniğe ait olduğunu tanımlar
            entity.HasOne(h => h.Klinik)
                // Bir kliniğin birden fazla hizmete sahip olabileceğini belirtir
                .WithMany(k => k.Hizmetler)
                // Yabancı anahtar (Foreign Key) olarak Hizmet.KlinikId sütununu kullanır
                .HasForeignKey(h => h.KlinikId)
                // Klinik silinmeye çalışıldığında bağlı hizmetler varsa silmeyi engeller (veri bütünlüğü)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // Veteriner -> Klinik (1-N) ve Veteriner -> ApplicationUser (1-0..1 opsiyonel hesap bağı)
        builder.Entity<Veteriner>(entity =>
        {
            // Her veterinerin tek bir kliniğe bağlı olduğunu tanımlar
            entity.HasOne(v => v.Klinik)
                // Bir kliniğin birden fazla veterinere sahip olabileceğini belirtir
                .WithMany(k => k.Veterinerler)
                // Yabancı anahtar olarak Veteriner.KlinikId sütununu kullanır
                .HasForeignKey(v => v.KlinikId)
                // Bağlı veterineri olan kliniğin silinmesini engeller
                .OnDelete(DeleteBehavior.Restrict);

            // Bir kullanıcı hesabı silinirse veteriner profili silinmez, sadece UserId null olur (SetNull).
            entity.HasOne(v => v.User) // Veterinerin isteğe bağlı bir Identity kullanıcı hesabına sahip olabileceğini tanımlar
                .WithOne(u => u.VeterinerProfil) // Kullanıcının da en fazla bir veteriner profiliyle eşleşebileceğini belirtir (1-1)
                .HasForeignKey<Veteriner>(v => v.UserId) // Yabancı anahtar Veteriner tablosundaki UserId sütunundadır
                .OnDelete(DeleteBehavior.SetNull); // İlgili kullanıcı silinirse Veteriner.UserId alanını null yapar

            // Aynı kullanıcı hesabı birden fazla veteriner profiline bağlanamaz (Unique Index).
            entity.HasIndex(v => v.UserId).IsUnique();
        });

        // Veteriner <-> Hizmet (N-N Çoka-Çok Ara Tablo): Bileşik birincil anahtar (Composite PK)
        builder.Entity<VeterinerHizmet>(entity =>
        {
            // VeterinerId ve HizmetId ikilisinden oluşan bileşik birincil anahtar tanımlar (tekrar eşleşmeyi önler)
            entity.HasKey(vh => new { vh.VeterinerId, vh.HizmetId });

            // Ara tablodaki her kaydın bir Veteriner'e ait olduğunu belirtir
            entity.HasOne(vh => vh.Veteriner)
                .WithMany(v => v.VeterinerHizmetler) // Veterinerin birden çok hizmet eşleşmesi olabilir
                .HasForeignKey(vh => vh.VeterinerId) // Yabancı anahtar VeterinerId sütunudur
                .OnDelete(DeleteBehavior.Cascade); // Veteriner silinirse ilgili hizmet eşleşmeleri de otomatik silinir

            // Ara tablodaki her kaydın bir Hizmet'e ait olduğunu belirtir
            entity.HasOne(vh => vh.Hizmet)
                .WithMany(h => h.VeterinerHizmetler) // Hizmet birden çok veterinere atanabilir
                .HasForeignKey(vh => vh.HizmetId) // Yabancı anahtar HizmetId sütunudur
                .OnDelete(DeleteBehavior.Cascade); // Hizmet silinirse ilgili veteriner eşleşmeleri de otomatik silinir
        });

        // VeterinerMusaitlik -> Veteriner (1-N): Hekim silinirse müsaitlikleri de silinir (Cascade).
        builder.Entity<VeterinerMusaitlik>(entity =>
        {
            // Her müsaitlik kaydının bir veterinere ait olduğunu belirtir
            entity.HasOne(vm => vm.Veteriner)
                .WithMany(v => v.Musaitlikler) // Bir veterinerin birden çok gün/saat müsaitliği olabilir
                .HasForeignKey(vm => vm.VeterinerId) // Yabancı anahtar VeterinerId sütunudur
                .OnDelete(DeleteBehavior.Cascade); // Veteriner silindiğinde tüm müsaitlik kayıtları da silinir

            // Belirli bir hekimin belirli bir gündeki çalışma saatlerini hızlı sorgulamak için bileşik indeks
            entity.HasIndex(vm => new { vm.VeterinerId, vm.Gun });
        });

        // EvcilHayvan -> ApplicationUser (1-N): Hayvan sahibi ilişkisi
        builder.Entity<EvcilHayvan>(entity =>
        {
            // KiloKg decimal sütununu toplam 5 basamak ve virgülden sonra 2 ondalık basamak (ör. 999.99) olarak ayarlar
            entity.Property(e => e.KiloKg).HasPrecision(5, 2);
            // Her evcil hayvanın bir sahibi (ApplicationUser) olduğunu belirtir
            entity.HasOne(e => e.Sahip)
                .WithMany(u => u.EvcilHayvanlar) // Bir kullanıcının birden çok evcil hayvanı olabilir
                .HasForeignKey(e => e.SahipId) // Yabancı anahtar EvcilHayvan.SahipId sütunudur
                .OnDelete(DeleteBehavior.Cascade); // Kullanıcı hesabı silinirse ona ait evcil hayvan kayıtları da silinir

            // MCP araçlarında kullanıcının hayvanını adına göre hızlı bulmak için bileşik indeks
            entity.HasIndex(e => new { e.SahipId, e.Ad });
        });

        // AsiKaydi -> EvcilHayvan (1-N): Hayvan silindiğinde aşı geçmişi de silinir.
        builder.Entity<AsiKaydi>(entity =>
        {
            // Her aşı kaydının tek bir evcil hayvana ait olduğunu belirtir
            entity.HasOne(a => a.EvcilHayvan)
                .WithMany(e => e.AsiKayitlari) // Bir evcil hayvanın birden çok aşı kaydı olabilir
                .HasForeignKey(a => a.EvcilHayvanId) // Yabancı anahtar AsiKaydi.EvcilHayvanId sütunudur
                .OnDelete(DeleteBehavior.Cascade); // Evcil hayvan silindiğinde aşı geçmişi de otomatik silinir
        });

        // Randevu ilişkileri: EvcilHayvan, Hizmet ve Veteriner
        builder.Entity<Randevu>(entity =>
        {
            // Randevu anındaki sabitlenen ücret bilgisinin decimal hassasiyetini (10,2) olarak belirler
            entity.Property(r => r.Ucret).HasPrecision(10, 2);

            // Her randevunun bir evcil hayvana bağlı olduğunu tanımlar
            entity.HasOne(r => r.EvcilHayvan)
                .WithMany(e => e.Randevular) // Bir evcil hayvanın birden çok randevusu olabilir
                .HasForeignKey(r => r.EvcilHayvanId) // Yabancı anahtar Randevu.EvcilHayvanId sütunudur
                .OnDelete(DeleteBehavior.Cascade); // Evcil hayvan silinirse ona bağlı randevular da silinir

            // Geçmiş randevusu olan hizmet veya hekimin yanlışlıkla silinmesini engellemek için Restrict
            entity.HasOne(r => r.Hizmet) // Her randevu tek bir hizmet türünü içerir
                .WithMany(h => h.Randevular) // Bir hizmet için birden fazla randevu alınabilir
                .HasForeignKey(r => r.HizmetId) // Yabancı anahtar Randevu.HizmetId sütunudur
                .OnDelete(DeleteBehavior.Restrict); // Randevusu bulunan hizmetin silinmesini engeller

            // Her randevu tek bir veteriner hekime atanır
            entity.HasOne(r => r.Veteriner)
                .WithMany(v => v.Randevular) // Bir veterinerin birden çok randevusu olabilir
                .HasForeignKey(r => r.VeterinerId) // Yabancı anahtar Randevu.VeterinerId sütunudur
                .OnDelete(DeleteBehavior.Restrict); // Randevusu bulunan veterinerin silinmesini engeller

            // Randevu çakışma kontrolünü hızlandıran indeks (Veteriner + Başlangıç + Bitiş)
            entity.HasIndex(r => new { r.VeterinerId, r.BaslangicZamani, r.BitisZamani });
        });

        // MCP Bearer token doğrulamasında hash aramasını hızlandıran indeks
        builder.Entity<ApplicationUser>(entity =>
        {
            // ApplicationUser.McpTokenHash sütununda hızlı arama için indeks ekler
            entity.HasIndex(u => u.McpTokenHash);
        });
    }
}
