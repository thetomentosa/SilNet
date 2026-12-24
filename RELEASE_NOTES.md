SilNet 0.8.0 — Tek Bağlan ile resmî Cloudflare WARP

- Varsayılan WARP bağlantısı sağlayıcı veya uygulama seçmeden cihazın TCP/UDP internet trafiğini Cloudflare ağına taşır. Cloudflare'ın varsayılan yönlendirme ve yerel ağ istisnaları korunur.
- Resmî istemci eksikse ilk kullanım onayından sonra yaklaşık 69 MB paket indirilir. Sabit sürüm/boyut, SHA-256 ve Windows Cloudflare yayıncı imzası doğrulanır; yönetici izni gerekir.
- MASQUE otomatik UDP/HTTPS, HTTPS/TCP ve WireGuard adayları denenir. Komutun başarılı olması yeterli sayılmaz; HTTPS isteğinin gerçekten WARP tünelinden geçtiği doğrulanır.
- Durdur, İptal ve Çıkış bağlantıyı kapatıp SilNet'in değiştirdiği önceki mod/protokol tercihlerini geri yükler. Ani kapanışta kalan oturum kaydı sonraki Bağlan veya kaldırma sırasında kurtarılır.
- Önceden etkin ya da kurumsal WARP kaydı devralınmaz. Eski bir Cloudflare kurulumu sessizce değiştirilmez.
- Ağ değişiminde erişim yeniden doğrulanır. Resmî istemci yeniden bağlanmayı yönetir; SilNet doğrulanamayan bağlantıyı başarılı göstermez ve sessizce doğrudan bağlantıya geçmez.
- Standart DPI ve Seçili uygulamalar yöntemleri Ayarlar → Bağlantı yöntemi altında korunur. Eski sağlayıcı/uygulama tercihleri silinmez. WARP bağlantısı WinDivert veya ProxiFyre başlatmaz.

Kullanım: SilNet'i aç → Bağlan → ilk kullanımda Cloudflare koşullarını onayla → gerekirse kurulum iznini ver. Kurulum yeniden başlatma isterse Windows'u yeniden başlat.

WARP internet rotasını değiştirir; Remote Play'in internet trafiği ve diğer oyunlar da tünelden geçebilir. Her ISS/site/oyunda çalışma, anonimlik, anti-cheat uyumu veya sıfır ping etkisi garanti edilmez. Türkiye ISS'lerinde gerçek oyun/Discord ses/PS5 oturumu ölçülmedi; otomatik Windows testlerinde gerçek WARP tüneli, HTTPS erişimi, iptal ve çökme sonrası kurtarma sınandı.

Küçük: SilNet-Setup-0.8.0-win-x64.exe
Tam: SilNet-Setup-Full-0.8.0-win-x64.exe
Windows 10/11 x64. SilNet ve temel WARP bağlantısı ücretsizdir. WARP+ satın alınmaz. İlk WARP hazırlığı her iki pakette de internet gerektirir.
Cloudflare WARP ayrı bir uygulama/hizmettir ve SilNet kaldırılırken korunur; istenirse Windows Yüklü uygulamalar'dan ayrıca kaldırılabilir.
