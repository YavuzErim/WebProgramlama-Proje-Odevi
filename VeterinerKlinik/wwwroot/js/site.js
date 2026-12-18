// ============================================================================
// site.js — Tüm Sayfalarda Çalışan Ortak İstemci Tarafı Etkileşimleri
// ============================================================================
// DOM tamamen yüklendiğinde çalışacak jQuery hazır (document ready) bloğunu başlatır.
$(function () {
    // 1. Aktif Navigasyon Vurgulama:
    // Mevcut tarayıcı URL yolunu (pathname) menü linkleriyle karşılaştırır
    // ve kullanıcının bulunduğu sayfaya karşılık gelen linke 'active' sınıfını ekler.
    // Tarayıcı adres çubuğundaki geçerli URL yolunu büyük/küçük harf duyarsız karşılaştırma için küçük harfe çevirir.
    const currentPath = window.location.pathname.toLowerCase();
    // Hem ana stüdyo üst menüsündeki hem de admin yan menüsündeki tüm .nav-link bağlantıları üzerinde döner.
    $('.navbar-studio .nav-link, .admin-sidebar .nav-link').each(function () {
        // İlgili menü bağlantısının href özniteliğini alır (boşsa boş string) ve küçük harfe çevirir.
        const href = ($(this).attr('href') || '').toLowerCase();
        // Kök yol ('/') dışındaki bağlantılar için geçerli URL bu yol ile başlıyorsa aktif olarak işaretler.
        if (href && href !== '/' && currentPath.startsWith(href)) {
            // Eşleşen menü bağlantısına Bootstrap/tema 'active' vurgu sınıfını ekler.
            $(this).addClass('active');
        // Ana sayfa bağlantısı ('/') için yalnızca URL tam olarak '/' ise aktif yapar (diğer tüm sayfaları eşlememek için).
        } else if (href === '/' && currentPath === '/') {
            // Ana sayfa menü bağlantısına 'active' sınıfını ekler.
            $(this).addClass('active');
        }
    });

    // 2. Anlık Kart/Liste Arama Filtresi:
    // 'data-studio-search' özniteliğine sahip arama kutularında kullanıcı yazdıkça
    // hedef CSS seçicideki (ör. .pet-card-col) elemanları sayfa yenilemeden filtreler.
    // 'data-studio-search' özniteliği tanımlanmış tüm input elemanlarında her karakter değişimini dinler.
    $('[data-studio-search]').on('input', function () {
        // Kullanıcının girdiği arama metnini string'e çevirip küçük harf yapar ve baş/son boşluklarını temizler.
        const q = $(this).val().toString().toLowerCase().trim();
        // Arama kutusunun filtreleyeceği hedef elemanların CSS seçicisini data özniteliğinden okur.
        const targetSelector = $(this).data('studio-search');
        // Hedef CSS seçiciyle eşleşen her kart veya liste satırı üzerinde döner.
        $(targetSelector).each(function () {
            // İlgili kartın/satırın içindeki tüm görünür metni küçük harfe çevirerek alır.
            const text = $(this).text().toLowerCase();
            // Arama metni boşsa veya eleman metni aranan ifadeyi içeriyorsa elemanı gösterir, aksi halde gizler.
            $(this).toggle(!q || text.includes(q));
        });
    });
});
