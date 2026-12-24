using System.Diagnostics;
using System.Windows;
using System.Windows.Navigation;

namespace SilNet;
public partial class WarpSetupWindow : Window
{
    private readonly EngineClient engine;
    private readonly CancellationTokenSource cancel = new();
    private bool busy, installing, finished;
    public WarpSetupWindow(EngineClient engine)
    {
        InitializeComponent(); this.engine = engine;
        MinHeight = Math.Min(MinHeight, SystemParameters.WorkArea.Height - 40);
        MinWidth = Math.Min(MinWidth, SystemParameters.WorkArea.Width - 40);
        Height = Math.Min(Height, SystemParameters.WorkArea.Height - 30);
        Width = Math.Min(Width, SystemParameters.WorkArea.Width - 30);
        Closing += (_, e) => { if (installing) { e.Cancel = true; return; } cancel.Cancel(); };
        Closed += (_, _) => cancel.Dispose();
    }
    private void Consent_Changed(object sender, RoutedEventArgs e) { if (InstallButton is not null) InstallButton.IsEnabled = !busy && ConsentCheck.IsChecked == true; }
    private void Link_Click(object sender, RequestNavigateEventArgs e) { Process.Start(new ProcessStartInfo(e.Uri.AbsoluteUri) { UseShellExecute = true }); e.Handled = true; }
    private async void Install_Click(object sender, RoutedEventArgs e)
    {
        if (busy || ConsentCheck.IsChecked != true) return;
        if (finished)
        {
            if (!WarpComponents.RestartPending) { DialogResult = true; return; }
            if (MessageBox.Show("Windows şimdi yeniden başlatılacak. Açık çalışmalarını kaydettin mi?", "SilNet", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes)
                Process.Start(new ProcessStartInfo(System.IO.Path.Combine(Environment.SystemDirectory, "shutdown.exe"), "/r /t 0") { UseShellExecute = false, CreateNoWindow = true });
            return;
        }
        busy = true; InstallButton.IsEnabled = ConsentCheck.IsEnabled = false;
        void OnLog(string text) => Dispatcher.BeginInvoke(() => { if (IsLoaded) Status.Text = text; });
        try
        {
            if (!WarpComponents.Ready)
            {
                if (WarpComponents.Installed) throw new System.IO.IOException("Mevcut WARP istemcisi eski. Resmî uygulamadan güncelledikten sonra tekrar dene; SilNet mevcut istemciyi değiştirmedi.");
                Status.Text = "Resmî WARP paketi indiriliyor ve doğrulanıyor…";
                string id = await WarpComponents.DownloadAsync(new Progress<double>(p => { if (IsLoaded) Progress.Value = p; }), cancel.Token);
                cancel.Token.ThrowIfCancellationRequested(); installing = true; CancelButton.IsEnabled = false; Progress.IsIndeterminate = true;
                Status.Text = "Windows izin penceresini onayla. Cloudflare WARP kuruluyor…";
                engine.Log += OnLog; await engine.InstallWarpAsync(id);
            }
            if (WarpComponents.RestartPending)
            {
                finished = true; Status.Text = "Kurulum tamamlandı. Bağlanmadan önce Windows'u yeniden başlat."; InstallButton.Content = "Yeniden başlat"; CancelButton.Content = "Daha sonra";
            }
            else { await Task.Run(WarpComponents.VerifyCli); installing = false; DialogResult = true; }
        }
        catch (OperationCanceledException) { if (IsLoaded) Status.Text = "İndirme iptal edildi."; }
        catch (Exception ex) { AppLog.Write("WARP setup", ex.ToString()); if (IsLoaded) Status.Text = ex.Message; }
        finally
        {
            engine.Log -= OnLog; installing = false; busy = false;
            if (IsLoaded) { InstallButton.IsEnabled = ConsentCheck.IsEnabled = CancelButton.IsEnabled = true; Progress.IsIndeterminate = false; }
        }
    }
    private void Cancel_Click(object sender, RoutedEventArgs e) { cancel.Cancel(); DialogResult = false; }
}
