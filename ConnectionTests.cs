using System.IO;
using System.Windows.Threading;

namespace SilNet;
internal static class ConnectionTests
{
    private sealed class Resource : IDisposable { public int Disposals; public void Dispose() => Disposals++; }
    internal static async Task RunAsync(List<string> checks)
    {
        void Check(bool valid, string label) { if (!valid) throw new Exception("FAIL: " + label); checks.Add("PASS: " + label); }
        var all = TargetService.TestTargets(TargetService.All.SelectMany(x => x.Hosts).Append("private.example.com").ToArray());
        Check(all.Length == 15 && TargetService.All.All(s => all.Any(t => t.Name == s.Name)) && all.Any(t => t.Host == "private.example.com"), "14 uygulamanın tamamı ve özel alan adı test kapsamındadır");
        Check(TargetService.TestTargets(["discord.com", "youtube.com"]).Length == 2, "Discord seçilince YouTube testten düşmez");
        Check(Diagnostics.ProbeUri("roblox.com").Host == "clientsettingscdn.roblox.com" && Diagnostics.ProbeUri("discord.com").AbsolutePath == "/api/v10/gateway", "Roblox istemci sürümü ve Discord gateway API hedefleri seçilir");
        Check(Diagnostics.ValidServiceBody("discord.com", "{\"url\":\"wss://gateway.discord.gg\"}") && !Diagnostics.ValidServiceBody("discord.com", "<html>blocked</html>"), "Discord HTML engel sayfası API başarısı sayılmaz");
        Check(Diagnostics.ValidServiceBody("roblox.com", "{\"clientVersionUpload\":\"version-example\"}") && !Diagnostics.ValidServiceBody("roblox.com", "{}"), "Roblox API başarısı beklenen istemci alanını gerektirir");
        var migrated = System.Text.Json.JsonSerializer.Deserialize<Settings>("{\"UseWarp\":true,\"CompatibilityMode\":true,\"ProviderId\":\"turknet\",\"Hosts\":[\"roblox.com\"]}")!;
        string migratedJson = System.Text.Json.JsonSerializer.Serialize(migrated);
        Check(migrated.Hosts.SequenceEqual(["roblox.com"]) && !migratedJson.Contains("UseWarp") && !migratedJson.Contains("CompatibilityMode"), "Eski harici motor tercihleri kaldırılır; kullanıcının hedefleri korunur");
        int active = 0, peak = 0, count = 0;
        var results = await Diagnostics.ProbeManyAsync(all.Select(x => x.Host).ToArray(), default, probe: async (host, ct) =>
        {
            int current = Interlocked.Increment(ref active); peak = Math.Max(peak, current); Interlocked.Increment(ref count);
            try { await Task.Delay(10, ct); return new(host, true, "OK", 10); }
            finally { Interlocked.Decrement(ref active); }
        });
        Check(count == 15 && results.Length == 15 && peak is > 1 and <= 4, "Tüm hedefler en fazla dört eşzamanlı istekle tamamlanır");
        using (var cancel = new CancellationTokenSource(30))
        {
            bool cancelled = false;
            try { await Diagnostics.ProbeManyAsync(all.Select(x => x.Host).ToArray(), cancel.Token, probe: async (host, ct) => { await Task.Delay(5000, ct); return new(host, true, "OK", 0); }); }
            catch (OperationCanceledException) { cancelled = true; }
            Check(cancelled, "İptal, çalışan ve kuyruktaki bağlantı testlerini durdurur");
        }
        ProbeResult Good(string host) => new(host, true, "HTTPS", 1, 1, 200);
        ProbeResult Bad(string host) => new(host, false, "DNS çözümlenemedi", 1);
        ProbeResult Denied(string host) => new(host, false, "HTTP 403", 1, 1, 403);
        Check(Denied("a.example").TransportReachable && !Denied("a.example").Success, "HTTP 403 ağ erişimi ile uygulama erişimini ayrı tutar");
        bool dnsActive = false; int dpiStarts = 0;
        var dnsWin = await ConnectionSearch.RunAsync(["a.example"], ["overlap"], (hosts, _) => Task.FromResult(hosts.Select(h => dnsActive ? Good(h) : Bad(h)).ToArray()),
            (_, _) => { dpiStarts++; return Task.CompletedTask; }, () => Task.CompletedTask, () => Task.CompletedTask, _ => { }, true, default,
            () => { dnsActive = true; return Task.CompletedTask; });
        Check(dnsWin.DnsOnly && dpiStarts == 0 && dnsWin.Results.All(x => x.Success), "DNS yeterliyse DPI profili hiç çalıştırılmaz");
        dnsActive = false;
        var alreadyOpen = await ConnectionSearch.RunAsync(["a.example"], ["overlap"], (hosts, _) => Task.FromResult(hosts.Select(Good).ToArray()),
            (_, _) => Task.CompletedTask, () => Task.CompletedTask, () => Task.CompletedTask, _ => { }, true, default,
            () => { dnsActive = true; return Task.CompletedTask; });
        Check(alreadyOpen.Direct && !dnsActive, "Doğrudan erişim varken DNS sürücüsü başlatılmaz");
        int starts = 0, pauses = 0, stops = 0; string profile = ""; var calls = new List<string[]>();
        async Task Start(string id, CancellationToken ct) { ct.ThrowIfCancellationRequested(); profile = id; starts++; await Task.CompletedTask; }
        Task Pause() { pauses++; return Task.CompletedTask; }
        Task Stop() { stops++; return Task.CompletedTask; }
        var direct = await ConnectionSearch.RunAsync(["a.example"], ["overlap"], (hosts, _) => Task.FromResult(hosts.Select(Denied).ToArray()), Start, Pause, Stop, _ => { }, true, default);
        Check(starts == 0 && direct.Direct && !direct.Results.All(x => x.Success), "Sunucunun 403 yanıtı için gereksiz DPI profili başlatılmaz");
        var win = await ConnectionSearch.RunAsync(["a.example", "b.example", "c.example"], ["overlap", "split"], (hosts, _) =>
        {
            calls.Add(hosts);
            return Task.FromResult(hosts.Select(h => calls.Count == 1 && h == "b.example" ? Bad(h) : Good(h)).ToArray());
        }, Start, Pause, Stop, _ => { }, true, default);
        Check(win.ProfileId == "overlap" && calls.Select(x => x.Length).SequenceEqual([3, 1, 3]), "Profil testinde yalnız başarısız hedef denenir; kazanan yöntem tüm hedeflerde tekrar doğrulanır");
        starts = pauses = stops = 0; calls.Clear();
        var regression = await ConnectionSearch.RunAsync(["a.example", "b.example"], ["overlap", "split"], (hosts, _) =>
        {
            calls.Add(hosts);
            return Task.FromResult(hosts.Select(h => calls.Count == 1 ? (h == "b.example" ? Bad(h) : Good(h)) : profile == "overlap" && h == "a.example" ? Bad(h) : Good(h)).ToArray());
        }, Start, Pause, Stop, _ => { }, true, default);
        Check(regression.ProfileId == "split" && pauses == 1 && regression.Results.All(x => x.Success), "Önceden çalışan hedefi bozan profil tam başarı sayılmaz; sonraki yöntem denenir");
        starts = pauses = stops = 0; calls.Clear();
        var partial = await ConnectionSearch.RunAsync(["a.example", "b.example", "c.example"], ["overlap", "split"], (hosts, _) =>
        {
            calls.Add(hosts);
            return Task.FromResult(hosts.Select(h => h == "a.example" || (calls.Count > 1 && profile == "overlap" && h == "b.example") ? Good(h) : Bad(h)).ToArray());
        }, Start, Pause, Stop, _ => { }, true, default);
        Check(partial.ProfileId == "overlap" && partial.Results.Count(x => x.Success) == 2 && calls[^1].Length == 3, "Kısmi en iyi yöntem yeniden tam test edilir; eksik erişim tam başarı sayılmaz");
        stops = 0;
        using (var cancel = new CancellationTokenSource())
        {
            bool cancelled = false;
            try
            {
                await ConnectionSearch.RunAsync(["a.example"], ["overlap"], (hosts, ct) =>
                { if (starts > 0) ct.ThrowIfCancellationRequested(); return Task.FromResult(hosts.Select(Bad).ToArray()); },
                (id, _) => { starts++; cancel.Cancel(); return Task.CompletedTask; }, Pause, Stop, _ => { }, true, cancel.Token);
            }
            catch (OperationCanceledException) { cancelled = true; }
            Check(cancelled && stops > 0, "Yarıda kesilen profil araması motoru ve DNS oturumunu kapatır");
        }
        dnsActive = false; dpiStarts = 0; int dnsStarts = 0;
        var dnsPartial = await ConnectionSearch.RunAsync(["a.example", "b.example"], ["overlap"], (hosts, _) => Task.FromResult(hosts.Select(h => dnsActive && h == "a.example" ? Good(h) : Bad(h)).ToArray()),
            (_, _) => { dpiStarts++; dnsActive = false; return Task.CompletedTask; }, () => Task.CompletedTask, () => Task.CompletedTask, _ => { }, true, default,
            () => { dnsStarts++; dnsActive = true; return Task.CompletedTask; });
        Check(dnsPartial.DnsOnly && dnsStarts == 2 && dpiStarts == 1 && dnsPartial.Results.Count(x => x.Success) == 1, "DPI DNS sonucunu iyileştirmezse DNS aşaması yeniden doğrulanarak korunur");
        int made = 0; Resource NewResource() { made++; return new(); }
        using (var retained = new RetainedResource<Resource>())
        {
            string key = EngineWorker.DnsSessionKey(["discord.com", "roblox.com"], "wifi-a");
            var first = retained.Ensure(key, NewResource);
            Check(ReferenceEquals(first, retained.Ensure(EngineWorker.DnsSessionKey(["roblox.com", "discord.com"], "wifi-a"), NewResource)) && made == 1, "Aynı ağ ve hedeflerde profil geçişi DNS oturumunu yeniden oluşturmaz");
            var second = retained.Ensure(EngineWorker.DnsSessionKey(["discord.com"], "wifi-a"), NewResource);
            Check(first.Disposals == 1 && !ReferenceEquals(first, second), "Hedef değişince önceki DNS oturumu kapatılır");
            var third = retained.Ensure(EngineWorker.DnsSessionKey(["discord.com"], "ethernet-b"), NewResource);
            Check(second.Disposals == 1 && !ReferenceEquals(second, third), "Ağ değişince DNS önbelleği yeni oturuma taşınmaz");
            retained.Dispose(); Check(third.Disposals == 1, "Tam durdurma, kalan DNS oturumunu bir kez temizler");
        }
        Check(RouteSnapshot.Identity("adapter", "gateway", "ip", "dns", "wifi-a") != RouteSnapshot.Identity("adapter", "gateway", "ip", "dns", "wifi-b"), "Aynı adaptör ve IP ile farklı Windows ağ profilleri ayrılır");
        var state = new NetworkSnapshot("wifi-a", "Wi-Fi", true); int signals = 0, settledCount = 0;
        var ready = new TaskCompletionSource<NetworkSnapshot>(TaskCreationOptions.RunContinuationsAsynchronously);
        using (var monitor = new NetworkMonitor(Dispatcher.CurrentDispatcher, () => state, false, TimeSpan.FromMilliseconds(15)))
        {
            monitor.Changing += () => signals++;
            monitor.Settled += s => { settledCount++; ready.TrySetResult(s); };
            monitor.SignalChange(); state = new("ethernet-b", "Ethernet", true); monitor.SignalChange();
            var changed = await ready.Task.WaitAsync(TimeSpan.FromSeconds(3));
            Check(signals == 2 && settledCount == 1 && changed.Fingerprint == "ethernet-b", "Art arda ağ bildirimleri son ağda tek yeniden doğrulamaya birleştirilir");
            monitor.Dispose(); monitor.SignalChange(); Check(signals == 2, "Kapatılan ağ izleyicisi yeni işlem başlatmaz");
        }
        var actual = LocalNetwork.Capture();
        Check(!string.IsNullOrWhiteSpace(actual.Fingerprint) && !string.IsNullOrWhiteSpace(actual.Label), "Windows rota ve ağ profili sorgusu güvenli bir ağ anlık görüntüsü üretir");
        var queries = new DnsSingleFlight(); int upstream = 0;
        var response = new TaskCompletionSource<byte[]>(TaskCreationOptions.RunContinuationsAsynchronously);
        Task<byte[]> Resolve() { upstream++; return response.Task; }
        var q1 = queries.ResolveAsync("same-dns-query", Resolve); var q2 = queries.ResolveAsync("same-dns-query", Resolve);
        response.SetResult([1, 2, 3]); await Task.WhenAll(q1, q2);
        Check(upstream == 1, "Aynı anda gelen aynı DNS sorusu tek DoH isteğinde birleştirilir");
        await queries.ResolveAsync("same-dns-query", () => { upstream++; return Task.FromResult<byte[]>([4]); });
        Check(upstream == 2, "Tamamlanmış DNS paketi eski TTL ile yeniden sunulmaz");
        try { await queries.ResolveAsync("failed", () => Task.FromException<byte[]>(new IOException("upstream offline"))); } catch (IOException) { }
        var recovered = await queries.ResolveAsync("failed", () => Task.FromResult<byte[]>([9]));
        Check(recovered[0] == 9, "Başarısız DNS sorgusu sonraki denemeyi 30 saniye kilitlemez");
    }
}
