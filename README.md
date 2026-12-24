<p align="center"><img src="Assets/SilNet.png" width="96" alt="SilNet kalpli S logosu"></p>
<h1 align="center">SilNet · Windows için ücretsiz WARP ve bağlantı yöneticisi</h1>
<p align="center">Tek Bağlan · Cloudflare WARP ile TCP/UDP · Discord ve Roblox · Türkçe glassmorphism arayüz</p>
<p align="center"><a href="https://github.com/thetomentosa/SilNet/releases/latest">Windows için indir</a> · <a href="https://github.com/thetomentosa/SilNet/issues">Sorun bildir</a></p>

**SilNet**, Windows 10/11 x64 için ücretsiz, açık kaynaklı bir bağlantı yöneticisidir. Varsayılan **WARP** seçeneği, resmî Cloudflare istemcisiyle internet trafiğini tüneller. Sağlayıcı veya uygulama seçmeden **Bağlan**'a basabilirsin. Standart DPI yöntemleri ve uygulama bazlı ByeDPI yönlendirmesi Ayarlar'da alternatif olarak korunur.

SilNet bağımsız bir projedir. Cloudflare istemcisini değiştirmez veya kendi paketinde yeniden dağıtmaz; resmî kaynaktan indirip belgelenmiş komut arayüzüyle yönetir.

![SilNet Windows uygulaması: tek düğmeyle WARP bağlantısı ve mavi cam arayüz](docs/preview.png)

### Neler sunar?

- **Sade Windows arayüzü:** mavi cam katmanlar, dar pencerelerde uyarlanan düzen ve azaltılmış hareket tercihine uyan geçişler.
- **Tek düğmeyle WARP:** TCP ve UDP trafiği Cloudflare ağı üzerinden gider. MASQUE otomatik UDP/HTTPS, HTTPS/TCP ve WireGuard adayları gerçek tünel erişimiyle doğrulanır.
- **Türkiye ISS profilleri:** alternatif Standart DPI yönteminde Türk Telekom, Superonline, TurkNet, Vodafone Net ve diğer sağlayıcılar için başlangıç sıraları.
- **14 hizmet seçimi:** Discord, Roblox, Wattpad, YouTube, Instagram ve diğer hedefler; ayrıca özel alan adı ekleme.
- **İsteğe bağlı şifreli DNS:** seçili alan adlarının sorguları için geçici DoH desteği.
- **Seçili uygulamalar:** alternatif yöntem Discord, Roblox ve seçtiğin uygulamaların TCP bağlantılarını ByeDPI + ProxiFyre üzerinden yönlendirir; seçilmemiş uygulamalar ve UDP doğrudan kalır.
- **Kolay kurulum:** küçük kurulum eksik .NET'i otomatik hazırlar; tam paket internetsiz kurulur.
- **GitHub güncelleme bildirimi:** yeni kararlı sürümü haber verir; paketi indirip doğrular ve ayarlarını koruyarak günceller.
- **Ücretsiz:** SilNet hesabı veya aboneliği yoktur. WARP'ın bireysel cihaz kaydı kullanıcı onayıyla resmî istemci tarafından yapılır; WARP+ satın alınmaz. SilNet telemetri toplamaz; Cloudflare kendi uygulama gizlilik politikasına tabidir.

> Her ISS, site, oyun ve anti-cheat sisteminde erişim veya sıfır ping etkisi garanti edilmez. WARP trafiği ve internet rotasını Cloudflare ağına taşır; anonimlik veya ülke seçimi sağlamaz. [Test kapsamı](docs/WARP-TESTS.md).

## İndir ve kullan

1. [Son sürümden](https://github.com/thetomentosa/SilNet/releases/latest) **SilNet-Setup-…-win-x64.exe** küçük kurulum dosyasını indirip kur. Kurulum mevcut kullanıcı içindir. Uyumlu .NET 10 x64 Desktop Runtime eksikse Microsoft'tan otomatik indirilir, SHA-256 özeti doğrulanır ve kurulur. Windows'un yönetici izni penceresini onaylamak gerekebilir; başka bir indirme sayfası açılmaz.
2. SilNet'i açıp **Bağlan**'a bas. Varsayılan WARP için sağlayıcı veya uygulama seçimi gerekmez.
3. İlk kullanımda Cloudflare koşullarını ve uygulama gizlilik politikasını inceleyip onayla. İstemci eksikse yaklaşık **69 MB** resmî WARP MSI paketi indirilir; sürüm, boyut, SHA-256 ve Windows yayıncı imzası doğrulanır. Windows yönetici izni gerekebilir. Kurulum yeniden başlatma isterse önce Windows'u yeniden başlat.
4. SilNet tüneli kurup Cloudflare HTTPS yanıtındaki gerçek WARP durumunu kontrol eder. Ardından seçili test sitelerinin HTTPS erişimi ayrıca ölçülür. Test hedefleri trafiğin tünellenmesi için bir sınırlama değildir.
5. Sonucu ana ekranda, ayrıntıları **Tanılama** bölümünde gör.
6. **Durdur**, SilNet'in açtığı WARP bağlantısını kapatıp değiştirdiği önceki tercihleri geri yükler. X düğmesi tepsiye küçültür; tamamen kapatmak için tepsi menüsünden **Çıkış** seçilir.

**Tam kurulum:** `SilNet-Setup-Full-…-win-x64.exe` .NET'i içerir ve temel uygulama internetsiz kurulabilir. WARP veya isteğe bağlı uygulama yönlendirme bileşenlerinin ilk hazırlanması her iki pakette de internet gerektirir. Küçük/tam paket aynı uygulamayı kurar; geçişte ayarlar korunur. Paylaşılan .NET ve Cloudflare istemcisi SilNet kaldırılırken korunur.

Taşınabilir ZIP de tam pakettir. Tamamını aynı klasöre çıkarıp `SilNet.exe` dosyasını aç. EXE’yi tek başına başka yere taşıma: `engines` klasörü de gereklidir. Son kullanıcıya Inno Setup veya SDK gerekmez. Hesap, abonelik ve ücretli hizmet yoktur.

Windows 10 2004 veya sonrası / Windows 11, **x64** gerektirir. ARM64 desteklenmez. İmzasız bir önizlemedir; Windows yayıncı/SmartScreen uyarısı gösterebilir. Güvenlik korumalarını otomatik kapatmaz.

## WARP bağlantısı ve alternatif yöntemler

WARP varsayılandır. Wi-Fi/Ethernet değişiminde resmî istemcinin yeniden bağlantı mekanizması kullanılır; SilNet ağ değişiminde erişimi tekrar doğrular. Durum 15 saniyede bir kontrol edilir; tünelden geçen HTTPS isteği bağlantıda ve en geç bir dakikalık aralıklarla doğrulanır. Başarısız tünel için başarı gösterilmez; bu akış sessizce doğrudan/DPI bağlantısına geçmez.

Önceden bağlı veya kurumsal WARP kaydı devralınmaz. Mevcut eski istemci sessizce değiştirilmez; resmî uygulamadan güncelleme istenir. Cloudflare'ın özel ağ ve yönlendirme istisnaları korunur. Remote Play'in internet üzerinden bağlantısı ve oyun trafiği de tünelden geçebilir; önceki sürümdeki uygulama bazlı doğrudan bağlantı davranışı WARP seçeneği için geçerli değildir.

**Ayarlar → Bağlantı yöntemi** üzerinden **Standart DPI yöntemleri** veya **Seçili uygulamalar** seçilebilir. Eski sağlayıcı, alan adı ve uygulama tercihleri korunur.

### Seçili uygulamalar yöntemi

**Ayarlar → Bağlantı yöntemi → Seçili uygulamalar → Uygulamaları seç**. Discord ve Roblox varsayılan seçilidir. İlk kullanımda ByeDPI/ProxiFyre bileşenleri resmî kaynaklardan doğrulanarak indirilir. İlk bileşen kurulumundan sonra Windows'u yeniden başlat. 0.7.x'te bu bileşenleri hazırlayıp yeniden başlatmış kullanıcıların yeniden kurması gerekmez.

- **Roblox Player / Studio:** sürümlü masaüstü kurulum klasörleri, tanınan Microsoft Store paket yolu ve kullanıcının kayıtlı Roblox başlatıcısı için kurallar vardır. Özel kurulum kullanıyorsan gerçek `.exe` dosyasını ekleyebilirsin. Player'ı veya Discord'u tepsiden kapatıp yeniden açmak mevcut bağlantıları yenileyebilir; SilNet devam eden oyun/görüşmeyi otomatik kapatmaz.
- **Diğer oyun / uygulama:** Uygulamaları seç → Oyun / uygulama ekle. En fazla 24 yerel `.exe` dosyası seçilebilir. Başlatıcı ile gerçek oyun farklı dosyalarsa gerekli olanları ayrı ayrı seç. Yalnızca seçilen süreçler yönlendirilir; başlattıkları çocuk süreçler kuralı miras almaz. Remote Play bu listeye eklenemez ve doğrudan kalır.
- **Şifreli DNS:** seçilen Discord/Roblox alan adları ve eklediğin özel alan adları yerel proxy içinde Google/Cloudflare DoH ile çözümlenir. Windows DNS/proxy ayarları korunur. TLS çözülmez ve sertifika doğrulaması kapatılmaz. ECH, alan adı içermeyen bağlantılar veya DNS'in hiç bağlantı denemesi üretememesi sınırlama oluşturabilir.
- **TCP kapsamı:** giriş, güncelleme ve HTTPS hedeflenir. UDP, yerel ağ, seçilmemiş oyunlar ve Remote Play doğrudan gider. UDP/IP engelleri, oyun içi erişim veya Discord ses bağlantısı için çözüm garantisi yoktur. Seçili uygulama giriş/güncelleme testleri gerçek oyun oturumu testi değildir; sıfır ping etkisi garanti edilmez.
- Bu mod WinDivert motorunu başlatmaz. Başka DPI araçlarını önce kendin kapat. Standart moddan dönüşte yeniden başlatma gerekebilir. SilNet başka programları, ortak servisleri veya sürücüleri silmez/durdurmaz.
- Tarayıcıdaki Roblox sitesi ayrı bir uygulamadır. Tarayıcı otomatik seçilmez; gerçek tarayıcı `.exe` dosyasını eklemek o tarayıcının bütün TCP bağlantılarını yönlendirir. Seçimi değiştirmek için önce Durdur'a bas.
- Küçük/tam kurulumun ikisinde de isteğe bağlı bileşenlerin ilk hazırlanması internet gerektirir. Windows Packet Filter ve VC++ paylaşılan sistem bileşenleridir; SilNet kaldırılırken özel uyumluluk dosyaları temizlenir, ortak bileşenler korunur.

Geçici Windows CI makinesinde gerçek filtreyle Discord, Roblox ve seçilmiş/normal oyun süreçlerinin ayrımı, uygulama içi DNS, kurulum ve kaldırma denetlenir. Her ISS'de, oyunda, anti-cheat sisteminde veya gerçek PS5 oturumunda uyumluluk garantisi verilmez.

## Standart DPI: sağlayıcılar ve bağlantı hafızası

Türk Telekom, Superonline, TurkNet, Vodafone Net, Kablonet, Millenicom, Netspeed, Comnet ve üç büyük mobil sağlayıcı için deneme sıraları bulunur. Bunlar sağlayıcıların onayladığı veya bütün hatlarda doğrulanmış profiller değildir. Aynı sağlayıcıda bile bölge, modem, altyapı ve rota sonucu değiştirebilir.

- Türkiye önayarları SplitWire-Turkey’in MIT lisanslı `presets2.txt` dosyasındaki yöntemlerden uyarlanmıştır.
- TurkNet ve alternatif sağlayıcılardaki sıralar genel yöntem önerileridir; o ağda test edilerek doğrulanır.
- Ağ kimliği Windows yönlendirme tablosunun seçtiği adaptör, ağ profili, ağ geçidi, adresler ve DNS bilgilerinden yerel olarak hash’lenir. Windows ağ profili kullanılamazsa adaptör/rota bilgilerine geri dönülür. Bu bilgi bir sunucuya gönderilmez.
- Son başarılı yöntem önce denenir; ağ değişirse önceki test yeni ağa uygulanmaz.
- “Uygun yöntemi otomatik bul” kapatılarak elle yöntem seçilebilir.

Otomatik seçim tam blockcheck değildir. **Her seçili uygulamadan bir web hedefi** ve tüm özel alan adları önce test edilir. Aynı anda en fazla dört istek çalışır. Profil denemeleri erişilemeyen hedeflere odaklanır; uygun aday, daha önce çalışan hedefleri bozmadığından emin olmak için tam hedef listesinde tekrar doğrulanır. Otomatik aramanın test bütçesi 90 saniyedir (Windows izin beklemesi ve motorun kapanışı hariç); büyük özel listelerde süre dolarsa eksik tarama başarı sayılmaz. Bağlantı testi ekranı bütün seçili hedefleri ayrıca sınayabilir.

HTTP 403/429/5xx yanıtı, sunucuya HTTPS üzerinden ulaşıldığını fakat uygulama erişiminin doğrulanmadığını ayrı gösterir. Bu yanıtlar tek başına DPI bağlantı hatası sayılarak gereksiz profil denemesi başlatmaz. Siteye ulaşmak; giriş, sesli görüşme veya oyun trafiğinin çalıştığını kanıtlamaz.

### Ağ değişiminde yeniden doğrulama

SilNet açıkken Wi-Fi/Ethernet, Windows ağ profili ve rota değişimleri izlenir. Bildirimler iki saniye birleştirilir; rota bilgisi ayrıca on saniyede bir kontrol edilir. Kullanıcı daha önce Bağlan dediyse yeni ağ hazır olduğunda erişim tekrar sınanır. Ağ yoksa beklenir; kullanıcı İptal/Durdur dediyse kendiliğinden tekrar bağlantı kurulmaz. Arayüzü açmak tek başına motoru başlatmaz.

Aynı ağ ve hedeflerde profil geçişi yalnız bağlantı motorunu değiştirir; DNS katmanı, HTTPS çözümleyici bağlantıları ve Windows DNS önbelleği korunur. Ağ/alan adı değişiminde veya tam durdurmada DNS oturumu temizlenir. Aynı anda gelen aynı DNS soruları tek DoH isteğinde birleştirilir; tamamlanan veya başarısız yanıtlar yapay 30 saniyelik önbellekte tutulmaz.

## Güvenlik ve gizlilik

- Normal arayüz ve ayrı yönetici yardımcısı; kullanıcı SID’sine özel pipe ACL’i ve her iki yönde süreç kimliği doğrulaması.
- UAC sonrası farklı yetki düzeylerinin iletişimini kesen eski `CurrentUserOnly` yaklaşımı kaldırıldı.
- İlk komuttan önce protokol el sıkışması; komutlara özel yanıt kimliği; hata ve yeniden bağlanma yönetimi.
- Motor ve Lua dosyalarında uygulamaya gömülü SHA-256 doğrulaması.
- SilNet’in motoru Windows Job Object ile yönetilir; yardımcı kapanınca kendi motoru durur.
- Başka DPI yazılımlarını, ortak sürücü hizmetlerini veya antivirüs programlarını silmez.
- Standart mod DNS, güvenlik duvarı, kalıcı servis ve otomatik başlangıç ayarlarını değiştirmez. Uyumluluk modu kendi motor dosyası ve oturum TCP portlarıyla sınırlı bir güvenlik duvarı izni ekler; Durdur/Çıkış sırasında kaldırır. Ani kapanışta kalan kendi izni sonraki motor başlangıcında veya kaldırma sırasında temizlenir. Motor açıldığında Windows WinDivert sürücüsünü yükleyebilir.
- SilNet telemetri veya hesap sistemi kullanmaz. Açılışta etkinse GitHub sürüm bilgisi istenir; bağlantı testleri seçili yöntem üzerinden test sitelerine ulaşır. WARP bağlantısının cihaz kaydı, DNS ve trafik işlemesi [Cloudflare uygulama gizlilik politikasına](https://www.cloudflare.com/application/privacypolicy/) tabidir.

Ayarlar `%LOCALAPPDATA%\SilNet\settings.json`, günlükler `%LOCALAPPDATA%\SilNet\logs` altındadır. Günlüklerde alan adları bulunabilir; paylaşmadan önce incele. Motor ve arayüz aynı Windows kullanıcı hesabıyla çalışmalıdır. Farklı bir yönetici hesabının kimlik bilgileriyle UAC kullanımı desteklenmez.

## Güncellemeler

SilNet açılışta, dört saatte bir ve elle istendiğinde yalnızca **thetomentosa/SilNet** deposunun son kararlı yayınını kontrol eder. Yeni sürüm için düğme, uygulama içi bilgi ve sürüm başına bir Windows tepsi bildirimi gösterir. Bildirime tıklamak güncelleme ekranını açar; Windows bildirim ayarları bildirimin görünmesini etkileyebilir.

**Güncelle → İndir ve güncelle**: mevcut paket türüne uygun kurulum indirilir. Beklenen boyut ve GitHub yayınındaki SHA-256 özeti doğrulanır; yalnızca resmî depo bağlantısı ve izin verilen GitHub HTTPS dağıtım sunucuları kabul edilir. Doğrulanan kurulum SilNet'in kapanmasını bekler, aynı klasöre günceller ve uygulamayı yeniden açar. Yerel ayarlar korunur. İndirme hatası/iptalinde mevcut uygulama çalışmaya devam eder; yarım dosya çalıştırılmaz. Bilgisayar otomatik yeniden başlatılmaz.

Taşınabilir kopyada güncelleme ekranı normal kuruluma geçileceğini açıklar ve onay ister. Yeni sürüm standart kullanıcı kurulumuna geçer; önceki taşınabilir klasör korunur. Güncellenen sürüm kısayoldan açılır.

Bu özellik **0.5.0 ve sonrasında** bulunur. Önceki sürümler yalnızca yayın sayfasını açabildiğinden 0.5.0'a ilk geçiş kurulum paketiyle yapılmalıdır. Güncelleme kontrolü Ayarlar'dan kapatılabilir. İndirilen paketler ve kurulum günlüğü `%LOCALAPPDATA%\SilNet\updates` altındadır. SHA-256 doğrulaması dosya bütünlüğünü denetler; yayın kaynağı GitHub hesabı ve HTTPS güvenine dayanır.

## Kapsam

WARP, resmî istemcinin varsayılan istisnaları dışında cihazın TCP/UDP internet trafiğini tüneller. Standart DPI motoru HTTPS/TCP 443'ü, isteğe bağlı QUIC desteği UDP 443'ü hedefler. Seçili uygulamalar yöntemi yalnızca seçilmiş süreçlerin TCP bağlantılarını işler. HTTPS test süresi oyun veya Discord ses pingi değildir. Siteye HTTPS erişimi; hesap girişini, oyun içi oturumu, sesli görüşmeyi veya her ISS'de erişimi kanıtlamaz. Konsollara ağ paylaşımı ve her oyunun anti-cheat uyumu test edilmemiştir.

## Kaynaktan derle

Gereksinimler: Windows x64, .NET SDK **10**, Python 3. Kurulum EXE’si için ücretsiz/açık kaynak proje kullanımına uygun Inno Setup 6.3+ veya 7 gerekir. Geliştirme araçları son kullanıcı için gerekli değildir.

```powershell
python prepare_engine.py
dotnet build SilNet.csproj -c Release
./scripts/build.ps1 -Iscc 'C:\Program Files\Inno Setup 7\ISCC.exe'
# Yalnızca taşınabilir paket:
./scripts/build.ps1 -SkipInstaller
```

Motor EXE/DLL dosyaları Git deposuna eklenmez; sabit upstream snapshot’tan indirilir ve `engine-integrity.json` ile doğrulanır. WinDivert, geliştiricisinin resmî 2.2.2-A paketinden alınır. `licenses/sources` içindeki kaynak arşivlerini dağıtımlarda koru.

```powershell
./artifacts/portable/SilNet.exe --self-test "$PWD/test-results.json"
# Windows yönetici izni ister, gerçek motoru açıp kapatır:
./artifacts/portable/SilNet.exe --elevated-test "$PWD/elevated-results.json"
./artifacts/portable/SilNet.exe --preview "$PWD/preview.png"
```

Self-test alan adı doğrulamasını, değiştirilmiş motor dosyasını reddetmeyi, gerçek Windows alt süreç temizliğini, ayrı yardımcı süreçle pipe bağlantısını, yeniden bağlantıyı ve sürüm adresi doğrulamasını sınar. Elevated-test profilleri gerçek motorun `--dry-run` seçeneğiyle sınar, motoru başlatıp durdurur ve Discord/Roblox HTTPS kontrollerini raporlar; DNS ayarını değiştirmez.

## GitHub yayını

`main` değişiklikleri Windows CI’da derlenir ve test edilir. `vX.Y.Z` etiketi gönderilince workflow küçük kurulum, tam kurulum, tam taşınabilir ZIP ve SHA-256 listesiyle GitHub Release oluşturur. İki paketin kurulu uygulama testleri, küçük → tam → küçük geçişi ve kaldırma CI makinesinde kontrol edilir. Sürüm notları `RELEASE_NOTES.md` dosyasından alınır. Runtime URL'si ve SHA-256 özeti `installer/dotnet-runtime.json` dosyasında sabittir. Yenilenirken Microsoft'un resmi release metadata SHA-512 özeti de doğrulanmalıdır.

```powershell
# SilNet.csproj Version ve RELEASE_NOTES.md güncellendikten sonra:
git add .
git commit -m "Release X.Y.Z"
git tag vX.Y.Z
git push origin main --tags
```

MIT lisansı yalnızca özgün SilNet koduna uygulanır. Üçüncü taraf bileşenlerin lisansları ve kaynakları `licenses` klasöründedir. Kalpli S logosu ImageGen ile üretilmiştir; son tasarım mavi gradyandır.

İsteğe bağlı uyumluluk bileşenleri ayrı süreçlerdir: [ByeDPI v0.17.3 kaynak kodu (MIT)](https://github.com/hufrea/byedpi/tree/v0.17.3), [ProxiFyre v2.11.0 kaynak kodu (AGPL-3.0)](https://github.com/wiresock/proxifyre/tree/v2.11.0) ve [Windows Packet Filter v3.6.2 kaynak kodu](https://github.com/wiresock/ndisapi/tree/v3.6.2). ByeDPI ve ProxiFyre lisans metinleri `licenses` klasöründedir. Microsoft VC++ kendi Microsoft lisansına tabidir. Bileşenler değiştirilmeden resmi yayınlardan indirilir; SilNet bunların lisansını MIT olarak yeniden tanımlamaz.

## Kaldırma

Windows Yüklü uygulamalar veya SilNet Ayarlar bölümündeki kaldırıcı kullanılabilir. Kaldırıcı kişisel ayar ve günlükleri temizlemeyi ayrıca sorar; sessiz kaldırma bunları korur. Taşınabilir sürümde önce tepsi menüsünden çıkıp klasörü kaldır. Yarım kalmış SilNet WARP oturumu varsa kaldırma öncesinde kurtarılır. Resmî Cloudflare istemcisi, ortak .NET ve sürücüler korunur; Cloudflare WARP istenirse Windows Yüklü uygulamalar'dan ayrıca kaldırılabilir.

## Sık sorulan sorular

### SilNet VPN mi?

WARP seçeneği resmî Cloudflare istemcisiyle tünel kurar ve trafiği Cloudflare ağına taşır. SilNet kendi VPN sunucularını işletmez. Standart DPI ve seçili uygulama yöntemleri yerel bağlantı araçlarıdır. WARP anonimlik veya ülke seçimi sağlamaz.

### Discord veya Roblox her sağlayıcıda çalışır mı?

Her bağlantı için garanti verilmez. SilNet seçili hedeflere HTTPS erişimini kontrol eder; bu sonuç Discord ses bağlantısını veya oyun içi trafiği doğrulamaz.

### Küçük kurulum ile tam kurulum arasında ne fark var?

Uygulamanın özellikleri aynıdır. Küçük kurulum .NET 10 Desktop Runtime eksikse otomatik indirip kurar. Tam kurulum çalışma zamanını içerir. Her iki seçenek de ücretsizdir.

### Pingimi düşürür mü?

Ping düşürme veya sıfır gecikme etkisi garantisi yoktur. Uygulamadaki HTTPS yanıt süresi oyun ya da Discord ses pingi ölçümü değildir.

## English overview

SilNet is a free, open-source Windows connection manager with a Turkish interface. Its default WARP option downloads and controls the unmodified official Cloudflare consumer client, verifies tunnel connectivity, and restores owned preferences on stop. TCP and UDP are tunneled subject to Cloudflare's exclusions. Legacy DPI and selected-application routing remain available. No universal ISP, game, or latency guarantee is made. Windows 10/11 x64; [GitHub Releases](https://github.com/thetomentosa/SilNet/releases/latest).
