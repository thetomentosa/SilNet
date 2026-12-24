using System.IO;
using System.Text.Json;

namespace SilNet;
internal static class WarpTests
{
    private sealed class FakeCli : IWarpCli
    {
        internal string Mode = "doh", Protocol = "wireguard", Options = "h2-only", State = "Disconnected", Organization = "";
        internal bool Connected, FailAll, FailUdp, HideOptionsOnWireGuard;
        internal Action? OnConnect;
        internal List<string> Calls = [];
        public Task<JsonElement> RunAsync(string[] args, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested(); string command = string.Join(' ', args); Calls.Add(command);
            object data = new { success = true };
            switch (args)
            {
                case ["registration", "organization"]: data = new { organization = Organization }; break;
                case ["status"]: data = new { status = Connected ? FailAll || FailUdp && Options != "h2-only" ? "Unable" : "Connected" : State }; break;
                case ["settings", "list"]:
                    var values = new Dictionary<string, object> { ["operation_mode"] = Mode, ["warp_tunnel_protocol"] = Protocol, ["always_on"] = false, ["switch_locked"] = false };
                    if (!(Protocol == "wireguard" && HideOptionsOnWireGuard)) values["masque_http_version"] = Options switch { "h2-only" => "MASQUE (HTTP/2)", "h3-only" => "MASQUE (HTTP/3)", _ => "MASQUE (HTTP/3 with HTTP/2 fallback)" };
                    data = new { settings = values, sources = new { warp_tunnel_protocol = "consumer_overrides", masque_http_version = "user_set" } }; break;
                case ["mode", var mode]: Mode = mode; break;
                case ["tunnel", "protocol", "set", var protocol]: Protocol = protocol.ToLowerInvariant(); break;
                case ["tunnel", "protocol", "reset"]: Protocol = "masque"; break;
                case ["tunnel", "masque-options", "set", var options]: Options = options; break;
                case ["tunnel", "masque-options", "reset"]: Options = "h3-with-h2-fallback"; break;
                case ["connect"]: Connected = true; OnConnect?.Invoke(); break;
                case ["disconnect"]: Connected = false; break;
            }
            return Task.FromResult(JsonSerializer.SerializeToElement(data));
        }
    }
    internal static async Task RunAsync(List<string> checks)
    {
        void Check(bool ok, string label) { if (!ok) throw new IOException("FAIL: " + label); checks.Add("PASS: " + label); }
        WarpController Controller(FakeCli cli, Func<CancellationToken, Task<string>>? verify = null) => new(cli, verify ?? (_ => Task.FromResult("FRA")), _ => { }, _ => { }, polls: 3, pause: _ => Task.CompletedTask);
        Check(new Settings().UseWarp && JsonSerializer.Deserialize<Settings>("{\"ProfileId\":\"overlap\"}")!.UseWarp, "Yeni ve eski ayarlarda WARP varsayılan seçenek olur; önceki DPI tercihleri korunur");
        Check(WarpComponents.Trusted(WarpComponents.Package.Url) && !WarpComponents.Trusted(new("https://downloads.cloudflareclient.com.evil.example/file")) && !WarpComponents.Trusted(new("http://downloads.cloudflareclient.com/file")), "WARP indiricisi yalnız resmî HTTPS alan adını kabul eder");
        Check(WarpSession.TraceLocation("warp=on\ncolo=FRA\nip=198.51.100.1") == "FRA" && WarpSession.TraceLocation("warp=plus\ncolo=IST") == "IST", "Gerçek WARP trace yanıtı doğrulanır; IP bilgisi sonuçta tutulmaz");
        foreach (string invalid in new[] { "warp=off\ncolo=FRA", "status=Connected\nWARP=on", new string('x', 16385) })
        {
            bool rejected = false; try { WarpSession.TraceLocation(invalid); } catch (IOException) { rejected = true; }
            Check(rejected, "Tünelsiz/geçersiz HTTPS doğrulama yanıtı reddedilir");
        }
        var consent = new FakeCli(); bool blocked = false;
        try { await Controller(consent).ConnectAsync(false, default); } catch (IOException) { blocked = true; }
        Check(blocked && consent.Calls.Count == 0, "İlk kullanım onayı olmadan Cloudflare komutu veya kayıt isteği yapılmaz");
        foreach (var cli in new[] { new FakeCli { Organization = "company" }, new FakeCli { State = "Connected" } })
        {
            blocked = false; try { await Controller(cli).ConnectAsync(true, default); } catch (IOException) { blocked = true; }
            Check(blocked && !cli.Calls.Contains("disconnect") && !cli.Calls.Any(c => c.StartsWith("mode ")), "Kurumsal veya önceden bağlı WARP kaydı değiştirilmez");
        }
        var primary = new FakeCli(); var controller = Controller(primary);
        var info = await controller.ConnectAsync(true, default);
        Check(info.Verified && primary.Mode == "warp" && primary.Protocol == "masque" && primary.Options == "h3-with-h2-fallback", "Bağlan, MASQUE ile tam tünel kurar ve HTTPS üzerinden doğrular");
        await controller.StopAsync();
        Check(!primary.Connected && primary.Mode == "doh" && primary.Protocol == "wireguard" && primary.Options == "h2-only" && controller.Ownership is null, "Durdur yalnız SilNet oturumunu kapatır ve önceki mod/protokol tercihlerini geri yükler");
        var fallback = new FakeCli { FailUdp = true }; controller = Controller(fallback);
        info = await controller.ConnectAsync(true, default);
        Check(info.Verified && info.Protocol.Contains("HTTPS/TCP") && fallback.Calls.Contains("tunnel masque-options set h2-only"), "İlk yöntem başarısızsa resmî HTTPS/TCP yöntemi denenip yeniden doğrulanır");
        await controller.StopAsync();
        var failure = new FakeCli { FailAll = true, HideOptionsOnWireGuard = true }; controller = Controller(failure);
        blocked = false; try { await controller.ConnectAsync(true, default); } catch (IOException) { blocked = true; }
        Check(blocked && !failure.Connected && failure.Mode == "doh" && failure.Protocol == "wireguard" && failure.Options == "h2-only", "Bütün yöntemler başarısızsa sahte başarı gösterilmez ve tercihler geri yüklenir");
        using var cancel = new CancellationTokenSource(); var cancelled = new FakeCli { OnConnect = cancel.Cancel }; controller = Controller(cancelled);
        blocked = false; try { await controller.ConnectAsync(true, cancel.Token); } catch (OperationCanceledException) { blocked = true; }
        Check(blocked && !cancelled.Connected && cancelled.Mode == "doh", "İptal, başlatılmakta olan tüneli kapatıp önceki tercihlere döner");
        var edited = new FakeCli(); controller = Controller(edited); await controller.ConnectAsync(true, default); edited.Mode = "proxy"; await controller.StopAsync();
        Check(edited.Mode == "proxy", "Resmî uygulamada sonradan değiştirilen modun üzerine yazılmaz");
        var crashed = new FakeCli { Mode = "warp", Protocol = "masque", Options = "h2-only", Connected = true };
        controller = Controller(crashed);
        await controller.RecoverAsync(new(new("doh", "wireguard", true, "h3-only", true), "warp", "masque", "h2-only", true, true, true));
        Check(!crashed.Connected && crashed.Mode == "doh" && crashed.Protocol == "wireguard" && crashed.Options == "h3-only", "Yarım kalan oturum kaydı bağlantıyı kapatıp önceki tercihleri kurtarır");
        int verified = 0; var roaming = new FakeCli(); controller = Controller(roaming, _ => { verified++; return Task.FromResult("FRA"); });
        await controller.ConnectAsync(true, default); await controller.HealthAsync(default, force: true); await controller.StopAsync();
        Check(verified == 2, "Ağ değişiminde WARP erişimi önbelleğe güvenmeden tekrar doğrulanır");
        using var status = JsonDocument.Parse("{\"status\":\"Disconnected\"}");
        Check(WarpController.Status(status.RootElement) == "Disconnected", "Disconnected durumu Connected olarak yorumlanmaz");
        blocked = false; try { Authenticode.AssertCloudflare(Environment.ProcessPath!); } catch (IOException) { blocked = true; }
        Check(blocked, "İmzasız veya Cloudflare dışı program WARP istemcisi kabul edilmez");
    }
}
