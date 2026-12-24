SilNet 0.9.0 — Harici uygulamasız bağlantı

- WARP, ByeDPI ve ProxiFyre kurulum ve bağlantı akışları kaldırıldı. Paketle gelen Zapret2 ana motor olarak kullanılır.
- Otomatik seçim önce doğrudan erişimi, sonra yalnız şifreli DNS'i dener. DNS yeterliyse Zapret2 alt süreci başlamaz.
- DNS'in kısmi sonucu daha iyiyse yeniden doğrulanarak korunur.
- Discord gateway ve Roblox WindowsPlayer sürüm API yanıtları kontrol edilir. Bu testler kullanıcı girişi, ses veya oyun oturumu garantisi değildir.

0.8 kullanıcıları: Eski SilNet'i tepsiden tamamen kapatın; varsa resmî WARP uygulamasında bağlantıyı kesin. Önceden yüklenen Cloudflare ve paylaşılan sürücüler otomatik kaldırılmaz. Yeni SilNet bunlara ihtiyaç duymaz. Hedefler ve sağlayıcı tercihleri korunur.

- Seçili uygulamaların tamamı için birer web hedefi ve özel alan adları test edilir; üç hedef sınırı kaldırıldı.
- En fazla dört eşzamanlı istek. Profil denemeleri başarısız hedeflere odaklanır; kazanan yöntem tam listede yeniden doğrulanır.
- HTTP 403/429/5xx sunucu yanıtı ile DNS/HTTPS bağlantı hatası ayrılır. Uygulama erişimi doğrulanmadan tam başarı gösterilmez.
- Profil geçişlerinde aynı ağ ve hedefler için DNS oturumu korunur. Ağ/hedef değişimi veya Durdur, DNS oturumunu temizler.
- Aynı DNS soruları sürerken birleştirilir; başarısız sorgu sonraki denemeyi 30 saniye kilitlemez.
- Wi-Fi/Ethernet/ağ profili değişiminde eski sonuçlar geçersiz kılınır ve kullanıcı bağlantı istemişse yeni ağda tekrar doğrulanır. İptal/Durdur tercihi korunur.
- Otomatik aramada 90 saniyelik test bütçesi uygulanır; Windows izin beklemesi ve kapanış süreleri buna dahil değildir. HTTPS ölçümleri ses/oyun pingi değildir.

0.5.0 kullanıcıları uygulamadaki Güncelle düğmesini kullanabilir. Daha eski sürümler kurulum paketini bir kez elle yüklemelidir.

[Küçük kurulum](https://github.com/thetomentosa/SilNet/releases/download/v0.9.0/SilNet-Setup-0.9.0-win-x64.exe) · [Tam kurulum](https://github.com/thetomentosa/SilNet/releases/download/v0.9.0/SilNet-Setup-Full-0.9.0-win-x64.exe)

Windows 10/11 x64. Ücretsiz ve açık kaynak. Her ISS'de erişim, Remote Play/anti-cheat uyumluluğu veya sıfır ping artışı garantisi verilmez. Şifreli DNS aşaması da WinDivert kullanır.
