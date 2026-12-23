using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.IO;
using System.Text.Json;

namespace SilNet;
public sealed record UpdateAsset(string Name, Uri Url, long Size, string Sha256);
public sealed record ReleaseInfo(string Version, Uri Page, bool Newer, UpdateAsset[]? Assets = null);
public static class Updates
{
    public const string Repository = "thetomentosa/SilNet";
    public static string CurrentVersion => Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "0.2.0";
    public static Version ParseVersion(string value)
    {
        string numeric = value.Trim().TrimStart('v', 'V').Split('-', '+')[0];
        return Version.TryParse(numeric, out var version) && version.Major >= 0 ? new(version.Major, Math.Max(0, version.Minor), Math.Max(0, version.Build)) : throw new FormatException("Sürüm bilgisi geçersiz.");
    }
    public static bool IsNewer(string remote, string local) => ParseVersion(remote) > ParseVersion(local);
    public static async Task<ReleaseInfo?> CheckAsync(CancellationToken token = default)
    {
        using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("SilNet/" + CurrentVersion);
        client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        using var response = await client.GetAsync($"https://api.github.com/repos/{Repository}/releases/latest", token);
        if (response.StatusCode == HttpStatusCode.NotFound) return null;
        response.EnsureSuccessStatusCode();
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(token));
        return ParseRelease(json.RootElement);
    }
    internal static ReleaseInfo? ParseRelease(JsonElement root)
    {
        if (root.GetProperty("draft").GetBoolean() || root.GetProperty("prerelease").GetBoolean()) return null;
        string version = root.GetProperty("tag_name").GetString() ?? "";
        var page = new Uri(root.GetProperty("html_url").GetString() ?? "");
        if (!IsTrustedReleasePage(page)) throw new InvalidDataException("Güncelleme adresi doğrulanamadı.");
        if (!System.Text.RegularExpressions.Regex.IsMatch(version, @"^v?\d+\.\d+\.\d+$")) throw new InvalidDataException("Kararlı sürüm etiketi doğrulanamadı.");
        var assets = new List<UpdateAsset>();
        if (root.TryGetProperty("assets", out var list))
            foreach (var asset in list.EnumerateArray())
            {
                string name = asset.GetProperty("name").GetString() ?? "";
                if (name != InstallerName(version, false) && name != InstallerName(version, true)) continue;
                var url = new Uri(asset.GetProperty("browser_download_url").GetString() ?? "");
                string digest = asset.TryGetProperty("digest", out var hash) ? hash.GetString() ?? "" : "";
                if (!IsTrustedAsset(url, version, name) || !System.Text.RegularExpressions.Regex.IsMatch(digest, @"^sha256:[a-fA-F0-9]{64}$"))
                    throw new InvalidDataException("Güncelleme paketinin adresi veya SHA-256 bilgisi doğrulanamadı.");
                if (assets.Any(a => a.Name == name)) throw new InvalidDataException("Yinelenen güncelleme paketi.");
                long size = asset.GetProperty("size").GetInt64();
                if (size <= 0 || size > UpdateInstaller.MaxBytes) throw new InvalidDataException("Güncelleme paketinin boyutu geçersiz.");
                assets.Add(new(name, url, size, digest[7..].ToLowerInvariant()));
            }
        return new(version, page, IsNewer(version, CurrentVersion), assets.ToArray());
    }
    public static string InstallerName(string version, bool full) => $"SilNet-Setup-{(full ? "Full-" : "")}{ParseVersion(version).ToString(3)}-win-x64.exe";
    public static bool IsTrustedAsset(Uri uri, string version, string name) =>
        uri.AbsoluteUri == $"https://github.com/{Repository}/releases/download/{version}/{name}" &&
        (name == InstallerName(version, false) || name == InstallerName(version, true));
    public static bool ShouldNotify(ReleaseInfo release, string? lastVersion) => release.Newer && release.Version != lastVersion;
    public static bool IsTrustedReleasePage(Uri page) => page.Scheme == "https" && page.Host == "github.com" && page.IsDefaultPort && string.IsNullOrEmpty(page.UserInfo) && page.AbsolutePath.StartsWith("/" + Repository + "/releases/", StringComparison.Ordinal);
    public static void OpenRelease(ReleaseInfo? info = null)
    {
        var page = info?.Page ?? new Uri($"https://github.com/{Repository}/releases/latest");
        if (!IsTrustedReleasePage(page)) throw new InvalidDataException("Güncelleme adresi doğrulanamadı.");
        Process.Start(new ProcessStartInfo(page.AbsoluteUri) { UseShellExecute = true });
    }
}
