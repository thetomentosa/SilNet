using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;

namespace SilNet;

public sealed record UpdateTarget(string Directory, bool FullPackage, bool PortableConversion);
public sealed record DownloadedUpdate(string Path, UpdateAsset Asset);

public static class UpdateInstaller
{
    public const long MaxBytes = 300L * 1024 * 1024;
    public static bool IsSelfContained => string.IsNullOrEmpty(AppContext.GetData("FX_DEPS_FILE") as string);
    public static UpdateTarget CurrentTarget()
    {
        bool installed = File.Exists(Path.Combine(AppContext.BaseDirectory, "unins000.exe"));
        return new(installed ? Path.GetFullPath(AppContext.BaseDirectory) : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "SilNet"), IsSelfContained, !installed);
    }
    public static UpdateAsset SelectAsset(ReleaseInfo release, UpdateTarget target)
    {
        if (!release.Newer) throw new InvalidOperationException("Bu sürüm zaten güncel.");
        string name = Updates.InstallerName(release.Version, target.FullPackage);
        var asset = release.Assets?.SingleOrDefault(x => x.Name == name) ?? throw new IOException("Bu sürümün uygun kurulum paketi henüz hazır değil.");
        if (!Updates.IsTrustedAsset(asset.Url, release.Version, asset.Name)) throw new IOException("Paket adresi doğrulanamadı.");
        return asset;
    }
    internal static bool IsTrustedDownloadHost(Uri uri) => uri.Scheme == "https" && uri.IsDefaultPort && uri.UserInfo.Length == 0 &&
        uri.Host is "github.com" or "release-assets.githubusercontent.com" or "objects.githubusercontent.com" or "github-releases.githubusercontent.com";

    public static async Task<DownloadedUpdate> DownloadAsync(ReleaseInfo release, UpdateTarget target, IProgress<double>? progress, CancellationToken token)
    {
        var asset = SelectAsset(release, target);
        string folder = Path.Combine(Settings.DirectoryPath, "updates", Guid.NewGuid().ToString("N"));
        using var handler = new HttpClientHandler { AllowAutoRedirect = false };
        using var client = new HttpClient(handler) { Timeout = Timeout.InfiniteTimeSpan };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("SilNet/" + Updates.CurrentVersion);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token); timeout.CancelAfter(TimeSpan.FromMinutes(10));
        return await DownloadToAsync(client, asset, folder, progress, timeout.Token);
    }
    internal static async Task<DownloadedUpdate> DownloadToAsync(HttpClient client, UpdateAsset asset, string folder, IProgress<double>? progress, CancellationToken token, Func<Uri, bool>? trusted = null)
    {
        trusted ??= IsTrustedDownloadHost;
        if (!trusted(asset.Url) || asset.Size <= 0 || asset.Size > MaxBytes ||
            !System.Text.RegularExpressions.Regex.IsMatch(asset.Sha256, "^[a-f0-9]{64}$") || Path.GetFileName(asset.Name) != asset.Name)
            throw new IOException("Paket bilgisi geçersiz.");
        Directory.CreateDirectory(folder);
        string partial = Path.Combine(folder, asset.Name + ".partial"), final = Path.Combine(folder, asset.Name);
        try
        {
            Uri url = asset.Url;
            for (int redirects = 0; redirects <= 5; redirects++)
            {
                if (!trusted(url)) throw new IOException("Güvenilmeyen indirme yönlendirmesi.");
                using var response = await client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, token);
                if (response.StatusCode is HttpStatusCode.MovedPermanently or HttpStatusCode.Redirect or HttpStatusCode.SeeOther or HttpStatusCode.TemporaryRedirect or HttpStatusCode.PermanentRedirect)
                {
                    url = new Uri(url, response.Headers.Location ?? throw new IOException("İndirme yönlendirmesi eksik."));
                    continue;
                }
                response.EnsureSuccessStatusCode();
                if (response.Content.Headers.ContentLength is long length && length != asset.Size) throw new IOException("Paket boyutu yayınla eşleşmiyor.");
                await using (var input = await response.Content.ReadAsStreamAsync(token))
                await using (var output = new FileStream(partial, FileMode.CreateNew, FileAccess.Write, FileShare.None, 65536, FileOptions.Asynchronous | FileOptions.SequentialScan))
                using (var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256))
                {
                    byte[] buffer = new byte[65536]; long total = 0; int read;
                    while ((read = await input.ReadAsync(buffer, token)) > 0)
                    {
                        total += read;
                        if (total > asset.Size) throw new IOException("Paket beklenen boyutu aştı.");
                        hash.AppendData(buffer, 0, read); await output.WriteAsync(buffer.AsMemory(0, read), token);
                        progress?.Report(100d * total / asset.Size);
                    }
                    if (total != asset.Size || !CryptographicOperations.FixedTimeEquals(hash.GetHashAndReset(), Convert.FromHexString(asset.Sha256)))
                        throw new IOException("Paket bütünlüğü doğrulanamadı. Dosya çalıştırılmadı; tekrar deneyebilirsin.");
                }
                token.ThrowIfCancellationRequested(); File.Move(partial, final);
                return new(final, asset);
            }
            throw new IOException("Çok fazla indirme yönlendirmesi.");
        }
        finally { if (File.Exists(partial)) File.Delete(partial); }
    }
    public static async Task VerifyAsync(DownloadedUpdate update)
    {
        await using var stream = File.OpenRead(update.Path);
        if (stream.Length != update.Asset.Size || !CryptographicOperations.FixedTimeEquals(await SHA256.HashDataAsync(stream), Convert.FromHexString(update.Asset.Sha256)))
            throw new IOException("İndirilen paket değişmiş; kurulum başlatılmadı.");
    }
    internal static ProcessStartInfo StartInfo(DownloadedUpdate update, UpdateTarget target, int parentId)
    {
        var info = new ProcessStartInfo(update.Path) { UseShellExecute = true };
        foreach (var arg in new[] { "/SP-", "/SILENT", "/NORESTART", "/NORESTARTAPPLICATIONS", "/SILNETUPDATE=1", "/SILNETPID=" + parentId, "/DIR=" + target.Directory, "/LOG=" + Path.Combine(Path.GetDirectoryName(update.Path)!, "install.log") }) info.ArgumentList.Add(arg);
        return info;
    }
    public static async Task StartAsync(DownloadedUpdate update, UpdateTarget target)
    {
        await VerifyAsync(update);
        using var process = Process.Start(StartInfo(update, target, Environment.ProcessId)) ?? throw new IOException("Güncelleme kurulumu başlatılamadı.");
    }
}
