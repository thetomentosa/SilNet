using System.IO;
using System.Security.Principal;
using System.Text.Json;

namespace SilNet;
internal static class NativeSessionTests
{
    internal static async Task RunAsync(string destination)
    {
        if (Environment.GetEnvironmentVariable("GITHUB_ACTIONS") != "true") throw new InvalidOperationException("Bu sürücü oturum testi yalnızca geçici CI makinesinde çalışır.");
        var checks = new List<string>();
        void Check(bool valid, string label) { if (!valid) throw new Exception("FAIL: " + label); checks.Add("PASS: " + label); }
        if (!new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator))
            checks.Add("SKIP: CI makinesinde sürücü yükleme yetkisi yok.");
        else
        {
            await using var engine = new EngineClient(false);
            await engine.StartDnsAsync(["silnet-test.invalid"]);
            string dnsOnlyId = engine.DnsSessionId;
            Check(engine.Running && engine.DnsOnly && dnsOnlyId.Length > 0, "Yalnız DNS oturumu DPI alt süreci olmadan başlatılır");
            await engine.PauseAsync();
            await engine.StartAsync("overlap", ["silnet-test.invalid"]);
            Check(!engine.DnsOnly && engine.DnsSessionId == dnsOnlyId, "DNS aşamasından DPI aşamasına geçerken DNS korunur");
            string original = engine.DnsSessionId;
            Check(original.Length > 0 && engine.Running, "Gerçek WinDivert DNS oturumu ve motor başlatıldı");
            await engine.PauseAsync(); Check(!engine.Running && engine.DnsSessionId == original, "Pause gerçek DNS oturumunu korur ve yalnız motoru durdurur");
            await engine.StartAsync("split", ["silnet-test.invalid"]);
            Check(engine.Running && engine.DnsSessionId == original, "Gerçek profil değişiminde aynı DNS oturumu yeniden kullanılır");
            await engine.PauseAsync(); await engine.StartAsync("split", ["silnet-other.invalid"]);
            Check(engine.DnsSessionId.Length > 0 && engine.DnsSessionId != original, "Hedef değişiminde gerçek DNS oturumu yenilenir");
            await engine.StopAsync(); Check(!engine.Running && engine.DnsSessionId.Length == 0, "Tam durdurma gerçek motoru ve DNS oturumunu sonlandırır");
        }
        await File.WriteAllTextAsync(destination, JsonSerializer.Serialize(checks, new JsonSerializerOptions { WriteIndented = true }));
    }
}
