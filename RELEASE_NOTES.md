SilNet 0.7.0 — Discord uyumluluk modu

- Ayarlar'dan açılan yeni mod yalnızca Discord, PTB ve Canary kurulum klasörlerinin TCP bağlantılarını yönlendirir. Remote Play ve oyunlar normal bağlantıda kalır; UDP ve yerel ağ doğrudan gider.
- ByeDPI, ProxiFyre ve gerekiyorsa Windows Packet Filter / Microsoft VC++ resmi kaynaklardan otomatik indirilir. Sabit sürüm, boyut ve SHA-256 doğrulaması yapılır; Windows yönetici izni gerekir.
- İlk bileşen kurulumundan sonra Windows'u yeniden başlat. Ardından SilNet'te Bağlan'a bas. Açık Discord bağlantılarını yenilemek için Discord'u yeniden açmak gerekebilir.
- Bu mod WinDivert motorunu başlatmaz. Başka bağlantı araçlarını önce kapat; SilNet ortak sürücüleri silmez veya durdurmaz. Standart modu kullandıktan sonra uyumluluk moduna dönüş yeniden başlatma gerektirebilir.
- Discord için uygulama içi şifreli DNS desteği; sistem DNS ve proxy ayarları korunur. TLS sertifika doğrulaması ve uçtan uca şifreleme korunur.
- Yerel yönlendirme için güvenlik duvarı izni yalnız motor dosyası ve oturum TCP portlarıyla sınırlıdır; Durdur ile kaldırılır. Güvenlik duvarı kapatılmaz.
- Bileşen hazırlama/onarım ekranı ve SilNet'e ait uyumluluk dosyalarını kaldırma eklendi. Paylaşılan sürücü ve çalışma zamanları kaldırılmaz.
- Önceki otomatik güncelleme, ağ değişimi doğrulaması ve standart bağlantı özellikleri korunur.

Kullanım: Ayarlar → Discord uyumluluk modu → Bağlan → Bileşenleri hazırla → Windows'u yeniden başlat → Bağlan.

Discord ses/ekran paylaşımı UDP erişimine bağlıdır. Bu mod UDP engelini çözmez. Gerçek PS5 oturumu, her ISS'de erişim veya sıfır ping etkisi garanti edilmez. Tarayıcıdaki Discord ve özel kurulum klasörleri bu modun kapsamına girmez.

Küçük kurulum: SilNet-Setup-0.7.0-win-x64.exe (.NET eksikse otomatik indirilir).
Tam kurulum: SilNet-Setup-Full-0.7.0-win-x64.exe (.NET dahil).
İsteğe bağlı uyumluluk bileşenlerinin ilk hazırlanması her iki pakette de internet gerektirir.

0.5.0 ve sonraki sürümlerde Güncelle → İndir ve güncelle kullanılabilir; ayarlar korunur.
Windows 10/11 x64. Ücretsiz ve açık kaynak.
