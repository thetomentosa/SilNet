using System.Windows;

namespace SilNet;
public partial class UpdateWindow : Window
{
    private readonly ReleaseInfo release;
    private readonly CancellationTokenSource cancellation = new();
    private bool downloading;
    public UpdateTarget Target { get; }
    public DownloadedUpdate? Downloaded { get; private set; }
    public UpdateWindow(ReleaseInfo current)
    {
        InitializeComponent(); release = current; Target = UpdateInstaller.CurrentTarget();
        Height = Math.Min(Height, SystemParameters.WorkArea.Height - 30);
        VersionInfo.Text = $"{Updates.CurrentVersion} → {release.Version}";
        var asset = UpdateInstaller.SelectAsset(current, Target);
        PackageInfo.Text = $"{(Target.FullPackage ? "Tam" : "Küçük")} kurulum · {asset.Size / 1_000_000d:0.0} MB";
        InstallInfo.Text = Target.PortableConversion
            ? "Bu taşınabilir kopya. Devam edersen yeni sürüm normal SilNet klasörüne kurulur ve kısayoldan açılır. Eski taşınabilir klasörün korunur."
            : "Mevcut SilNet kurulumunun üzerine güncellenir.";
        if (Target.PortableConversion) InstallButton.Content = "Kur ve güncelle";
        Closing += (_, _) => cancellation.Cancel();
        Closed += (_, _) => cancellation.Dispose();
    }
    private async void Install_Click(object sender, RoutedEventArgs e)
    {
        if (downloading) return;
        downloading = true; InstallButton.IsEnabled = false; CancelButton.Content = "İptal et";
        var token = cancellation.Token;
        try
        {
            Status.Text = "Paket indiriliyor…";
            var progress = new Progress<double>(value => { if (IsLoaded) { Progress.Value = value; Status.Text = $"İndiriliyor · %{value:0}"; } });
            Downloaded = await UpdateInstaller.DownloadAsync(release, Target, progress, token);
            token.ThrowIfCancellationRequested();
            if (IsLoaded) { Status.Text = "Paket doğrulandı. Kurulum hazırlanıyor…"; DialogResult = true; }
        }
        catch (OperationCanceledException) { if (IsLoaded) Status.Text = "İndirme zaman aşımına uğradı veya iptal edildi. Tekrar deneyebilirsin."; }
        catch (Exception ex) { AppLog.Write("Update download", ex.ToString()); if (IsLoaded) Status.Text = "Güncelleme indirilemedi. Mevcut sürümünü kullanmaya devam edebilirsin. " + ex.Message; }
        finally { downloading = false; if (IsLoaded) { InstallButton.IsEnabled = true; CancelButton.Content = "Kapat"; } }
    }
    private void Cancel_Click(object sender, RoutedEventArgs e) { cancellation.Cancel(); DialogResult = false; }
}
