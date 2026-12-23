SilNet 0.6.0 — Daha akıllı bağlantı doğrulaması

- Seçili uygulamaların tamamı için birer web hedefi ve özel alan adları test edilir; üç hedef sınırı kaldırıldı.
- En fazla dört eşzamanlı istek. Profil denemeleri başarısız hedeflere odaklanır; kazanan yöntem tam listede yeniden doğrulanır.
- HTTP 403/429/5xx sunucu yanıtı ile DNS/HTTPS bağlantı hatası ayrılır. Uygulama erişimi doğrulanmadan tam başarı gösterilmez.
- Profil geçişlerinde aynı ağ ve hedefler için DNS oturumu korunur. Ağ/hedef değişimi veya Durdur, DNS oturumunu temizler.
- Aynı DNS soruları sürerken birleştirilir; başarısız sorgu sonraki denemeyi 30 saniye kilitlemez.
- Wi-Fi/Ethernet/ağ profili değişiminde eski sonuçlar geçersiz kılınır ve kullanıcı bağlantı istemişse yeni ağda tekrar doğrulanır. İptal/Durdur tercihi korunur.
- Otomatik aramada 90 saniyelik test bütçesi uygulanır; Windows izin beklemesi ve kapanış süreleri buna dahil değildir. HTTPS ölçümleri ses/oyun pingi değildir.

0.5.0 kullanıcıları uygulamadaki Güncelle düğmesini kullanabilir. Daha eski sürümler kurulum paketini bir kez elle yüklemelidir.

Küçük: SilNet-Setup-0.6.0-win-x64.exe
Tam: SilNet-Setup-Full-0.6.0-win-x64.exe

Windows 10/11 x64. Ücretsiz ve açık kaynak. Her ISS'de erişim veya gecikme iyileşmesi garantisi verilmez.
