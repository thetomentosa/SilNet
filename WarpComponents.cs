using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;

namespace SilNet;
public static class WarpComponents
{
    public const string ConsentRevision = "cloudflare-consumer-2026-12";
    internal static readonly Version Minimum = new(2026, 9, 4083, 0);
    internal static UpdateAsset Package => new("Cloudflare-WARP-2026.9.4083.0.msi", new("https://downloads.cloudflareclient.com/v1/download/windows/version/2026.9.4083.0"), 68591616, "886a97433afffe0233ea61cff18d6893ebe1586df5a67db5d8075385db1e2c5e");
    internal static string CliPath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Cloudflare", "Cloudflare WARP", "warp-cli.exe");
    private static string Downloads => Path.Combine(Settings.DirectoryPath, "warp-downloads");
    private static string Marker => Path.Combine(CompatibilityComponents.Root, "warp-reboot.json");
    private static DateTimeOffset Boot => DateTimeOffset.UtcNow - TimeSpan.FromMilliseconds(Environment.TickCount64);
    public static bool Installed => File.Exists(CliPath);
    public static bool Ready
    {
        get
        {
            try { return Installed && Version.TryParse(FileVersionInfo.GetVersionInfo(CliPath).ProductVersion?.Split(' ')[0], out var v) && v >= Minimum; }
            catch { return false; }
        }
    }
    public static bool RestartPending
    {
        get { try { using var doc = JsonDocument.Parse(File.ReadAllText(Marker)); return doc.RootElement.GetProperty("Restart").GetBoolean() && Math.Abs((DateTimeOffset.Parse(doc.RootElement.GetProperty("Boot").GetString()!) - Boot).TotalSeconds) < 5; } catch { return false; } }
    }
    internal static bool Trusted(Uri uri) => uri.Scheme == "https" && uri.IsDefaultPort && uri.UserInfo.Length == 0 && uri.Host == "downloads.cloudflareclient.com";
    public static async Task<string> DownloadAsync(IProgress<double>? progress, CancellationToken ct)
    {
        string id = Guid.NewGuid().ToString("N");
        using var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) { Timeout = TimeSpan.FromMinutes(10) };
        await UpdateInstaller.DownloadToAsync(client, Package, Path.Combine(Downloads, id), progress, ct, Trusted);
        return id;
    }
    internal static void VerifyCli()
    {
        if (!Ready) throw new IOException("Desteklenen resmî WARP istemcisi bulunamadı. WARP kurulumunu hazırla.");
        CompatibilityComponents.AssertNoLinks(Path.GetDirectoryName(CliPath)!);
        if (File.GetAttributes(CliPath).HasFlag(FileAttributes.ReparsePoint)) throw new IOException("WARP komut dosyası bağlantı olamaz.");
        Authenticode.AssertCloudflare(CliPath);
    }
    internal static async Task InstallAsync(string id, Action<string> log)
    {
        if (!System.Text.RegularExpressions.Regex.IsMatch(id, "^[a-f0-9]{32}$")) throw new IOException("Geçersiz WARP indirme kimliği.");
        if (Ready) { VerifyCli(); return; }
        if (Installed) throw new IOException("Mevcut Cloudflare istemcisi eski. Kendi uygulamasından güncelle; SilNet mevcut veya kurumsal istemciyi değiştirmez.");
        string root = CompatibilityComponents.Root;
        CompatibilityComponents.SecureDirectory(Path.GetDirectoryName(root)!, shared: true);
        CompatibilityComponents.SecureDirectory(root);
        string stage = Path.Combine(root, "warp-installer"); CompatibilityComponents.SecureDirectory(stage);
        string target = Path.Combine(stage, Package.Name), source = Path.Combine(Downloads, id, Package.Name);
        if (File.Exists(target) && File.GetAttributes(target).HasFlag(FileAttributes.ReparsePoint)) throw new IOException("Geçersiz WARP kurulum dosyası.");
        await using (var input = File.OpenRead(source))
        {
            if (input.Length != Package.Size || !Convert.ToHexString(await SHA256.HashDataAsync(input)).Equals(Package.Sha256, StringComparison.OrdinalIgnoreCase)) throw new IOException("WARP kurulum dosyası doğrulanamadı.");
            input.Position = 0; await using var output = File.Create(target); await input.CopyToAsync(output);
        }
        Authenticode.AssertCloudflare(target); log("Resmî Cloudflare WARP istemcisi kuruluyor…");
        var info = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "msiexec.exe")) { UseShellExecute = false, CreateNoWindow = true };
        foreach (string arg in new[] { "/i", target, "/qn", "/norestart", "/L*v", Path.Combine(stage, "install.log") }) info.ArgumentList.Add(arg);
        using var process = Process.Start(info) ?? throw new IOException("WARP kurulumu başlatılamadı.");
        await process.WaitForExitAsync().WaitAsync(TimeSpan.FromMinutes(8));
        bool restart = process.ExitCode is 3010 or 1641;
        if (process.ExitCode != 0 && !restart) throw new IOException($"WARP kurulamadı (kod {process.ExitCode}).");
        await File.WriteAllTextAsync(Marker, JsonSerializer.Serialize(new { Restart = restart, Boot = Boot.ToString("O") }));
        if (!restart) VerifyCli();
    }
}
