using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Security.Principal;
using System.Text.Json;

namespace SilNet;
internal static class WarpIntegrationTests
{
    internal static async Task RunAsync(string destination)
    {
        if (Environment.GetEnvironmentVariable("GITHUB_ACTIONS") != "true" || !Environment.UserName.Equals("runneradmin", StringComparison.OrdinalIgnoreCase) || !new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator)) throw new IOException("Gerçek WARP testi yalnız geçici GitHub Windows makinesinde çalışır.");
        if (WarpComponents.Installed || Directory.Exists(CompatibilityComponents.Root)) throw new IOException("Mevcut WARP veya SilNet bileşenleri test için değiştirilmez.");
        var checks = new List<string>();
        void Check(bool valid, string label) { if (!valid) throw new IOException("FAIL: " + label); checks.Add("PASS: " + label); }
        bool installed = false;
        var cli = new WarpCli();
        try
        {
            string id = await WarpComponents.DownloadAsync(null, default);
            await WarpComponents.InstallAsync(id, text => checks.Add(text)); installed = true;
            Check(WarpComponents.Ready, "Resmî sabit WARP MSI ve CLI SHA-256 / Windows yayıncı imzasıyla doğrulanarak kurulur");
            var before = WarpPreferences.Parse(await cli.RunAsync(["settings", "list"], default));
            using (var session = new WarpSession(text => checks.Add(text)))
            {
                var info = await session.ConnectAsync(true);
                Check(info.Verified && info.State == "Connected", "Gerçek WARP bağlantısı Cloudflare HTTPS trace warp=on ile doğrulanır: " + info.Protocol);
                var health = await session.HealthAsync(); Check(health.Verified, "Canlı istemci durum ve erişim doğrulaması çalışır");
                using var http = new HttpClient(new HttpClientHandler { UseProxy = false, AllowAutoRedirect = false }) { Timeout = TimeSpan.FromSeconds(20) };
                http.DefaultRequestHeaders.UserAgent.ParseAdd("SilNet-WARP-CI");
                foreach (string host in new[] { "discord.com", "roblox.com" })
                {
                    using var response = await http.GetAsync("https://" + host, HttpCompletionOption.ResponseHeadersRead);
                    Check((int)response.StatusCode >= 100, "Gerçek tünelden HTTPS sunucu yanıtı alınır: " + host);
                }
                Check(!Process.GetProcessesByName("winws2").Any() && !Process.GetProcessesByName("ProxiFyre").Any(), "WARP bağlantısında DPI / ProxiFyre motoru başlatılmaz");
            }
            Check(WarpController.Status(await cli.RunAsync(["status"], default)) == "Disconnected", "Durdur gerçek WARP hizmetinin bağlantısını kapatır");
            var after = WarpPreferences.Parse(await cli.RunAsync(["settings", "list"], default));
            Check(before.Mode == after.Mode && before.Protocol == after.Protocol, "Gerçek istemcinin önceki mod ve protokol tercihleri korunur");
            Check(!File.Exists(Path.Combine(CompatibilityComponents.Root, "warp-session.json")), "Temiz durdurma kurtarma kaydını kaldırır");
            string ready = Path.Combine(Path.GetDirectoryName(destination)!, "warp-owner-ready.txt");
            var childInfo = new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = false, CreateNoWindow = true };
            childInfo.ArgumentList.Add("--warp-ci-owner"); childInfo.ArgumentList.Add(ready);
            using (var owner = Process.Start(childInfo)!)
            {
                try
                {
                    for (int attempt = 0; attempt < 180 && !File.Exists(ready) && !owner.HasExited; attempt++) await Task.Delay(500);
                    Check(File.Exists(ready) && File.ReadAllText(ready) == "ready" && !owner.HasExited, "Gerçek alt süreç WARP oturumunu ve kurtarma kaydını oluşturur");
                    owner.Kill(true); await owner.WaitForExitAsync();
                    await WarpSession.RecoverForCleanupAsync();
                    Check(WarpController.Status(await cli.RunAsync(["status"], default)) == "Disconnected" && !File.Exists(Path.Combine(CompatibilityComponents.Root, "warp-session.json")), "Ani süreç kapanışından sonra gerçek tünel ve önceki tercihler kurtarılır");
                }
                finally { try { if (!owner.HasExited) { owner.Kill(true); await owner.WaitForExitAsync(); } } catch { } }
            }
            await using var engine = new EngineClient(false);
            using var cancel = new CancellationTokenSource(TimeSpan.FromSeconds(60));
            engine.Log += text => { if (text.Contains("bağlantısı deneniyor", StringComparison.Ordinal)) cancel.Cancel(); };
            bool cancelled = false;
            try { await engine.StartWarpAsync(true, cancel.Token); } catch (OperationCanceledException) { cancelled = true; }
            await engine.StopAsync();
            Check(cancelled && WarpController.Status(await cli.RunAsync(["status"], default)) == "Disconnected", "IPC üzerinden başlatma iptali gerçek WARP bağlantısını açık bırakmaz");
        }
        catch (Exception ex) { checks.Add(ex.ToString()); throw; }
        finally
        {
            if (installed || WarpComponents.Installed)
            {
                try { await cli.RunAsync(["disconnect"], default); await cli.RunAsync(["registration", "delete"], default); } catch { }
                var info = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "msiexec.exe")) { UseShellExecute = false, CreateNoWindow = true };
                foreach (string arg in new[] { "/x", "{31CF6907-3DED-4731-9932-37251AB4FAB4}", "/qn", "/norestart" }) info.ArgumentList.Add(arg);
                using var uninstall = Process.Start(info)!; await uninstall.WaitForExitAsync().WaitAsync(TimeSpan.FromMinutes(3));
                Check(uninstall.ExitCode is 0 or 3010, "Yalnız CI testinin kurduğu WARP istemcisi test sonunda kaldırılır");
                CompatibilityComponents.RemovePrivateFiles();
            }
            await File.WriteAllTextAsync(destination, JsonSerializer.Serialize(checks, new JsonSerializerOptions { WriteIndented = true }));
        }
    }
    internal static async Task HoldSessionAsync(string ready)
    {
        if (Environment.GetEnvironmentVariable("GITHUB_ACTIONS") != "true" || !Environment.UserName.Equals("runneradmin", StringComparison.OrdinalIgnoreCase)) throw new IOException("Yalnız geçici CI makinesinde çalışır.");
        using var session = new WarpSession(_ => { }); await session.ConnectAsync(true);
        await File.WriteAllTextAsync(ready, "ready"); await Task.Delay(TimeSpan.FromMinutes(2));
    }
}
