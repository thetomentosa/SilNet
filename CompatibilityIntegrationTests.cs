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
        CompatibilitySession? active = null;
        void Check(bool ok, string label) { if (!ok) throw new Exception("FAIL: " + label); results.Add("PASS: " + label); }
        string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string discordRoot = Path.Combine(local, "Discord");
        string robloxRoot = Path.Combine(local, "Roblox");
        if (Directory.Exists(discordRoot) || Directory.Exists(robloxRoot)) throw new IOException("Mevcut Discord/Roblox kurulumu test için kullanılmaz.");
        string fake = Path.Combine(discordRoot, "app-silnet-ci"); Directory.CreateDirectory(fake);
        string robloxVersion = Path.Combine(robloxRoot, "Versions", "version-silnet-ci"); Directory.CreateDirectory(robloxVersion);
        string other = Path.Combine(Path.GetDirectoryName(destination)!, "remote-play-fixture"); Directory.CreateDirectory(other);
        string discord = Path.Combine(fake, "Discord.exe"), remote = Path.Combine(other, "RemotePlay.exe"), game = Path.Combine(other, "SampleGame.exe");
        string roblox = Path.Combine(robloxVersion, "RobloxPlayerBeta.exe"), selected = Path.Combine(other, "SelectedGame.exe");
        File.Copy(Environment.ProcessPath!, discord); File.Copy(Environment.ProcessPath!, remote); File.Copy(Environment.ProcessPath!, game);
        File.Copy(Environment.ProcessPath!, roblox); File.Copy(Environment.ProcessPath!, selected);
        try
        {
            string id = await CompatibilityComponents.DownloadAsync(new Progress<(string Text, double Percent)>(p => { }), default);
            await CompatibilityComponents.InstallAsync(id, text => results.Add(text));
            Check(CompatibilityComponents.Ready, "Doğrulanmış paketlerle otomatik Windows Packet Filter, VC++, ByeDPI ve ProxiFyre kurulumu");
            await ProbeDirectBaseline();
            using var session = new CompatibilitySession(); active = session; await session.StartAsync(text => results.Add(text), ciIgnoreRestart: true, options: new() { Executables = [selected] });
            dynamic policy = Activator.CreateInstance(Type.GetTypeFromProgID("HNetCfg.FwPolicy2")!)!;
            dynamic rule = policy.Rules.Item(CompatibilityFirewall.RuleName);
            Check(rule.Protocol == 6 && rule.LocalPorts != "*" && rule.ApplicationName == Path.Combine(CompatibilityComponents.Root, "proxifyre", "ProxiFyre.exe"), "Güvenlik duvarı izni yalnız doğrulanmış ProxiFyre dosyasına ve oturum TCP portlarına ait");
            async Task Probe(string exe, string report, bool sni = false, bool robloxSni = false)
            {
                var info = new ProcessStartInfo(exe) { UseShellExecute = false, CreateNoWindow = true };
                info.ArgumentList.Add(robloxSni ? "--compat-roblox-sni-probe" : sni ? "--compat-sni-probe" : "--compat-route-probe"); info.ArgumentList.Add(report);
                using var child = Process.Start(info)!; await child.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(35));
                results.Add(session.ProbeStatus);
                if (child.ExitCode != 0) throw new IOException("Yönlendirme denemesi başarısız: " + File.ReadAllText(report));
            }
            long before = session.Connections;
            await Probe(discord, Path.Combine(other, "discord.json"));
            Check(session.Connections > before, "Discord.exe gerçek NDIS uygulama kuralıyla yerel proxy'den geçer");
            before = session.Connections;
            await Probe(roblox, Path.Combine(other, "roblox.json"));
            Check(session.Connections > before, "RobloxPlayerBeta.exe sürüm klasörü kuralıyla proxy'den geçer");
            before = session.Connections;
            await Probe(selected, Path.Combine(other, "selected-game.json"));
            Check(session.Connections > before, "Elle seçilmiş oyun yalnız kendi dosya yoluyla yönlendirilir");
            long routed = session.Connections;
            await Probe(remote, Path.Combine(other, "remote.json"));
            Check(session.Connections == routed, "RemotePlay.exe aynı HTTPS hedefinde normal bağlantıyı kullanır; proxy'ye girmez");
            await Probe(game, Path.Combine(other, "game.json"));
            Check(session.Connections == routed, "Özel dışlama listesinde olmayan oyun süreci de doğrudan bağlanır; genel yönlendirme yok");
            await Probe(discord, Path.Combine(other, "discord-sni.json"), sni: true);
            Check(session.Connections > routed, "Discord ClientHello adıyla uygulama içi şifreli DNS yönlendirmesi; normal TLS sertifika doğrulaması korunur");
            before = session.Connections;
            await Probe(roblox, Path.Combine(other, "roblox-sni.json"), robloxSni: true);
            Check(session.Connections > before, "Roblox giriş/güncelleme alan adı uygulama içi şifreli DNS ile çözülür; normal TLS doğrulaması korunur");
            Check(!Process.GetProcessesByName("winws2").Any() && !Process.GetProcessesByName("goodbyedpi").Any(), "Uyumluluk oturumunda WinDivert motoru çalıştırılmaz");
            session.Dispose();
            bool removed = false;
            try { _ = policy.Rules.Item(CompatibilityFirewall.RuleName); }
            catch (Exception ex) when (ex.HResult == unchecked((int)0x80070002)) { removed = true; }
            Check(removed, "Durdur, oturumun güvenlik duvarı iznini kaldırır");
            using var discordSession = new CompatibilitySession();
            await discordSession.StartAsync(text => results.Add(text), ciIgnoreRestart: true, options: new() { Roblox = false });
            await Probe(roblox, Path.Combine(other, "roblox-not-selected.json"));
            Check(discordSession.Connections == 0, "Roblox seçimi kaldırıldığında Roblox doğrudan bağlanır");
        }
        catch (Exception ex)
        {
            results.Add(active?.ProbeStatus ?? "session not created");
            string logs = Path.Combine(CompatibilityComponents.Root, "proxifyre", "logs");
            if (Directory.Exists(logs))
                foreach (var file in Directory.GetFiles(logs, "*.txt", SearchOption.AllDirectories))
                    results.AddRange(File.ReadAllLines(file).TakeLast(40).Where(line => !line.Contains("password", StringComparison.OrdinalIgnoreCase) && !line.Contains("username", StringComparison.OrdinalIgnoreCase)));
            results.Add(ex.ToString()); throw;
        }
        finally
        {
            // Fixtures are fixed CI-only paths created above; do not touch any real Discord directory.
            File.Delete(discord); Directory.Delete(fake); Directory.Delete(discordRoot);
            File.Delete(roblox); Directory.Delete(robloxVersion); Directory.Delete(Path.GetDirectoryName(robloxVersion)!); Directory.Delete(robloxRoot);
            await File.WriteAllTextAsync(destination, JsonSerializer.Serialize(results, new JsonSerializerOptions { WriteIndented = true }));
        }
    }
    private static async Task ProbeDirectBaseline()
    {
        using var client = new System.Net.Http.HttpClient(new System.Net.Http.HttpClientHandler { UseProxy = false }) { Timeout = TimeSpan.FromSeconds(20) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("SilNet-compatibility-CI");
        // Installing an NDIS filter rebinds the virtual NIC. Wait for ordinary
        // networking to recover before attributing an outage to proxy routing.
        for (int attempt = 0; ; attempt++)
        {
            try { using var response = await client.GetAsync("https://api.github.com/repos/thetomentosa/SilNet"); return; }
            catch (Exception ex) when (attempt < 11 && ex is System.Net.Http.HttpRequestException or TaskCanceledException) { await Task.Delay(5000); }
        }
    }
    internal static async Task RouteProbeAsync(string destination, bool sni = false, bool roblox = false)
    {
        try
        {
            var handler = new System.Net.Http.SocketsHttpHandler { UseProxy = false, AllowAutoRedirect = false };
            if (sni || roblox)
                handler.ConnectCallback = async (_, ct) =>
                {
                    var socket = new System.Net.Sockets.Socket(System.Net.Sockets.AddressFamily.InterNetwork, System.Net.Sockets.SocketType.Stream, System.Net.Sockets.ProtocolType.Tcp);
                    try { await socket.ConnectAsync(new System.Net.IPEndPoint(System.Net.IPAddress.Parse("203.0.113.9"), 443), ct); return new System.Net.Sockets.NetworkStream(socket, true); }
                    catch { socket.Dispose(); throw; }
                };
            using var client = new System.Net.Http.HttpClient(handler) { Timeout = TimeSpan.FromSeconds(25) };
            client.DefaultRequestHeaders.UserAgent.ParseAdd("SilNet-compatibility-CI");
            using var response = await client.GetAsync(roblox ? "https://clientsettingscdn.roblox.com/v2/client-version/WindowsPlayer" : sni ? "https://discord.com/api/v10/gateway" : "https://api.github.com/repos/thetomentosa/SilNet", System.Net.Http.HttpCompletionOption.ResponseHeadersRead);
            await File.WriteAllTextAsync(destination, "HTTPS response: " + (int)response.StatusCode);
        }
        catch (Exception ex) { await File.WriteAllTextAsync(destination, ex.ToString()); throw; }
    }
}
