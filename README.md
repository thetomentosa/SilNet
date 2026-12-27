<p align="center"><img src="Assets/SilNet.png" width="96" alt="SilNet kalpli S logosu"></p>
<h1 align="center">SilNet · Windows için ücretsiz DPI bağlantı yardımcısı</h1>
<p align="center">Türkiye internet sağlayıcılarına göre profiller · Discord ve Roblox için hedef seçimi · Türkçe glassmorphism arayüz</p>
<p align="center"><a href="https://github.com/thetomentosa/SilNet/releases/latest">Windows için indir</a> · <a href="https://github.com/thetomentosa/SilNet/issues">Sorun bildir</a></p>

**SilNet**, Windows 10 ve Windows 11 için geliştirilen ücretsiz, açık kaynaklı bir **DPI bypass / bağlantı yardımcısıdır**. Zapret2 ve WinDivert motorunu Türkçe bir masaüstü arayüzünden yönetir. Türkiye'deki internet sağlayıcılarına göre yöntem sıraları, Discord ve Roblox dahil 14 hizmet için hedef seçimi ve geçici şifreli DNS desteği sunar.

**Bağlan** düğmesine bas; sağlayıcını bilmiyorsan otomatik seçim açık kalabilir. SilNet önce doğrudan erişimi, sonra şifreli DNS'i ve gerekirse Zapret2 profillerini dener. Doğrulanan son profili bu ağ için cihazında hatırlar.

**0.9.0 harici bağlantı uygulaması gerektirmez:** WARP, ByeDPI ve ProxiFyre indirme/kurulum akışları kaldırıldı. Zapret2 pakete dahildir. DNS yeterliyse Zapret2 alt süreci başlatılmaz; DNS katmanı yine WinDivert kullanır. Eski sürümde yüklediğin Cloudflare veya paylaşılan sürücüler otomatik kaldırılmaz. Yeni sürümü denerken eski SilNet'i tamamen kapat ve varsa resmî WARP uygulamasından bağlantıyı kes.

![SilNet Windows masaüstü uygulaması: mavi glassmorphism arayüz, Türkiye ISS seçimi ve bağlantı düğmesi](docs/preview.png)

### Neler sunar?

- **Sade Windows arayüzü:** mavi cam katmanlar, dar pencerelerde uyarlanan düzen ve azaltılmış hareket tercihine uyan geçişler.
- **Türkiye ISS profilleri:** Türk Telekom, Superonline, TurkNet, Vodafone Net, Kablonet ve diğer sağlayıcılar için başlangıç sıraları.
- **14 hizmet seçimi:** Discord, Roblox, Wattpad, YouTube, Instagram ve diğer hedefler; ayrıca özel alan adı ekleme.
- **İsteğe bağlı şifreli DNS:** seçili alan adlarının sorguları için geçici DoH desteği.
- **Kolay kurulum:** küçük kurulum eksik .NET'i otomatik hazırlar; tam paket internetsiz kurulur.
- **GitHub güncelleme bildirimi:** yeni sürüm bildirimi; Güncelle düğmesiyle uygun paketi indirme, SHA-256 doğrulaması ve ayarları koruyarak kurulum.
- **Ücretsiz ve hesapsız:** abonelik veya telemetri yok; kullanıcı ayarları yerel tutulur.

> Bütün internet sağlayıcılarında çalışma veya engel aşımı garantisi yoktur. VPN değildir; IP adresini gizlemez.

## İndir ve kullan

1. [Son sürümden](https://github.com/thetomentosa/SilNet/releases/latest) **SilNet-Setup-…-win-x64.exe** küçük kurulum dosyasını indirip kur. Kurulum mevcut kullanıcı içindir. Uyumlu .NET 10 x64 Desktop Runtime eksikse Microsoft'tan otomatik indirilir, SHA-256 özeti doğrulanır ve kurulur. Windows'un yönetici izni penceresini onaylamak gerekebilir; başka bir indirme sayfası açılmaz.
2. SilNet’i aç, internet sağlayıcını seç. Bilmiyorsan **Otomatik / bilmiyorum** seçili kalabilir.
3. İlk kurulum adımlarında sağlayıcını ve 14 uygulama arasından hedeflerini seç. Özel alan adları Uygulamalar bölümünden eklenebilir.
4. **Bağlan** düğmesine bas. Windows’un motor için gösterdiği yönetici iznini onayla.
5. Sonucu ana ekranda, ayrıntıları **Tanılama** bölümünde gör.
6. **Durdur** bağlantıyı keser. **X** ve **Çıkış** bağlantıyı kesip SilNet’i kapatır. Arka planda çalışması için pencereyi küçült.

SilNet, DNS oturumu ve Zapret2 kapandıktan sonra kendi klasöründen yüklenen WinDivert sürücüsünü durdurur. Başka bir uygulamanın açık oturumu varsa veya kullanım durumu doğrulanamazsa sürücüyü açık bırakır ve nedeni günlüğe yazar. Profil geçişlerinde bu işlem yapılmaz.

**Tam kurulum:** `SilNet-Setup-Full-…-win-x64.exe` .NET çalışma zamanını içerir ve kurulum için internet gerektirmez. Küçük ve tam paket aynı uygulamayı kurar; aralarında geçişte ayarlar korunur. İndirme başarısızsa küçük paket kuruluma başlamadan hata gösterir. Kaldırma paylaşılan .NET'i kaldırmaz.

Taşınabilir ZIP de tam pakettir. Tamamını aynı klasöre çıkarıp `SilNet.exe` dosyasını aç. EXE’yi tek başına başka yere taşıma: `engines` klasörü de gereklidir. Son kullanıcıya Inno Setup veya SDK gerekmez. Hesap, abonelik ve ücretli hizmet yoktur.

Windows 10 2004 veya sonrası / Windows 11, **x64** gerektirir. ARM64 desteklenmez. İmzasız bir önizlemedir; Windows yayıncı/SmartScreen uyarısı gösterebilir. Güvenlik korumalarını otomatik kapatmaz.

## Sağlayıcılar ve bağlantı hafızası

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
- DNS, güvenlik duvarı, kalıcı servis ve otomatik başlangıç ayarlarını değiştirmez. Motor açıldığında Windows WinDivert sürücüsünü yükleyebilir.
- Telemetri veya hesap sistemi yoktur. Açılışta etkinse GitHub sürüm bilgisi istenir; bağlantı testleri seçili sitelerle doğrudan iletişim kurar.

Ayarlar `%LOCALAPPDATA%\SilNet\settings.json`, günlükler `%LOCALAPPDATA%\SilNet\logs` altındadır. Günlüklerde alan adları bulunabilir; paylaşmadan önce incele. Motor ve arayüz aynı Windows kullanıcı hesabıyla çalışmalıdır. Farklı bir yönetici hesabının kimlik bilgileriyle UAC kullanımı desteklenmez.

## Güncellemeler

SilNet açılışta, dört saatte bir ve elle istendiğinde yalnızca **thetomentosa/SilNet** deposunun son kararlı yayınını kontrol eder. Yeni sürüm için düğme, uygulama içi bilgi ve sürüm başına bir Windows tepsi bildirimi gösterir. Bildirime tıklamak güncelleme ekranını açar; Windows bildirim ayarları bildirimin görünmesini etkileyebilir.

**Güncelle → İndir ve güncelle**: mevcut paket türüne uygun kurulum indirilir. Beklenen boyut ve GitHub yayınındaki SHA-256 özeti doğrulanır; yalnızca resmî depo bağlantısı ve izin verilen GitHub HTTPS dağıtım sunucuları kabul edilir. Doğrulanan kurulum SilNet'in kapanmasını bekler, aynı klasöre günceller ve uygulamayı yeniden açar. Yerel ayarlar korunur. İndirme hatası/iptalinde mevcut uygulama çalışmaya devam eder; yarım dosya çalıştırılmaz. Bilgisayar otomatik yeniden başlatılmaz.

Taşınabilir kopyada güncelleme ekranı normal kuruluma geçileceğini açıklar ve onay ister. Yeni sürüm standart kullanıcı kurulumuna geçer; önceki taşınabilir klasör korunur. Güncellenen sürüm kısayoldan açılır.

Bu özellik **0.5.0 ve sonrasında** bulunur. Önceki sürümler yalnızca yayın sayfasını açabildiğinden 0.5.0'a ilk geçiş kurulum paketiyle yapılmalıdır. Güncelleme kontrolü Ayarlar'dan kapatılabilir. İndirilen paketler ve kurulum günlüğü `%LOCALAPPDATA%\SilNet\updates` altındadır. SHA-256 doğrulaması dosya bütünlüğünü denetler; yayın kaynağı GitHub hesabı ve HTTPS güvenine dayanır.

## Kapsam

Varsayılan motor kapsamı HTTPS (TCP 443) ile sınırlıdır. QUIC (UDP 443) desteği Ayarlar bölümünden isteğe bağlı açılır ve varsayılan kapalıdır. HTTPS test süresi DNS, bağlantı ve HTTP yanıtını kapsar; Discord ses gecikmesi veya oyun pingi değildir. Sıfır gecikme etkisi garanti edilmez. Discord sesli görüşmesi/STUN, konsollara ağ paylaşımı ve uygulama bazlı VPN tünellemesi bu sürümde yoktur. Siteye HTTPS erişimi; hesap girişini, bütün uygulama işlevlerini veya sesli görüşmeyi kanıtlamaz.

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

## Kaldırma

Windows Yüklü uygulamalar veya SilNet Ayarlar bölümündeki kaldırıcı kullanılabilir. Kaldırıcı kişisel ayar ve günlükleri temizlemeyi ayrıca sorar; sessiz kaldırma bunları korur. Taşınabilir sürümde önce tepsi menüsünden çıkıp klasörü kaldır. SilNet başka programların ortak sürücülerini kaldırmaz.

## Sık sorulan sorular

### SilNet VPN mi?

Hayır. Trafiği bir VPN sunucusuna tünellemez ve IP adresini gizlemez. Yerel Zapret2 / WinDivert motorunu yönetir.

### Discord veya Roblox her sağlayıcıda çalışır mı?

Her bağlantı için garanti verilmez. SilNet seçili hedeflere HTTPS erişimini kontrol eder; bu sonuç Discord ses bağlantısını veya oyun içi trafiği doğrulamaz.

### Küçük kurulum ile tam kurulum arasında ne fark var?

Uygulamanın özellikleri aynıdır. Küçük kurulum .NET 10 Desktop Runtime eksikse otomatik indirip kurar. Tam kurulum çalışma zamanını içerir. Her iki seçenek de ücretsizdir.

### Pingimi düşürür mü?

Ping düşürme veya sıfır gecikme etkisi garantisi yoktur. Uygulamadaki HTTPS yanıt süresi oyun ya da Discord ses pingi ölçümü değildir.

## English overview

SilNet is a free, open-source Windows DPI bypass connection utility with a Turkish desktop interface. It manages Zapret2 and WinDivert, provides ISP-oriented profile ordering for Turkey, selected-domain encrypted DNS, Discord and Roblox target selection, and GitHub release notifications. It is not a VPN and does not hide your IP address. Windows 10/11 x64; small and offline full installers are available in [GitHub Releases](https://github.com/thetomentosa/SilNet/releases/latest).
