# WARP test kapsamı

SilNet'in otomatik testleri geçici GitHub Windows makinelerinde çalışır. Gerçek tünel kurulması belirli bir Türk internet sağlayıcısı, oyun hesabı veya PS5 oturumu için çalışma garantisi değildir.

| Kontrol | Yöntem |
| --- | --- |
| Resmî MSI ve CLI | Sabit SHA-256, boyut, sürüm ve Windows yayıncı imzası |
| Gerçek tünel | `warp-cli` durumu ve yeni HTTPS bağlantısında `warp=on/plus` |
| Discord ve Roblox | Tünelden HTTPS sunucu yanıtı; hesap/oyun oturumu değildir |
| İptal | Gerçek ayrı yardımcı süreç/pipe üzerinden iptal ve bağlantının kapanması |
| Ani kapanış | Tüneli açan test sürecinin sonlandırılması ve kayıttan kurtarma |
| Önceki tercihler | Mod/protokol geri yüklemesi; sonradan değiştirilen ayarın korunması |
| Alternatif yöntemler | Birim testlerinde MASQUE → HTTPS/TCP → WireGuard kararları ve başarısızlık temizliği |
| Arayüz | Dar/geniş pencere, tek WARP bağlantı eylemi ve boş başlayan Cloudflare onay kutusu |
| Kurulum/güncelleme | Küçük/tam paket, eksik .NET, güncelleme sonrası açılma, ayarların korunması |

## Henüz saha testi yapılmayanlar

| Bağlantı | Durum |
| --- | --- |
| Türk Telekom fiber/DSL | Ölçülmedi |
| Turkcell Superonline | Ölçülmedi |
| TurkNet | Ölçülmedi |
| Vodafone Net | Ölçülmedi |
| Kablonet | Ölçülmedi |
| Mobil / CGNAT / farklı modemler | Ölçülmedi |
| Gerçek Discord ses, Roblox oyun ve PS5 Remote Play oturumu | Ölçülmedi |

Her protokolün gerçek ağda erişilebilirliği farklıdır. CI'da ilk yöntem başarılıysa diğerlerinin aynı ağda zorla çalıştığı iddia edilmez. WARP'ın resmî tam tünel modu TCP/UDP destekler; HTTPS testi her oyunun UDP oturumunu doğrulamaz.

Sorun bildirirken SilNet sürümünü, Windows sürümünü, ISS/bağlantı türünü ve Tanılama sonucunu ekleyebilirsin. Parola, hesap anahtarı, tam Cloudflare günlükleri veya kişisel IP bilgilerini herkese açık paylaşma.
