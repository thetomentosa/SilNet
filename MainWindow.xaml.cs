using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Forms = System.Windows.Forms;
using Drawing = System.Drawing;

namespace SilNet;
public partial class MainWindow : Window
{
    private readonly Settings settings = Settings.Load();
    private readonly EngineClient engine = new();
    private readonly bool preview;
    private CancellationTokenSource? cancellation;
    private ReleaseInfo? release;
    private bool busy, closing, allowClose, initialized, directAccess, checkingUpdate;
    private bool exitRequested, trayTipShown;
    private bool updating;
    private bool preparingCompatibility;
    private bool checkingWarp;
    private bool AppMode => !settings.UseWarp && settings.CompatibilityMode;
    private System.Windows.Threading.DispatcherTimer? warpTimer;
    private bool transportOnly, connectionWanted, networkPending, networkSettled = true;
    private long networkGeneration;
    private string lastNetwork = "";
    private NetworkMonitor? networkMonitor;
    private System.Windows.Threading.DispatcherTimer? updateTimer;
    private Forms.NotifyIcon? tray;
    private Forms.ToolStripMenuItem? trayConnect;
    private static readonly Dictionary<string, string[]> ServiceHosts = new()
    {
        ["discord"] = ["discord.com", "discord.gg", "discordapp.com", "discordapp.net", "discord.media"],
        ["roblox"] = ["roblox.com", "rbxcdn.com"],
        ["wattpad"] = ["wattpad.com", "wattpad.net"]
    };
    public MainWindow(bool previewMode = false)
    {
        preview = previewMode; InitializeComponent();
        if (!preview) { MinHeight = Math.Min(MinHeight, SystemParameters.WorkArea.Height - 40); Height = Math.Min(Height, SystemParameters.WorkArea.Height - 30); MinWidth = Math.Min(MinWidth, SystemParameters.WorkArea.Width - 40); Width = Math.Min(Width, SystemParameters.WorkArea.Width - 30); }
        ProviderPicker.ItemsSource = Provider.All; ProviderPicker.SelectedItem = Provider.Find(settings.ProviderId);
        ProfilePicker.ItemsSource = Profile.All; ProfilePicker.SelectedItem = Profile.Find(settings.ProfileId);
        ProfileDetail.Text = Profile.Find(settings.ProfileId).Detail;
        ProviderDetail.Text = Provider.Find(settings.ProviderId).Category;
        AutomaticCheck.IsChecked = settings.Automatic; AutoUpdatesCheck.IsChecked = settings.AutoUpdates;
        ConnectionModePicker.ItemsSource = ConnectionMethod.All; ConnectionModePicker.SelectedValue = settings.UseWarp ? "warp" : settings.CompatibilityMode ? "apps" : "standard";
        CompatibilityCheck.IsChecked = settings.CompatibilityMode; SecureDnsCheck.IsChecked = settings.SecureDns; QuicCheck.IsChecked = settings.UseQuic;
        HostsEditor.Text = string.Join(Environment.NewLine, settings.Hosts);
        SetServiceChips(); VersionText.Text = "SilNet " + Updates.CurrentVersion + " · Windows x64";
        NetworkLabel.Text = LocalNetwork.Label;
        engine.Log += text => Dispatcher.BeginInvoke(() => AddLog(text));
        engine.Disconnected += () => Dispatcher.BeginInvoke(UpdateState);
        initialized = true; RefreshMemory(); UpdateState();
        if (settings.UseWarp) Notice.Text = "Hazır. Bağlan düğmesiyle WARP bağlantısını hazırlayabilirsin.";
        SizeChanged += (_, _) => UpdateResponsiveLayout();
        Loaded += (_, _) => UpdateResponsiveLayout();
        AddLog("SilNet hazır. DNS ve güvenlik duvarı ayarları değiştirilmedi.");
    }
    private async void Window_Loaded(object sender, RoutedEventArgs e)
    {
        if (!preview)
        {
            SetupTray();
            lastNetwork = LocalNetwork.Capture().Fingerprint;
            networkMonitor = new NetworkMonitor(Dispatcher);
            networkMonitor.Changing += NetworkChanging;
            networkMonitor.Settled += async snapshot =>
            {
                if (settings.UseWarp) { lastNetwork = snapshot.Fingerprint; UpdateState(); await RefreshWarpStatusAsync(true); return; }
                bool changed = snapshot.Fingerprint != lastNetwork;
                if (changed) { networkGeneration++; cancellation?.Cancel(); }
                lastNetwork = snapshot.Fingerprint; networkSettled = true;
                if (changed) { networkPending = true; directAccess = transportOnly = false; }
                UpdateState(); RefreshMemory(); QueueNetworkValidation();
            };
            var powerScale = new ScaleTransform(1, 1); ConnectButton.RenderTransform = powerScale; ConnectButton.RenderTransformOrigin = new Point(0.5, 0.5);
            void ScalePower(double value)
            {
                if (!SystemParameters.ClientAreaAnimation) return;
                powerScale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(value, TimeSpan.FromMilliseconds(130)));
                powerScale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(value, TimeSpan.FromMilliseconds(130)));
            }
            ConnectButton.MouseEnter += (_, _) => ScalePower(1.035); ConnectButton.MouseLeave += (_, _) => ScalePower(1);
            if (SystemParameters.ClientAreaAnimation)
            {
                Shell.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(260)));
                var slide = new TranslateTransform(0, 9); Shell.RenderTransform = slide;
                slide.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(9, 0, TimeSpan.FromMilliseconds(260)) { EasingFunction = new QuadraticEase() });
            }
            if (!settings.OnboardingComplete && !settings.UseWarp) RunSetup();
            warpTimer = new() { Interval = TimeSpan.FromSeconds(15) };
            warpTimer.Tick += async (_, _) => await RefreshWarpStatusAsync(false);
            warpTimer.Start();
        }
        if (!preview)
        {
            updateTimer = new() { Interval = TimeSpan.FromHours(4) };
            updateTimer.Tick += async (_, _) => { if (!closing && !updating && settings.AutoUpdates) await CheckUpdates(false); };
            updateTimer.Start();
        }
        if (!preview && settings.AutoUpdates) { await Task.Delay(1500); if (!closing && settings.AutoUpdates) await CheckUpdates(false); }
    }
    private void AddLog(string text)
    {
        AppLog.Write("UI", text); LogBox.AppendText($"{DateTime.Now:HH:mm:ss}  {text}\n");
        if (LogBox.Text.Length > 50000) LogBox.Text = LogBox.Text[^35000..];
        LogBox.ScrollToEnd();
    }
    private async Task RefreshWarpStatusAsync(bool force)
    {
        if (!settings.UseWarp || !engine.Running || busy || updating || checkingWarp || closing) return;
        checkingWarp = true;
        try { await engine.RefreshWarpAsync(force); UpdateState(); }
        catch (Exception ex) { Say("WARP durumu doğrulanamadı: " + ex.Message, true); }
        finally { checkingWarp = false; }
    }
    private void Say(string text, bool error = false)
    {
        string display = text.Length > 350 ? text[..350] + "… Ayrıntılar Tanılama’da." : text;
        Notice.Text = display; Notice.Foreground = new SolidColorBrush(error ? Color.FromRgb(172, 64, 80) : Color.FromRgb(99, 122, 157));
        if (error) { FeedbackBanner.Visibility = Visibility.Visible; FeedbackText.Text = display; }
        AddLog(text);
    }
    private void UpdateState()
    {
        bool active = engine.Running;
        HomeScopeHint.Text = settings.UseWarp ? "WARP anonimlik veya ülke seçimi sağlamaz. HTTPS süresi oyun pingi değildir." : AppMode ? "Seçili uygulamaların TCP bağlantıları yönlendirilir. UDP ve diğer uygulamalar doğrudan kalır." : "IP adresini gizlemez. HTTPS testi ses gecikmesini ölçmez. QUIC isteğe bağlıdır.";
        ConnectionModePicker.IsEnabled = !busy && !active && !preparingCompatibility;
        WarpSettingsCard.Visibility = settings.UseWarp ? Visibility.Visible : Visibility.Collapsed;
        CompatibilityCard.Visibility = AppMode ? Visibility.Visible : Visibility.Collapsed;
        NativeOptionsPanel.Visibility = SetupWizardButton.Visibility = settings.UseWarp ? Visibility.Collapsed : Visibility.Visible;
        ModeStatus.Text = AppMode ? settings.Compatibility.Label + " · uyumluluk" : "Standart bağlantı modu";
        MoreAppsButton.Content = settings.CompatibilityMode ? "Oyun / uygulama seç  →" : "Tüm uygulamalar (14)  →";
        TargetAppsButton.Content = settings.CompatibilityMode ? "Uyumluluk uygulamalarını seç  →" : "14 uygulamadan seç  →";
        CompatibilityStatus.Text = CompatibilityComponents.Ready ? (CompatibilityComponents.RestartPending ? "Bileşenler kuruldu · Windows yeniden başlatılmalı" : "Bileşenler hazır") : "İlk kullanımda doğrulanmış bileşenler otomatik indirilip kurulur.";
        CompatibilityCheck.IsEnabled = !busy && !active;

        StateLabel.Text = busy ? "BAĞLANTI KONTROL EDİLİYOR" : active ? "SILNET ETKİN" : directAccess ? "ERİŞİM AÇIK" : transportOnly ? "SUNUCU YANITI ALINDI" : "BAĞLANTI KAPALI";
        StateChip.Background = new SolidColorBrush(active || directAccess ? Color.FromRgb(232, 246, 244) : Color.FromRgb(238, 242, 248));
        StateDot.Fill = new SolidColorBrush(active || directAccess ? Color.FromRgb(38, 150, 136) : Color.FromRgb(145, 160, 183));
        HeroTitle.Text = busy ? "Senin için deneniyor…" : active ? "SilNet şimdi etkin." : directAccess ? "Zaten erişebiliyorsun." : "Bir dokunuşla başla.";
        HeroDescription.Text = active ? "Bağlantı yöntemin çalışıyor.\nSite erişimini ayrıca kontrol edebilirsin." : directAccess ? "Test edilen siteler motorsuz açılıyor.\nBağlantına müdahale etmeye gerek yok." : "Sağlayıcını seç. SilNet uygun yöntemi\nbu bağlantıda deneyerek bulsun.";
        if (!busy && !active && transportOnly) { HeroTitle.Text = "Sunucuya ulaşılıyor."; HeroDescription.Text = "Uygulama erişimi henüz doğrulanmadı.\nHTTP yanıtlarını bağlantı testinde incele."; }
        ConnectButton.Content = busy ? "Bekle…" : active ? "Durdur" : directAccess ? "Yeniden dene" : "Bağlan";
        ConnectionHint.Text = active ? Profile.Find(settings.ProfileId).Name + " · Tepside çalışmaya devam eder." : "Başlatırken Windows izin ister.";
        MotorStatus.Text = active ? "Çalışıyor · " + Profile.Find(settings.ProfileId).Name : "Kapalı";
        DnsStatus.Text = active && settings.SecureDns ? "Seçili sitelerde şifreli DNS" : "Kalıcı DNS ayarın korunur";
        ConnectButton.IsEnabled = VerifyButton.IsEnabled = DiagTestButton.IsEnabled = !busy && !preparingCompatibility;
        ProviderPicker.IsEnabled = AutomaticCheck.IsEnabled = SaveHostsButton.IsEnabled = DefaultHostsButton.IsEnabled = HostsEditor.IsEnabled = !busy && !active;
        ProfilePicker.IsEnabled = !busy && !active && !settings.Automatic;
        SecureDnsCheck.IsEnabled = QuicCheck.IsEnabled = !busy && !active;
        DiscordChip.IsEnabled = RobloxChip.IsEnabled = WattpadChip.IsEnabled = !busy && !active;
        if (AppMode)
        {
            ProviderPicker.IsEnabled = AutomaticCheck.IsEnabled = ProfilePicker.IsEnabled = false;
            SecureDnsCheck.IsEnabled = QuicCheck.IsEnabled = WattpadChip.IsEnabled = HostsEditor.IsEnabled = SaveHostsButton.IsEnabled = DefaultHostsButton.IsEnabled = false;
            ConnectionHint.Text = settings.Compatibility.Label + " · UDP doğrudan";
            MotorStatus.Text = active ? "ByeDPI + uygulama yönlendirme" : "Kapalı";
            DnsStatus.Text = active ? "Seçili uygulamalara özel şifreli çözümleme" : "Sistem DNS ayarın korunur";
            if (!busy) { HeroTitle.Text = active ? "Seçtiklerin ayrı yolda." : "Uygulamaların ve oyunların birlikte."; HeroDescription.Text = settings.Compatibility.Label + " için uygulama yönlendirmesi.\nRemote Play ve seçilmemiş oyunlar doğrudan."; }
        }
        if (settings.UseWarp)
        {
            bool verified = engine.Warp?.Verified == true;
            bool disconnected = engine.Warp?.State == "Disconnected";
            ModeStatus.Text = "WARP · tüm internet";
            StateLabel.Text = busy ? "WARP BAĞLANIYOR" : active ? verified ? "WARP DOĞRULANDI" : disconnected ? "WARP BAĞLANTISI KAPALI" : "BAĞLANTI DOĞRULANIYOR" : "BAĞLANTI KAPALI";
            HeroTitle.Text = busy ? "Bağlantın hazırlanıyor…" : active ? verified ? "İnternetin WARP üzerinden." : disconnected ? "Bağlantı kesildi." : "Bağlantı yenileniyor…" : "İnternet, tek bir bağlantıyla.";
            HeroDescription.Text = "İnternet trafiğin Cloudflare ağı üzerinden geçer.\nUygulamaların için tek tek ayar yapman gerekmez.";
            ConnectionHint.Text = active ? (engine.Warp?.Protocol ?? "WARP") + (string.IsNullOrEmpty(engine.Warp?.Location) ? "" : " · " + engine.Warp.Location) : "Sağlayıcı veya uygulama seçmen gerekmez.";
            MotorStatus.Text = active ? "Resmî Cloudflare WARP" : "Kapalı"; DnsStatus.Text = "WARP tüneli içinde DNS";
            if (active && !verified) { StateChip.Background = new SolidColorBrush(Color.FromRgb(255, 246, 220)); StateDot.Fill = new SolidColorBrush(Color.FromRgb(190, 140, 45)); }
            WarpStatus.Text = WarpComponents.Ready ? WarpComponents.RestartPending ? "Kuruldu · Windows yeniden başlatılmalı" : "Resmî istemci hazır" : "İlk bağlantıda resmî istemci otomatik hazırlanır.";
            MoreAppsButton.Content = "Test hedeflerini seç  →"; TargetAppsButton.Content = "Test hedeflerini seç  →";
        }
        BusyProgress.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
        NetworkLabel.Text = LocalNetwork.Label;
        if (trayConnect is not null) { trayConnect.Enabled = !busy && !preparingCompatibility; trayConnect.Text = active ? "Bağlantıyı durdur" : "Bağlan"; }
        if (!preview && SystemParameters.ClientAreaAnimation)
        {
            PowerHalo.BeginAnimation(OpacityProperty, busy || active ? new DoubleAnimation(0.3, 0.85, TimeSpan.FromSeconds(1.4)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever } : null);
        }
    }
    private void RefreshMemory()
    {
        if (settings.UseWarp) { MemoryLabel.Text = "WARP sağlayıcı profili seçmeden çalışır. Tünel ve HTTPS erişimi ayrı ayrı doğrulanır."; return; }
        if (AppMode) { MemoryLabel.Text = settings.Compatibility.Label + " seçili. Seçilmemiş oyunlar, Remote Play ve UDP doğrudan kalır."; return; }
        var key = LocalNetwork.Key(settings.ProviderId);
        MemoryLabel.Text = settings.Networks.TryGetValue(key, out var memory)
            ? $"Son doğrulama: {memory.CheckedAt.LocalDateTime:dd.MM HH:mm}\n{Profile.Find(memory.ProfileId).Name} · Yalnızca bu cihazda."
            : "Henüz bu ağda doğrulanmış bir ayar yok.\nSonuçlar yalnızca cihazında saklanır.";
    }
    internal void PreviewCompatibility(CompatibilityOptions? options)
    {
        if (!preview) throw new InvalidOperationException("Yalnızca arayüz testi için kullanılabilir.");
        initialized = false;
        settings.UseWarp = false;
        settings.CompatibilityMode = options is not null;
        ConnectionModePicker.SelectedValue = options is null ? "standard" : "apps";
        if (options is not null) settings.Compatibility = options.Validate();
        CompatibilityCheck.IsChecked = settings.CompatibilityMode; SetServiceChips(); initialized = true;
        UpdateState(); RefreshMemory();
        UpdateResponsiveLayout();
    }
    internal void PreviewWarp()
    {
        if (!preview) throw new InvalidOperationException("Yalnızca arayüz testi için kullanılabilir.");
        initialized = false; settings.UseWarp = true; ConnectionModePicker.SelectedValue = "warp"; initialized = true;
        UpdateState(); RefreshMemory(); UpdateResponsiveLayout();
    }
    private void ConnectionMode_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (!initialized || ConnectionModePicker.SelectedValue is not string id) return;
        if (busy || engine.Running) { initialized = false; ConnectionModePicker.SelectedValue = settings.UseWarp ? "warp" : settings.CompatibilityMode ? "apps" : "standard"; initialized = true; return; }
        settings.UseWarp = id == "warp"; settings.CompatibilityMode = id == "apps";
        initialized = false; CompatibilityCheck.IsChecked = settings.CompatibilityMode; SetServiceChips(); initialized = true;
        connectionWanted = networkPending = directAccess = transportOnly = false;
        TrySave(); UpdateState(); RefreshMemory(); UpdateResponsiveLayout();
        Say(settings.UseWarp ? "WARP seçildi. İlk bağlantıda Cloudflare onayı ve gerekli kurulum gösterilecek." : "Bağlantı yöntemi değiştirildi.");
    }
    private void WarpSetup_Click(object sender, RoutedEventArgs e)
    {
        if (busy || engine.Running || preparingCompatibility) { Say("Önce bağlantıyı durdur."); return; }
        preparingCompatibility = true; UpdateState();
        try { if (new WarpSetupWindow(engine) { Owner = this }.ShowDialog() == true) { settings.WarpConsent = WarpComponents.ConsentRevision; TrySave(); } }
        finally { preparingCompatibility = false; UpdateState(); }
    }
    private async Task RunUi(Func<CancellationToken, Task> action, bool cancellable = false)
    {
        if (busy || closing || preparingCompatibility) return;
        busy = true; cancellation = new(); UpdateState();
        FeedbackBanner.Visibility = Visibility.Collapsed;
        CancelButton.IsEnabled = true; CancelButton.Visibility = cancellable ? Visibility.Visible : Visibility.Collapsed;
        try { await action(cancellation.Token); }
        catch (OperationCanceledException) { try { await engine.StopAsync(); } catch { } Say(networkPending ? "Ağ değişti. Yeni bağlantının hazır olması bekleniyor…" : "İşlem iptal edildi. Motor durduruldu."); }
        catch (Win32Exception ex) when (ex.NativeErrorCode == 1223) { Say("Windows izni verilmedi. Bağlan’a basıp tekrar deneyebilirsin."); }
        catch (Exception ex) { AppLog.Write("Operation", ex.ToString()); try { await engine.StopAsync(); } catch { } Say(ex.Message, true); }
        finally { busy = false; cancellation.Dispose(); cancellation = null; CancelButton.Visibility = Visibility.Collapsed; UpdateState(); RefreshMemory(); QueueNetworkValidation(); }
    }
    private async void Connect_Click(object sender, RoutedEventArgs e) => await RunUi(async token =>
    {
        directAccess = transportOnly = false;
        if (engine.Running) { connectionWanted = false; await engine.StopAsync(); Say(settings.UseWarp ? "WARP bağlantısı durduruldu. Önceki WARP tercihleri geri yüklendi." : "SilNet durduruldu. Ağ ayarların aynı kaldı."); return; }
        connectionWanted = true; networkPending = false;
        if (!LocalNetwork.Capture().Connected) { Say("Ağ bağlantısı yok. Bağlantı geri geldiğinde yeniden kontrol edilecek."); return; }
        if (settings.UseWarp)
        {
            if (!WarpComponents.Ready || settings.WarpConsent != WarpComponents.ConsentRevision)
            {
                if (new WarpSetupWindow(engine) { Owner = this }.ShowDialog() != true) { connectionWanted = false; return; }
                settings.WarpConsent = WarpComponents.ConsentRevision; TrySave();
            }
            if (WarpComponents.RestartPending) { connectionWanted = false; Say("WARP kurulumu tamamlandı. Windows'u yeniden başlatıp tekrar Bağlan'a bas.", true); return; }
            Say("Resmî WARP bağlantısı hazırlanıyor. İptal düğmesiyle durdurabilirsin.");
            await engine.StartWarpAsync(settings.WarpConsent == WarpComponents.ConsentRevision, token);
            await ProbeAndRemember(token); return;
        }
        if (AppMode)
        {
            if (!CompatibilityComponents.Ready && new CompatibilitySetupWindow(engine) { Owner = this }.ShowDialog() != true) { connectionWanted = false; return; }
            if (CompatibilityComponents.RestartPending) { connectionWanted = false; Say("Bileşenler kuruldu. Windows'u yeniden başlattıktan sonra Bağlan'a bas.", true); return; }
            await engine.StartCompatibilityAsync(settings.Compatibility); token.ThrowIfCancellationRequested(); await ProbeAndRemember(token); return;
        }
        await EngineIntegrity.VerifyAsync(); token.ThrowIfCancellationRequested();
        if (settings.Automatic) await FindWorkingProfile(token);
        else
        {
            Say("Bağlantı motoru açılıyor. Windows izin isteyebilir.");
            await engine.StartAsync(settings.ProfileId, settings.Hosts, settings.SecureDns, settings.UseQuic); token.ThrowIfCancellationRequested(); UpdateState();
            Say("Yöntem etkin. Site erişimi kontrol ediliyor…");
            await ProbeAndRemember(token);
        }
    }, true);
    private string[] TestHosts() => AppMode ? settings.Compatibility.TestHosts : TargetService.TestTargets(settings.Hosts).Select(x => x.Host).ToArray();
    private async Task<ProbeResult[]> ProbeAll(CancellationToken token)
        => await ProbeHosts(TestHosts(), token);
    private async Task<ProbeResult[]> ProbeHosts(string[] hosts, CancellationToken token)
    {
        long generation = networkGeneration; string network = LocalNetwork.Key(settings.ProviderId);
        var progress = new Progress<(int Done, int Total)>(p => { if (busy && !closing) Notice.Text = $"HTTPS kontrolü · {p.Done}/{p.Total} hedef tamamlandı"; });
        var proxy = engine.Proxy?.CreateProxy();
        var results = await Diagnostics.ProbeManyAsync(hosts, token, progress, proxy is null ? null : (host, ct) => Diagnostics.ProbeThroughProxyAsync(host, ct, proxy));
        if (!settings.UseWarp && (generation != networkGeneration || network != LocalNetwork.Key(settings.ProviderId))) throw new OperationCanceledException("Test sırasında ağ değişti.");
        var names = TargetService.TestTargets(settings.Hosts).ToDictionary(x => x.Host, x => x.Name, StringComparer.OrdinalIgnoreCase);
        results = results.Select(x => x with { Name = names.GetValueOrDefault(x.Host, x.Host) }).ToArray();
        ResultsList.ItemsSource = results; int count = results.Count(x => x.Success);
        TestStatus.Text = $"{count}/{results.Length} erişim · {results.Count(x => x.TransportReachable)}/{results.Length} sunucu";
        foreach (var result in results) AddLog($"{result.Host}: {result.Detail} ({result.Milliseconds} ms)");
        return results;
    }
    private void Remember(ProbeResult[] results, string network)
    {
        if (results.Length == 0 || !results.All(x => x.Success) || network != LocalNetwork.Key(settings.ProviderId)) return;
        settings.Networks[network] = new(settings.ProfileId, DateTimeOffset.Now, results.Select(x => x.Host).ToArray());
        settings.Save(); RefreshMemory();
    }
    private async Task ProbeAndRemember(CancellationToken token)
    {
        if (AppMode && TestHosts().Length == 0)
        {
            Say("Seçili özel uygulama yönlendiriliyor. HTTPS kontrolü için uygulama seçiminde bir alan adı ekleyebilirsin."); return;
        }
        string network = LocalNetwork.Key(settings.ProviderId); var results = await ProbeAll(token);
        if (engine.Running && !settings.CompatibilityMode && !settings.UseWarp) Remember(results, network);
        if (!engine.Running) { directAccess = results.All(x => x.Success); transportOnly = !directAccess && results.All(x => x.TransportReachable); }
        Say($"HTTPS kontrolü: {results.Count(x => x.Success)}/{results.Length} site yanıt verdi. Ayrıntılar Tanılama’da.");
    }
    private async Task FindWorkingProfile(CancellationToken token)
    {
        string network = LocalNetwork.Key(settings.ProviderId);
        var candidates = new List<string>();
        if (settings.Networks.TryGetValue(network, out var saved)) candidates.Add(saved.ProfileId);
        candidates.AddRange(Provider.Find(settings.ProviderId).Candidates);
        using var budget = CancellationTokenSource.CreateLinkedTokenSource(token);
        budget.CancelAfter(TimeSpan.FromSeconds(90));
        try
        {
            Say("Seçili uygulamaların tamamı kontrol ediliyor…");
            var attempt = await ConnectionSearch.RunAsync(TestHosts(), candidates, ProbeHosts,
                async (id, ct) => { ct.ThrowIfCancellationRequested(); await engine.StartAsync(id, settings.Hosts, settings.SecureDns, settings.UseQuic); },
                engine.PauseAsync, engine.StopAsync, text => Say(text), settings.SecureDns, budget.Token);
            if (network != LocalNetwork.Key(settings.ProviderId)) throw new OperationCanceledException("Ağ değişti.");
            directAccess = attempt.Direct && attempt.Results.All(x => x.Success);
            transportOnly = attempt.Direct && !directAccess;
            ResultsList.ItemsSource = attempt.Results;
            int good = attempt.Results.Count(x => x.Success), reachable = attempt.Results.Count(x => x.TransportReachable), total = attempt.Results.Length;
            TestStatus.Text = $"{good}/{total} erişim · {reachable}/{total} sunucu";
            if (attempt.ProfileId is { } profile)
            {
                settings.ProfileId = profile; settings.Save(); ProfilePicker.SelectedItem = Profile.Find(profile);
                Remember(attempt.Results, network);
                Say(good == total ? $"Uygun yöntem: {Profile.Find(profile).Name}. {good}/{total} hedefte HTTPS erişimi doğrulandı."
                    : $"{reachable}/{total} sunucuya ulaşılıyor; {good}/{total} hedefte erişim doğrulandı. HTTP yanıtlarını Bağlantı testi’nde incele.");
            }
            else if (attempt.Direct)
                Say(directAccess ? $"{total}/{total} hedef zaten açılıyor. Motor kapalı bırakıldı."
                    : "Sunucular yanıt veriyor ancak bazıları erişimi reddediyor. Bu yanıtlar DPI hatası sayılmadı; motor açılmadı. Ayrıntılar Bağlantı testi’nde.");
            else Say("Bu ağda erişimi iyileştiren bir yöntem doğrulanamadı. Motor kapatıldı. DNS ve HTTP sonuçlarını Bağlantı testi’nde incele.", true);
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested)
        {
            await engine.StopAsync();
            Say("Otomatik arama 90 saniyelik süre sınırında durdu veya ağ değişti. Motor kapatıldı; tekrar deneyebilir ya da elle yöntem seçebilirsin.", true);
        }
    }
    private async void Test_Click(object sender, RoutedEventArgs e) => await RunUi(async token => { Say("HTTPS erişimi kontrol ediliyor…"); await ProbeAndRemember(token); }, true);
    private void Cancel_Click(object sender, RoutedEventArgs e) { connectionWanted = false; cancellation?.Cancel(); CancelButton.IsEnabled = false; Notice.Text = "İşlem durduruluyor…"; }
    private void Provider_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (!initialized || busy || ProviderPicker.SelectedItem is not Provider provider) return;
        settings.ProviderId = provider.Id; ProviderDetail.Text = provider.Category; directAccess = false;
        TrySave(); RefreshMemory(); UpdateState();
    }
    private void Profile_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (ProfilePicker.SelectedItem is not Profile profile) return;
        if (ProfileDetail is not null) ProfileDetail.Text = profile.Detail;
        if (!initialized || busy) return;
        settings.ProfileId = profile.Id; TrySave();
    }
    private void Automatic_Changed(object sender, RoutedEventArgs e) { if (!initialized) return; settings.Automatic = AutomaticCheck.IsChecked == true; TrySave(); UpdateState(); }
    private void TrySave() { try { settings.Save(); } catch (Exception ex) { Say("Ayar kaydedilemedi: " + ex.Message, true); } }
    private void SetServiceChips()
    {
        DiscordChip.IsChecked = AppMode ? settings.Compatibility.Discord : settings.Hosts.Contains("discord.com"); RobloxChip.IsChecked = AppMode ? settings.Compatibility.Roblox : settings.Hosts.Contains("roblox.com"); WattpadChip.IsChecked = settings.Hosts.Contains("wattpad.com");
    }
    private void Service_Changed(object sender, RoutedEventArgs e)
    {
        if (!initialized || busy || sender is not CheckBox chip) return;
        if (engine.Running) return;
        if (AppMode)
        {
            try
            {
                var options = settings.Compatibility;
                options = (string)chip.Tag switch { "discord" => options with { Discord = chip.IsChecked == true }, "roblox" => options with { Roblox = chip.IsChecked == true }, _ => options };
                settings.Compatibility = options.Validate(); TrySave(); UpdateState(); RefreshMemory();
            }
            catch (Exception ex) { initialized = false; SetServiceChips(); initialized = true; Say(ex.Message, true); }
            return;
        }
        string key = (string)chip.Tag; var hosts = settings.Hosts.ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var host in ServiceHosts[key]) { if (chip.IsChecked == true) hosts.Add(host); else hosts.Remove(host); }
        if (hosts.Count == 0) { initialized = false; chip.IsChecked = true; initialized = true; Say("En az bir site seçili olmalı."); return; }
        settings.Hosts = hosts.ToArray(); HostsEditor.Text = string.Join(Environment.NewLine, settings.Hosts); directAccess = false; TrySave(); UpdateState();
    }
    private void MoreApps_Click(object sender, RoutedEventArgs e)
    {
        if (busy || engine.Running) { Say("Uygulama seçimini değiştirmek için önce bağlantıyı durdur."); return; }
        if (AppMode)
        {
            preparingCompatibility = true; UpdateState();
            try
            {
                var selection = new CompatibilityAppsWindow(settings.Compatibility) { Owner = this };
                if (selection.ShowDialog() != true) return;
                settings.Compatibility = selection.Options; TrySave(); initialized = false; SetServiceChips(); initialized = true;
                directAccess = transportOnly = false; RefreshMemory();
                Say(settings.Compatibility.Label + " seçildi. Değişiklikler sonraki bağlantıda uygulanır.");
            }
            finally { preparingCompatibility = false; UpdateState(); QueueNetworkValidation(); }
            return;
        }
        var apps = new AppsWindow(settings.Hosts) { Owner = this };
        if (apps.ShowDialog() != true) return;
        settings.Hosts = apps.Hosts; TrySave(); initialized = false; SetServiceChips(); initialized = true;
        HostsEditor.Text = string.Join(Environment.NewLine, settings.Hosts); directAccess = false;
        Say($"{TargetService.All.Count(s => s.Hosts.Any(settings.Hosts.Contains))} uygulama seçili. Değişiklikler sonraki bağlantıda uygulanır.");
    }
    private void SaveHosts_Click(object sender, RoutedEventArgs e)
    {
        try { settings.Hosts = Domains.Parse(HostsEditor.Text); settings.Save(); HostsEditor.Text = string.Join(Environment.NewLine, settings.Hosts); initialized = false; SetServiceChips(); initialized = true; directAccess = false; Say($"{settings.Hosts.Length} alan adı kaydedildi."); }
        catch (Exception ex) { Say(ex.Message, true); }
    }
    private void Defaults_Click(object sender, RoutedEventArgs e) { HostsEditor.Text = string.Join(Environment.NewLine, Domains.Defaults); Say("Varsayılan liste getirildi. Uygulamak için Siteleri kaydet’e bas."); }
    private void CompatibilityMode_Changed(object sender, RoutedEventArgs e)
    {
        if (!initialized) return;
        if (busy || engine.Running) { initialized = false; CompatibilityCheck.IsChecked = settings.CompatibilityMode; initialized = true; Say("Modu değiştirmek için önce bağlantıyı durdur."); return; }
        settings.CompatibilityMode = CompatibilityCheck.IsChecked == true;
        initialized = false; SetServiceChips(); initialized = true;
        connectionWanted = networkPending = directAccess = transportOnly = false;
        TrySave(); UpdateState(); RefreshMemory();
    }
    private void CompatibilitySetup_Click(object sender, RoutedEventArgs e)
    {
        if (busy || engine.Running) { Say("Önce bağlantıyı durdur."); return; }
        connectionWanted = false;
        preparingCompatibility = true; UpdateState();
        try { new CompatibilitySetupWindow(engine) { Owner = this }.ShowDialog(); }
        finally { preparingCompatibility = false; UpdateState(); }
    }
    private async void CompatibilityRemove_Click(object sender, RoutedEventArgs e)
    {
        if (busy || engine.Running) { Say("Önce bağlantıyı durdur."); return; }
        connectionWanted = false;
        await RunUi(async _ => { await engine.RemoveCompatibilityAsync(); Say("SilNet'e ait uyumluluk dosyaları kaldırıldı. Paylaşılan Windows Packet Filter ve VC++ bileşenleri korunur."); });
    }
    private void NetworkChanging()
    {
        if (settings.UseWarp) return; // The official client owns reconnection and tunnel route changes.
        if (closing || LocalNetwork.Capture().Fingerprint == lastNetwork) return;
        networkGeneration++; networkPending = true; networkSettled = false;
        directAccess = transportOnly = false; cancellation?.Cancel();
        ResultsList.ItemsSource = null; TestStatus.Text = "Ağ değişti · kontrol bekleniyor";
        UpdateState();
    }
    private void QueueNetworkValidation()
    {
        if (settings.UseWarp) return;
        if (!networkPending || !networkSettled || !connectionWanted || busy || updating || preparingCompatibility || closing) return;
        Dispatcher.BeginInvoke(async () =>
        {
            if (!networkPending || !networkSettled || busy || updating || preparingCompatibility || closing || !connectionWanted) return;
            networkPending = false;
            await RunUi(async token =>
            {
                await engine.StopAsync(); // A changed network invalidates the retained DNS session.
                directAccess = transportOnly = false;
                if (!LocalNetwork.Capture().Connected) { Say("Ağ bağlantısı kesildi. Bağlantı geri geldiğinde yeniden kontrol edilecek."); return; }
                Say("Ağ değişti. Seçili uygulamalar yeni bağlantıda yeniden doğrulanıyor…");
                if (AppMode)
                {
                    if (!CompatibilityComponents.Ready || CompatibilityComponents.RestartPending) { Say("Uyumluluk bileşenlerini hazırla ve gerekiyorsa Windows'u yeniden başlat."); return; }
                    await engine.StartCompatibilityAsync(settings.Compatibility); await ProbeAndRemember(token);
                }
                else if (settings.Automatic) await FindWorkingProfile(token);
                else
                {
                    await engine.StartAsync(settings.ProfileId, settings.Hosts, settings.SecureDns, settings.UseQuic);
                    await ProbeAndRemember(token);
                }
            }, true);
        });
    }
    private void UpdateResponsiveLayout()
    {
        bool narrow = ActualWidth < 1040;
        SidebarColumn.Width = new GridLength(narrow ? 82 : 194);
        foreach (var label in new FrameworkElement[] { SidebarBrand, SidebarNote, HomeNavLabel, TargetsNavLabel, DiagnosticsNavLabel, SettingsNavLabel })
            label.Visibility = narrow ? Visibility.Collapsed : Visibility.Visible;
        bool stacked = ActualWidth < 850;
        HeroColumn.Width = new GridLength(1, GridUnitType.Star);
        HomeGap.Width = new GridLength(stacked ? 0 : 20);
        OptionsColumn.Width = stacked ? new GridLength(0) : new GridLength(1, GridUnitType.Star);
        Grid.SetColumn(OptionsPanel, stacked ? 0 : 2);
        Grid.SetRow(OptionsPanel, stacked ? 1 : 0);
        OptionsPanel.Margin = new Thickness(0, stacked ? 18 : 0, 0, 0);
        PageTitle.FontSize = narrow ? 23 : 27;
        PowerOrbit.LayoutTransform = new ScaleTransform(stacked ? 0.78 : 1, stacked ? 0.78 : 1);
        HeroTitle.FontSize = stacked ? 24 : 28;
        HeroCard.Padding = stacked ? new Thickness(18) : new Thickness(26, 30, 26, 30);
        OptionsPanel.Visibility = settings.UseWarp ? Visibility.Collapsed : Visibility.Visible;
        Grid.SetColumnSpan(HeroCard, settings.UseWarp ? 3 : 1);
    }
    private void Navigate(object sender, RoutedEventArgs e) => ShowPage((string)((Button)sender).Tag);
    internal void ShowPage(string page)
    {
        PageTitle.Text = page switch { "targets" => "Seçimlerin burada.", "diagnostics" => "Bağlantına yakından bak.", "settings" => "Her şey senin kontrolünde.", _ => "Merhaba, hazırsan başlayalım." };
        PageEyebrow.Text = page switch { "targets" => "UYGULAMALARIN", "diagnostics" => "BAĞLANTI TESTİ", "settings" => "TERCİHLERİN", _ => "BAĞLANTI ALANIN" };
        HomePage.Visibility = page == "home" ? Visibility.Visible : Visibility.Collapsed;
        TargetsPage.Visibility = page == "targets" ? Visibility.Visible : Visibility.Collapsed;
        DiagnosticsPage.Visibility = page == "diagnostics" ? Visibility.Visible : Visibility.Collapsed;
        SettingsPage.Visibility = page == "settings" ? Visibility.Visible : Visibility.Collapsed;
        foreach (var nav in new[] { HomeNav, TargetsNav, DiagnosticsNav, SettingsNav })
        {
            bool selected = (string)nav.Tag == page;
            nav.Background = selected ? new SolidColorBrush(Color.FromRgb(231, 239, 255)) : Brushes.Transparent;
            nav.Foreground = new SolidColorBrush(selected ? Color.FromRgb(37, 99, 235) : Color.FromRgb(100, 118, 145));
        }
        if (!preview && SystemParameters.ClientAreaAnimation)
        {
            var selectedPage = page switch { "targets" => TargetsPage, "diagnostics" => DiagnosticsPage, "settings" => SettingsPage, _ => HomePage };
            selectedPage.BeginAnimation(OpacityProperty, new DoubleAnimation(0.4, 1, TimeSpan.FromMilliseconds(180)));
        }
    }
    private async Task CheckUpdates(bool manual)
    {
        if (checkingUpdate) return; checkingUpdate = true; UpdatePill.IsEnabled = false;
        UpdatePill.Content = "Kontrol ediliyor…";
        if (manual) { FeedbackBanner.Visibility = Visibility.Visible; FeedbackText.Text = "GitHub’daki SilNet sürümleri kontrol ediliyor…"; }
        try
        {
            release = await Updates.CheckAsync();
            if (release?.Newer == true)
            {
                UpdatePill.Content = "Güncelle · " + release.Version; UpdatePill.Background = new SolidColorBrush(Color.FromRgb(231, 239, 255));
                FeedbackBanner.Visibility = Visibility.Visible;
                FeedbackText.Text = "SilNet " + release.Version + " hazır. Güncelle düğmesinden indirip kurabilirsin; ayarların korunur.";
                if (!manual && Updates.ShouldNotify(release, settings.LastNotifiedUpdate) && tray is not null)
                {
                    tray.ShowBalloonTip(6000, "SilNet güncellemesi hazır", release.Version + " yayımlandı. İndirip güncellemek için tıkla.", Forms.ToolTipIcon.Info);
                    settings.LastNotifiedUpdate = release.Version; TrySave();
                }
            }
            else
            {
                UpdatePill.Content = release is null ? "Güncellemeler  ↗" : "Güncel · " + Updates.CurrentVersion + "  ✓";
                if (manual) { string text = release is null ? "GitHub deposu hazır; ilk kurulum yayını hazırlanıyor. Uygulamanın bağlantı işlevi bundan bağımsızdır." : "En yeni SilNet sürümünü kullanıyorsun: " + Updates.CurrentVersion; FeedbackText.Text = text; Say(text); }
            }
        }
        catch (Exception ex) { AppLog.Write("Update", ex.Message); UpdatePill.Content = "Tekrar kontrol et  ↻"; if (manual) { FeedbackText.Text = "GitHub’a ulaşılamadı. Bağlantını kontrol edip tekrar dene."; Say(FeedbackText.Text); } }
        finally { checkingUpdate = false; UpdatePill.IsEnabled = true; }
    }
    private async void Update_Click(object sender, RoutedEventArgs e)
    {
        if (checkingUpdate || updating || closing) return;
        if (release?.Newer != true) await CheckUpdates(true);
        if (release?.Newer == true) await OfferUpdateAsync();
    }
    private async Task OfferUpdateAsync()
    {
        if (updating || preparingCompatibility || closing || release?.Newer != true) return;
        if (busy) { Say("Mevcut bağlantı işlemi tamamlanınca güncelleyebilirsin."); return; }
        updating = true;
        try
        {
            var dialog = new UpdateWindow(release) { Owner = this };
            if (dialog.ShowDialog() != true || dialog.Downloaded is null) return;
            IsEnabled = false; settings.Save();
            if (engine.Running) await engine.StopAsync();
            await UpdateInstaller.StartAsync(dialog.Downloaded, dialog.Target);
            updateTimer?.Stop(); RequestExit();
        }
        catch (Exception ex) { AppLog.Write("Update install", ex.ToString()); Say("Güncelleme başlatılamadı. Mevcut sürümün korunuyor. " + ex.Message, true); }
        finally { updating = false; if (!closing) { IsEnabled = true; UpdateState(); QueueNetworkValidation(); } }
    }
    internal void ShowUpdateResult(bool success)
    {
        FeedbackBanner.Visibility = Visibility.Visible;
        FeedbackText.Text = success ? "SilNet " + Updates.CurrentVersion + " sürümüne güncellendi. Ayarların hazır." : "Güncelleme tamamlanamadı. Mevcut sürümün yeniden açıldı; tekrar deneyebilirsin.";
    }
    private void UpdatePreference_Changed(object sender, RoutedEventArgs e) { if (!initialized) return; settings.AutoUpdates = AutoUpdatesCheck.IsChecked == true; TrySave(); }
    private void SecureDns_Changed(object sender, RoutedEventArgs e) { if (!initialized) return; settings.SecureDns = SecureDnsCheck.IsChecked == true; TrySave(); }
    private void Quic_Changed(object sender, RoutedEventArgs e) { if (!initialized) return; settings.UseQuic = QuicCheck.IsChecked == true; TrySave(); }
    private void RunSetup()
    {
        var wizard = new OnboardingWindow(settings) { Owner = this };
        if (wizard.ShowDialog() == true)
        {
            initialized = false; ProviderPicker.SelectedItem = Provider.Find(settings.ProviderId); ProviderDetail.Text = Provider.Find(settings.ProviderId).Category;
            HostsEditor.Text = string.Join(Environment.NewLine, settings.Hosts); SetServiceChips(); SecureDnsCheck.IsChecked = settings.SecureDns; QuicCheck.IsChecked = settings.UseQuic;
            initialized = true; UpdateState();
            if (wizard.ConnectAfter) Connect_Click(this, new RoutedEventArgs());
        }
    }
    private void Setup_Click(object sender, RoutedEventArgs e) { if (busy || engine.Running) { Say("Önce bağlantıyı durdur."); return; } RunSetup(); }
    private void SetupTray()
    {
        if (tray is not null) return;
        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add("SilNet’i aç", null, (_, _) => Dispatcher.Invoke(ShowFromTray));
        trayConnect = new Forms.ToolStripMenuItem("Bağlan", null, (_, _) => Dispatcher.Invoke(() => Connect_Click(this, new RoutedEventArgs()))); menu.Items.Add(trayConnect);
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add("Çıkış", null, (_, _) => Dispatcher.Invoke(RequestExit));
        tray = new Forms.NotifyIcon { Text = "SilNet · Bağlantı yardımcısı", Icon = Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath!), ContextMenuStrip = menu, Visible = true };
        tray.DoubleClick += (_, _) => Dispatcher.Invoke(ShowFromTray);
        tray.BalloonTipClicked += async (_, _) => { ShowFromTray(); if (release?.Newer == true) await OfferUpdateAsync(); };
        StateChanged += (_, _) => { if (WindowState == WindowState.Minimized) HideToTray(); };
        Application.Current.SessionEnding += (_, _) => { exitRequested = true; };
    }
    private void ShowFromTray() { Show(); WindowState = WindowState.Normal; Activate(); }
    private void HideToTray()
    {
        Hide();
        if (tray is not null && !trayTipShown) { trayTipShown = true; tray.ShowBalloonTip(2500, "SilNet arka planda", "Açmak için SilNet simgesine çift tıkla. Tamamen kapatmak için sağ tık → Çıkış.", Forms.ToolTipIcon.Info); }
    }
    internal void RequestExit() { exitRequested = true; Close(); }
    private void Exit_Click(object sender, RoutedEventArgs e) => RequestExit();
    private void Uninstall_Click(object sender, RoutedEventArgs e)
    {
        string uninstall = Path.Combine(AppContext.BaseDirectory, "unins000.exe");
        if (!File.Exists(uninstall)) { MessageBox.Show("Bu taşınabilir sürüm. Çıkış yaptıktan sonra uygulama klasörünü silebilirsin. Kişisel ayar ve günlükleri silmek için ‘Ayarları temizle ve çık’ düğmesini kullan.", "SilNet"); return; }
        if (MessageBox.Show("SilNet durdurulup kaldırma sihirbazı açılacak. Kişisel ayarları silme seçeneği kaldırma sonunda sorulur. Devam edilsin mi?", "SilNet’i kaldır", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        App.PendingUninstaller = uninstall; RequestExit();
    }
    private void ResetExit_Click(object sender, RoutedEventArgs e)
    {
        if (MessageBox.Show("SilNet’in bu kullanıcıya ait ayarları, bağlantı hafızası ve günlükleri silinecek; program kapanacak. Devam edilsin mi?", "SilNet verilerini temizle", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        App.CleanupUserData = true; RequestExit();
    }
    private void Github_Click(object sender, RoutedEventArgs e) => Process.Start(new ProcessStartInfo("https://github.com/" + Updates.Repository) { UseShellExecute = true });
    private void OpenLogs_Click(object sender, RoutedEventArgs e) { Directory.CreateDirectory(AppLog.DirectoryPath); Process.Start(new ProcessStartInfo("explorer.exe") { ArgumentList = { AppLog.DirectoryPath }, UseShellExecute = true }); }
    private void CopyLog_Click(object sender, RoutedEventArgs e) { try { Clipboard.SetText(LogBox.Text); Say("Günlük panoya kopyalandı."); } catch { Say("Pano kullanılamıyor. Tekrar dene.", true); } }
    private async void Window_Closing(object? sender, CancelEventArgs e)
    {
        if (!exitRequested && !preview) { e.Cancel = true; HideToTray(); return; }
        if (allowClose) return; e.Cancel = true; if (closing) return;
        closing = true; updateTimer?.Stop(); warpTimer?.Stop(); networkMonitor?.Dispose(); cancellation?.Cancel(); IsEnabled = false; await Task.Yield();
        while (busy) await Task.Delay(100);
        await engine.DisposeAsync(); if (tray is not null) { tray.Visible = false; tray.Dispose(); tray = null; } allowClose = true; Close(); Application.Current.Shutdown();
    }
}
