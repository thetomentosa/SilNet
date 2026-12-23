using System.IO;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;

namespace SilNet;
internal static class UpdateTests
{
    private sealed class Handler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        { token.ThrowIfCancellationRequested(); return Task.FromResult(respond(request)); }
    }
    internal static async Task RunAsync(List<string> checks)
    {
        void Check(bool valid, string label) { if (!valid) throw new Exception("FAIL: " + label); checks.Add("PASS: " + label); }
        const string version = "v99.0.0";
        byte[] data = "MZ-SilNet-test-payload"u8.ToArray();
        string hash = Convert.ToHexStringLower(SHA256.HashData(data));
        string name = Updates.InstallerName(version, false), full = Updates.InstallerName(version, true);
        string Url(string file) => $"https://github.com/{Updates.Repository}/releases/download/{version}/{file}";
        string Fixture(string? url = null, string? digest = null, long? size = null) => JsonSerializer.Serialize(new
        {
            tag_name = version, html_url = $"https://github.com/{Updates.Repository}/releases/tag/{version}", draft = false, prerelease = false,
            assets = new[] {
                new { name, browser_download_url = url ?? Url(name), digest = digest ?? "sha256:" + hash, size = size ?? data.Length },
                new { name = full, browser_download_url = Url(full), digest = "sha256:" + hash, size = (long)data.Length }
            }
        });
        ReleaseInfo Parse(string json) { using var doc = JsonDocument.Parse(json); return Updates.ParseRelease(doc.RootElement)!; }
        var release = Parse(Fixture());
        Check(release.Newer && release.Assets!.Length == 2, "GitHub kararlı sürümün iki kurulum paketi ayrıştırılır");
        Check(UpdateInstaller.SelectAsset(release, new("C:\\SilNet", false, false)).Name == name && UpdateInstaller.SelectAsset(release, new("C:\\SilNet", true, false)).Name == full, "Küçük ve tam paket seçimi korunur");
        foreach (var invalid in new[] { Fixture(url: "https://github.com.evil.example/" + name), Fixture(url: Url(name) + "?other=1"), Fixture(digest: ""), Fixture(size: UpdateInstaller.MaxBytes + 1) })
        {
            bool rejected = false; try { Parse(invalid); } catch (InvalidDataException) { rejected = true; }
            Check(rejected, "Güvenilmeyen adres, eksik özet veya aşırı boyutlu yayın reddedilir");
        }
        Check(Updates.ShouldNotify(release, "v0.4.0") && !Updates.ShouldNotify(release, version) && !Updates.ShouldNotify(release with { Newer = false }, ""), "Yeni sürüm bildirimi sürüm başına bir kez gösterilir; güncel sürüm bildirilmez");
        string root = Path.Combine(Path.GetTempPath(), "SilNet-update-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var asset = release.Assets!.Single(x => x.Name == name);
            using var goodClient = new HttpClient(new Handler(_ => new(HttpStatusCode.OK) { Content = new ByteArrayContent(data) }));
            var downloaded = await UpdateInstaller.DownloadToAsync(goodClient, asset, Path.Combine(root, "good"), null, default);
            await UpdateInstaller.VerifyAsync(downloaded);
            Check(File.Exists(downloaded.Path) && !Directory.GetFiles(Path.GetDirectoryName(downloaded.Path)!, "*.partial").Any(), "Doğrulanan indirme atomik tamamlanır; yarım dosya kalmaz");
            var info = UpdateInstaller.StartInfo(downloaded, new("C:\\SilNet Test\\Folder", false, false), 1234);
            Check(info.ArgumentList.Contains("/DIR=C:\\SilNet Test\\Folder") && info.ArgumentList.Contains("/SILNETPID=1234") && info.ArgumentList.Contains("/NORESTART"), "Kurulum hedefi boşluklu dizinde korunur; süreç bekleme ve yeniden başlatmama parametreleri aktarılır");
            await File.AppendAllTextAsync(downloaded.Path, "corrupted");
            bool changed = false; try { await UpdateInstaller.VerifyAsync(downloaded); } catch (IOException) { changed = true; }
            Check(changed, "İndirmeden sonra değişen paket çalıştırılmadan reddedilir");
            foreach (var scenario in new[] { "wrong-hash", "truncated", "redirect", "cancelled" })
            {
                string folder = Path.Combine(root, scenario);
                using var client = new HttpClient(new Handler(_ => scenario == "redirect"
                    ? new(HttpStatusCode.Redirect) { Headers = { Location = new Uri("http://evil.example/package.exe") } }
                    : new(HttpStatusCode.OK) { Content = new ByteArrayContent(scenario == "truncated" ? data[..5] : data) }));
                using var cancel = new CancellationTokenSource(); if (scenario == "cancelled") cancel.Cancel();
                bool failed = false;
                try { await UpdateInstaller.DownloadToAsync(client, scenario == "wrong-hash" ? asset with { Sha256 = new string('0', 64) } : asset, folder, null, cancel.Token); }
                catch (Exception ex) when (ex is IOException or OperationCanceledException) { failed = true; }
                Check(failed && !Directory.GetFiles(folder).Any(), "Başarısız indirme çalıştırılabilir dosya bırakmaz: " + scenario);
            }
            int requests = 0;
            using var redirected = new HttpClient(new Handler(_ => ++requests == 1
                ? new(HttpStatusCode.Redirect) { Headers = { Location = new Uri("https://release-assets.githubusercontent.com/test/package") } }
                : new(HttpStatusCode.OK) { Content = new ByteArrayContent(data) }));
            await UpdateInstaller.DownloadToAsync(redirected, asset, Path.Combine(root, "cdn"), null, default);
            Check(requests == 2, "GitHub HTTPS dağıtım sunucusuna geçerli yönlendirme izlenir");
        }
        finally { Directory.Delete(root, true); }
    }
}
