using System.Diagnostics;
using System.IO;
using System.Security.Principal;
using System.Text.Json;

namespace SilNet;
internal static class CompatibilityIntegrationTests
{
    internal static async Task RunAsync(string destination)
    {
        if (Environment.GetEnvironmentVariable("GITHUB_ACTIONS") != "true" || !new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator)) throw new InvalidOperationException("Bu sürücü testi yalnızca geçici, yönetici yetkili CI makinesinde çalışır.");
        var results = new List<string>();
        void Check(bool ok, string label) { if (!ok) throw new Exception("FAIL: " + label); results.Add("PASS: " + label); }
        string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string discordRoot = Path.Combine(local, "Discord");
        if (Directory.Exists(discordRoot)) throw new IOException("Mevcut Discord kurulumu test için kullanılmaz.");
        string fake = Path.Combine(discordRoot, "app-silnet-ci"); Directory.CreateDirectory(fake);
        string other = Path.Combine(Path.GetDirectoryName(destination)!, "remote-play-fixture"); Directory.CreateDirectory(other);
        string discord = Path.Combine(fake, "Discord.exe"), remote = Path.Combine(other, "RemotePlay.exe");
        File.Copy(Environment.ProcessPath!, discord); File.Copy(Environment.ProcessPath!, remote);
        try
        {
            string id = await CompatibilityComponents.DownloadAsync(new Progress<(string Text, double Percent)>(p => { }), default);
            await CompatibilityComponents.InstallAsync(id, text => results.Add(text));
            Check(CompatibilityComponents.Ready, "Doğrulanmış paketlerle otomatik Windows Packet Filter, VC++, ByeDPI ve ProxiFyre kurulumu");
            using var session = new CompatibilitySession(); await session.StartAsync(text => results.Add(text), ciIgnoreRestart: true);
            async Task Probe(string exe, string report)
            {
                var info = new ProcessStartInfo(exe) { UseShellExecute = false, CreateNoWindow = true };
                info.ArgumentList.Add("--compat-route-probe"); info.ArgumentList.Add(report);
                using var child = Process.Start(info)!; await child.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(35));
                if (child.ExitCode != 0) throw new IOException("Yönlendirme denemesi başarısız: " + File.ReadAllText(report));
            }
            long before = session.Connections;
            await Probe(discord, Path.Combine(other, "discord.json"));
            Check(session.Connections > before, "Discord.exe gerçek NDIS uygulama kuralıyla yerel proxy'den geçer");
            long routed = session.Connections;
            await Probe(remote, Path.Combine(other, "remote.json"));
            Check(session.Connections == routed, "RemotePlay.exe aynı HTTPS hedefinde normal bağlantıyı kullanır; proxy'ye girmez");
            Check(!Process.GetProcessesByName("winws2").Any() && !Process.GetProcessesByName("goodbyedpi").Any(), "Uyumluluk oturumunda WinDivert motoru çalıştırılmaz");
        }
        catch (Exception ex) { results.Add(ex.ToString()); throw; }
        finally
        {
            // Fixtures are fixed CI-only paths created above; do not touch any real Discord directory.
            File.Delete(discord); Directory.Delete(fake); Directory.Delete(discordRoot);
            await File.WriteAllTextAsync(destination, JsonSerializer.Serialize(results, new JsonSerializerOptions { WriteIndented = true }));
        }
    }
    internal static async Task RouteProbeAsync(string destination)
    {
        try
        {
            using var client = new System.Net.Http.HttpClient(new System.Net.Http.HttpClientHandler { UseProxy = false, AllowAutoRedirect = false }) { Timeout = TimeSpan.FromSeconds(25) };
            client.DefaultRequestHeaders.UserAgent.ParseAdd("SilNet-compatibility-CI");
            using var response = await client.GetAsync("https://api.github.com/repos/thetomentosa/SilNet", System.Net.Http.HttpCompletionOption.ResponseHeadersRead);
            await File.WriteAllTextAsync(destination, "HTTPS response: " + (int)response.StatusCode);
        }
        catch (Exception ex) { await File.WriteAllTextAsync(destination, ex.ToString()); throw; }
    }
}
