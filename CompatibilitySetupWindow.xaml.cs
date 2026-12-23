using System.Diagnostics;
using System.Windows;

namespace SilNet;
public partial class CompatibilitySetupWindow : Window
{
    private readonly EngineClient engine;
    private readonly CancellationTokenSource cancel = new();
    private bool busy, installing, finished;
    public CompatibilitySetupWindow(EngineClient engine)
    {
        InitializeComponent(); this.engine = engine;
        Height = Math.Min(Height, SystemParameters.WorkArea.Height - 30);
        Closing += (_, e) => { if (installing) { e.Cancel = true; return; } cancel.Cancel(); };
        Closed += (_, _) => cancel.Dispose();
    }
    private async void Install_Click(object sender, RoutedEventArgs e)
    {
        if (finished)
        {
            if (!CompatibilityComponents.RestartPending) { DialogResult = true; return; }
            if (MessageBox.Show("Windows şimdi yeniden başlatılacak. Açık çalışmalarını kaydettin mi?", "SilNet · Yeniden başlat", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes)
                Process.Start(new ProcessStartInfo(System.IO.Path.Combine(Environment.SystemDirectory, "shutdown.exe"), "/r /t 0") { UseShellExecute = false, CreateNoWindow = true });
            return;
        }
        if (busy) return; busy = true; InstallButton.IsEnabled = false;
        void OnLog(string text) => Dispatcher.BeginInvoke(() => { if (IsLoaded) Status.Text = text; });
        try
        {
            var progress = new Progress<(string Text, double Percent)>(p => { if (IsLoaded) { Status.Text = p.Text; Progress.Value = p.Percent; } });
            string id = await CompatibilityComponents.DownloadAsync(progress, cancel.Token); cancel.Token.ThrowIfCancellationRequested();
            installing = true; CancelButton.IsEnabled = false; Progress.IsIndeterminate = true;
            Status.Text = "Windows izin penceresini onayla. Bileşenler otomatik kuruluyor…";
            engine.Log += OnLog; await engine.InstallCompatibilityAsync(id);
            finished = true;
            Status.Text = CompatibilityComponents.RestartPending ? "Kurulum tamamlandı. Windows'u yeniden başlattıktan sonra Uyumluluk modunda Bağlan'a basabilirsin." : "Bileşenler hazır. Uyumluluk bağlantısı başlatılabilir.";
            InstallButton.Content = CompatibilityComponents.RestartPending ? "Yeniden başlat" : "Devam et";
            CancelButton.Content = "Daha sonra";
        }
        catch (OperationCanceledException) { if (IsLoaded) Status.Text = "İndirme iptal edildi."; }
        catch (Exception ex) { AppLog.Write("Compatibility setup", ex.ToString()); if (IsLoaded) Status.Text = "Kurulum tamamlanamadı: " + ex.Message; }
        finally { engine.Log -= OnLog; installing = false; busy = false; if (IsLoaded) { InstallButton.IsEnabled = true; CancelButton.IsEnabled = true; Progress.IsIndeterminate = false; } }
    }
    private void Cancel_Click(object sender, RoutedEventArgs e) { cancel.Cancel(); DialogResult = finished; }
}
