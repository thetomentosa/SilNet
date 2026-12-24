using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.IO;

namespace SilNet;
public partial class App : Application
{
    public static string? PendingUninstaller;
    public static bool CleanupUserData;
    private Mutex? instance;
    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        DispatcherUnhandledException += (_, error) => { AppLog.Write("Fatal", error.Exception.ToString()); error.Handled = true; MessageBox.Show("SilNet beklenmeyen bir sorunla karşılaştı. Günlük klasörü:\n" + AppLog.DirectoryPath, "SilNet", MessageBoxButton.OK, MessageBoxImage.Error); Shutdown(1); };
        TaskScheduler.UnobservedTaskException += (_, error) => { AppLog.Write("Task", error.Exception.ToString()); error.SetObserved(); };
        try
        {
            if (e.Args.Length == 2 && e.Args[0] is "--warp-ci-test" or "--warp-ci-owner")
            {
                try { if (e.Args[0] == "--warp-ci-test") await WarpIntegrationTests.RunAsync(e.Args[1]); else await WarpIntegrationTests.HoldSessionAsync(e.Args[1]); Shutdown(0); }
                catch (Exception ex) { string report = e.Args[0] == "--warp-ci-owner" ? e.Args[1] + ".error" : e.Args[1]; if (!File.Exists(report)) File.WriteAllText(report, ex.ToString()); Shutdown(1); }
                return;
            }
            if (e.Args.Length == 2 && e.Args[0] is "--compatibility-ci-test" or "--compat-route-probe" or "--compat-sni-probe" or "--compat-roblox-sni-probe")
            {
                try
                {
                    if (e.Args[0] == "--compatibility-ci-test") await CompatibilityIntegrationTests.RunAsync(e.Args[1]);
                    else await CompatibilityIntegrationTests.RouteProbeAsync(e.Args[1], e.Args[0] == "--compat-sni-probe", e.Args[0] == "--compat-roblox-sni-probe");
                    Shutdown(0);
                }
                catch { Shutdown(1); }
                return;
            }
            if (e.Args.Length >= 1 && e.Args[0] is "--compat-remove" or "--compat-remove-elevated")
            {
                if (!Directory.Exists(CompatibilityComponents.Root)) { Shutdown(); return; }
                var identity = System.Security.Principal.WindowsIdentity.GetCurrent();
                bool admin = new System.Security.Principal.WindowsPrincipal(identity).IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator);
                if (e.Args[0] == "--compat-remove-elevated" && (e.Args.Length != 2 || e.Args[1] != identity.User!.Value || !admin)) throw new IOException("Kaldırma kimliği doğrulanamadı.");
                if (admin) { CompatibilityComponents.RemovePrivateFiles(); Shutdown(); return; }
                var start = new System.Diagnostics.ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = true, Verb = "runas" };
                start.ArgumentList.Add("--compat-remove-elevated"); start.ArgumentList.Add(identity.User!.Value);
                using var child = System.Diagnostics.Process.Start(start)!; await child.WaitForExitAsync(); Shutdown(child.ExitCode); return;
            }
            if (e.Args.Length == 2 && e.Args[0] == "--native-session-test")
            {
                try { await NativeSessionTests.RunAsync(e.Args[1]); Shutdown(0); }
                catch (Exception ex) { File.WriteAllText(e.Args[1], ex.ToString()); Shutdown(1); }
                return;
            }
            if (e.Args.Length == 2 && e.Args[0] == "--network-info")
            {
                File.WriteAllText(e.Args[1], System.Text.Json.JsonSerializer.Serialize(LocalNetwork.Capture())); Shutdown(); return;
            }
            if (e.Args.Length == 2 && e.Args[0] == "--update-info")
            {
                File.WriteAllText(e.Args[1], System.Text.Json.JsonSerializer.Serialize(UpdateInstaller.CurrentTarget())); Shutdown(); return;
            }
            if (e.Args.Length == 2 && e.Args[0] == "--test-update-parent")
            {
                using var parentMutex = new Mutex(true, "SilNet.UI", out bool created);
                if (!created) { Shutdown(1); return; }
                File.WriteAllText(e.Args[1], Environment.ProcessId.ToString()); await Task.Delay(4000);
                parentMutex.ReleaseMutex(); Shutdown(); return;
            }
            if (e.Args.Length == 1 && e.Args[0] == "--test-child") { await Task.Delay(60000); Shutdown(); return; }
            if (e.Args.Length >= 2 && e.Args[0] is "--preview-apps" or "--preview-compat-apps")
            {
                Window apps = e.Args[0] == "--preview-compat-apps" ? new CompatibilityAppsWindow(new()) : new AppsWindow(Domains.Defaults); if (e.Args.Length >= 3 && e.Args[2] == "compact") { apps.Width = 540; apps.Height = 640; } apps.Left = -10000; apps.Top = -10000; apps.Show();
                await System.Windows.Threading.Dispatcher.Yield(System.Windows.Threading.DispatcherPriority.ApplicationIdle); apps.UpdateLayout();
                var content = (FrameworkElement)apps.Content; var image = new RenderTargetBitmap((int)content.ActualWidth, (int)content.ActualHeight, 96, 96, PixelFormats.Pbgra32); image.Render(content);
                var png = new PngBitmapEncoder(); png.Frames.Add(BitmapFrame.Create(image)); using (var file = File.Create(e.Args[1])) png.Save(file);
                apps.Close(); Shutdown(); return;
            }
            if (e.Args.Length >= 2 && e.Args[0] is "--preview-setup" or "--preview-warp-setup")
            {
                Window wizard = e.Args[0] == "--preview-warp-setup" ? new WarpSetupWindow(new EngineClient(false)) : new OnboardingWindow(new Settings()); if (wizard is OnboardingWindow onboarding && e.Args.Length >= 3 && int.TryParse(e.Args[2], out int step)) onboarding.ShowPreviewStep(step); wizard.Left = -10000; wizard.Top = -10000; wizard.Show();
                await System.Windows.Threading.Dispatcher.Yield(System.Windows.Threading.DispatcherPriority.ApplicationIdle); wizard.UpdateLayout();
                var content = (FrameworkElement)wizard.Content; var image = new RenderTargetBitmap((int)content.ActualWidth, (int)content.ActualHeight, 96, 96, PixelFormats.Pbgra32); image.Render(content);
                var png = new PngBitmapEncoder(); png.Frames.Add(BitmapFrame.Create(image)); using (var file = File.Create(e.Args[1])) png.Save(file);
                wizard.Close(); Shutdown(); return;
            }
            if (e.Args.Length == 3 && e.Args[0] == "--worker" && int.TryParse(e.Args[2], out int parentId))
            {
                try { await EngineWorker.RunAsync(e.Args[1], parentId); Shutdown(); }
                catch (Exception ex) { AppLog.Write("Worker fatal", ex.ToString()); Shutdown(1); }
                return;
            }
            if (e.Args.Length == 2 && e.Args[0] == "--check-update")
            {
                var release = await Updates.CheckAsync();
                await File.WriteAllTextAsync(e.Args[1], System.Text.Json.JsonSerializer.Serialize(new { current = Updates.CurrentVersion, release }, new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
                Shutdown(); return;
            }
            if (e.Args.Length == 2 && e.Args[0] is "--self-test" or "--elevated-test")
            {
                try { if (e.Args[0] == "--self-test") await SmokeTests.RunAsync(e.Args[1]); else await SmokeTests.ElevatedAsync(e.Args[1]); Shutdown(0); }
                catch (Exception ex) { AppLog.Write("Test", ex.ToString()); File.WriteAllText(e.Args[1], ex.ToString()); Shutdown(1); }
                return;
            }
            if (e.Args.Length == 2 && e.Args[0] == "--ui-test")
            {
                var testWindow = new MainWindow(true) { Left = -10000, Top = -10000, ShowInTaskbar = false };
                MainWindow = testWindow; testWindow.Show();
                try { await UiSmokeTests.RunAsync(testWindow, e.Args[1]); Shutdown(0); }
                catch (Exception ex) { File.WriteAllText(e.Args[1], ex.ToString()); Shutdown(1); }
                return;
            }
            bool preview = e.Args.Length >= 2 && e.Args[0] == "--preview";
            var window = new MainWindow(preview); MainWindow = window;
            if (preview)
            {
                if (e.Args.Contains("compat")) window.PreviewCompatibility(new());
                if (e.Args.Contains("warp")) window.PreviewWarp();
                if (e.Args.Length >= 3) window.ShowPage(e.Args[2]);
                if (e.Args.Length >= 4 && e.Args[3] == "compact") { window.Width = 720; window.Height = 660; }
                window.Left = -10000; window.Top = -10000; window.ShowInTaskbar = false; window.Show();
                await System.Windows.Threading.Dispatcher.Yield(System.Windows.Threading.DispatcherPriority.ApplicationIdle); window.UpdateLayout();
                var content = (FrameworkElement)window.Content;
                var bitmap = new RenderTargetBitmap((int)content.ActualWidth, (int)content.ActualHeight, 96, 96, PixelFormats.Pbgra32); bitmap.Render(content);
                var encoder = new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(bitmap));
                using (var stream = File.Create(e.Args[1])) encoder.Save(stream);
                window.Close(); return;
            }
            instance = new Mutex(true, "SilNet.UI", out bool firstInstance);
            if (!firstInstance) { MessageBox.Show("SilNet zaten açık. Görev çubuğundaki SilNet penceresini kullanabilirsin.", "SilNet"); Shutdown(); return; }
            window.Show();
            if (e.Args.Contains("--updated")) window.ShowUpdateResult(true);
            else if (e.Args.Contains("--update-failed")) window.ShowUpdateResult(false);
        }
        catch (Exception ex) { AppLog.Write("Startup", ex.ToString()); MessageBox.Show("SilNet açılamadı: " + ex.Message + "\n\nGünlük: " + AppLog.DirectoryPath, "SilNet"); Shutdown(1); }
    }
    protected override void OnExit(ExitEventArgs e)
    {
        try { instance?.ReleaseMutex(); } catch { } instance?.Dispose();
        AppLog.Suppress = true;
        if (CleanupUserData) { try { if (Directory.Exists(Settings.DirectoryPath)) Directory.Delete(Settings.DirectoryPath, true); } catch { } }
        if (PendingUninstaller is not null && File.Exists(PendingUninstaller)) { try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(PendingUninstaller) { UseShellExecute = true }); } catch { } }
        base.OnExit(e);
    }
}
