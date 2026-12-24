using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Reflection;
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text.Json;
using Microsoft.Win32;

namespace SilNet;
public sealed record CompatibilityPackage(string Id, string Name, string Url, long Size, string Sha256, Dictionary<string, string> Files);
public static class CompatibilityComponents
{
    private const string Revision = "byedpi-17.3-proxifyre-2.11.0";
    internal static string Root => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "SilNet Compatibility", WindowsIdentity.GetCurrent().User!.Value);
    internal static string DownloadRoot => Path.Combine(Settings.DirectoryPath, "compat-downloads");
    internal static string ReadyFile => Path.Combine(Root, "ready.json");
    private static string BootStamp => (DateTimeOffset.UtcNow - TimeSpan.FromMilliseconds(Environment.TickCount64)).ToString("O");
    public static CompatibilityPackage[] Packages { get; } = ReadPackages();
    private static CompatibilityPackage[] ReadPackages()
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("SilNet.compatibility-components.json")!;
        return JsonSerializer.Deserialize<CompatibilityPackage[]>(stream) ?? throw new IOException("Bileşen listesi eksik.");
    }
    internal static bool TrustedDownload(Uri uri) => UpdateInstaller.IsTrustedDownloadHost(uri) ||
        (uri.Scheme == "https" && uri.Host == "download.visualstudio.microsoft.com" && uri.IsDefaultPort && uri.UserInfo.Length == 0);
    public static bool DriverReady => AtLeast(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "drivers", "ndisrd.sys"), new Version(3, 6, 2, 1));
    private static bool AtLeast(string path, Version minimum)
    {
        try { return File.Exists(path) && Version.TryParse(FileVersionInfo.GetVersionInfo(path).FileVersion?.Split(' ')[0], out var version) && version >= minimum; }
        catch { return false; }
    }
    internal static bool VisualCppReady
    {
        get
        {
            using var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\VisualStudio\14.0\VC\Runtimes\x64");
            return key?.GetValue("Installed") is int installed && installed == 1 && Version.TryParse((key.GetValue("Version") as string)?.TrimStart('v'), out var version) && version >= new Version(14, 44, 35211);
        }
    }
    public static bool Ready
    {
        get { try { return File.ReadAllText(ReadyFile).Contains(Revision, StringComparison.Ordinal) && DriverReady && VisualCppReady; } catch { return false; } }
    }
    public static bool RestartPending
    {
        get
        {
            try
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(ReadyFile));
                return doc.RootElement.GetProperty("Restart").GetBoolean() &&
                    Math.Abs((DateTimeOffset.Parse(doc.RootElement.GetProperty("Boot").GetString()!) - DateTimeOffset.Parse(BootStamp)).TotalSeconds) < 5;
            }
            catch { return false; }
        }
    }
    internal static void NoteWinDivertUsed()
    {
        if (File.Exists(ReadyFile)) File.WriteAllText(ReadyFile, JsonSerializer.Serialize(new { Revision, Restart = true, Boot = BootStamp }));
    }
    public static async Task<string> DownloadAsync(IProgress<(string Text, double Percent)> progress, CancellationToken token)
    {
        string id = Guid.NewGuid().ToString("N"), directory = Path.Combine(DownloadRoot, id);
        using var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) { Timeout = TimeSpan.FromMinutes(10) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("SilNet/" + Updates.CurrentVersion);
        int done = 0;
        foreach (var package in Packages)
        {
            if (package.Id == "driver" && DriverReady || package.Id == "vcredist" && VisualCppReady) { done++; continue; }
            var p = new Progress<double>(value => progress.Report((package.Id + " indiriliyor ve doğrulanıyor…", 100d * (done + value / 100) / Packages.Length)));
            await UpdateInstaller.DownloadToAsync(client, new(package.Name, new Uri(package.Url), package.Size, package.Sha256), directory, p, token, TrustedDownload);
            done++;
        }
        return id;
    }
    internal static void AssertNoLinks(string directory)
    {
        for (var item = new DirectoryInfo(directory); item is not null; item = item.Parent)
            if (item.Exists && item.Attributes.HasFlag(FileAttributes.ReparsePoint)) throw new IOException("Bileşen klasöründe bağlantı/junction kullanılamaz.");
    }
    internal static void SecureDirectory(string path, bool shared = false)
    {
        AssertNoLinks(path); Directory.CreateDirectory(path);
        var security = new DirectorySecurity(); security.SetAccessRuleProtection(true, false);
        var admin = new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null);
        security.SetOwner(admin);
        foreach (var sid in new[] { admin, new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null) })
            security.AddAccessRule(new FileSystemAccessRule(sid, FileSystemRights.FullControl, InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow));
        security.AddAccessRule(new FileSystemAccessRule(shared ? new SecurityIdentifier(WellKnownSidType.BuiltinUsersSid, null) : WindowsIdentity.GetCurrent().User!, FileSystemRights.ReadAndExecute, InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow));
        new DirectoryInfo(path).SetAccessControl(security);
    }
    internal static async Task<bool> InstallAsync(string id, Action<string> log)
    {
        if (!System.Text.RegularExpressions.Regex.IsMatch(id, "^[a-f0-9]{32}$")) throw new IOException("Geçersiz bileşen indirmesi.");
        SecureDirectory(Path.GetDirectoryName(Root)!, shared: true); SecureDirectory(Root);
        string staging = Path.Combine(Root, "packages"); SecureDirectory(staging);
        bool restart = !File.Exists(ReadyFile);
        foreach (var package in Packages.OrderBy(p => p.Id == "vcredist" ? 0 : p.Id == "driver" ? 1 : 2))
        {
            if (package.Id == "driver" && DriverReady || package.Id == "vcredist" && VisualCppReady) continue;
            string source = Path.Combine(DownloadRoot, id, package.Name), target = Path.Combine(staging, package.Name);
            if (File.Exists(target) && File.GetAttributes(target).HasFlag(FileAttributes.ReparsePoint)) throw new IOException("Bileşen dosyasında bağlantı kullanılamaz.");
            await using (var input = File.OpenRead(source))
            {
                if (input.Length != package.Size || !Convert.ToHexString(await SHA256.HashDataAsync(input)).Equals(package.Sha256, StringComparison.OrdinalIgnoreCase)) throw new IOException("Bileşen doğrulanamadı: " + package.Id);
                input.Position = 0; await using var output = File.Create(target); await input.CopyToAsync(output);
            }
            log(package.Id + " hazırlanıyor…");
            if (package.Files.Count > 0)
            {
                string unpack = Path.Combine(Root, package.Id); SecureDirectory(unpack);
                using var zip = ZipFile.OpenRead(target);
                foreach (var pair in package.Files)
                {
                    if (pair.Key.EndsWith(".bat", StringComparison.OrdinalIgnoreCase)) continue;
                    if (Path.GetFileName(pair.Key) != pair.Key) throw new IOException("Geçersiz paket yolu.");
                    var entry = zip.GetEntry(pair.Key) ?? throw new IOException("Eksik bileşen: " + pair.Key);
                    using var memory = new MemoryStream(); await using (var data = entry.Open()) await data.CopyToAsync(memory);
                    if (memory.Length > 30_000_000 || !Convert.ToHexString(SHA256.HashData(memory.ToArray())).Equals(pair.Value, StringComparison.OrdinalIgnoreCase)) throw new IOException("Bileşen dosyası doğrulanamadı.");
                    string output = Path.Combine(unpack, pair.Key);
                    if (File.Exists(output) && File.GetAttributes(output).HasFlag(FileAttributes.ReparsePoint)) throw new IOException("Geçersiz bileşen dosyası.");
                    await File.WriteAllBytesAsync(output, memory.ToArray());
                }
            }
            else
            {
                var info = new ProcessStartInfo(package.Id == "driver" ? Path.Combine(Environment.SystemDirectory, "msiexec.exe") : target) { UseShellExecute = false, CreateNoWindow = true };
                foreach (var arg in package.Id == "driver" ? new[] { "/i", target, "/quiet", "/norestart", "/L*v", Path.Combine(staging, "driver-install.log") } : new[] { "/install", "/quiet", "/norestart" }) info.ArgumentList.Add(arg);
                using var process = Process.Start(info) ?? throw new IOException("Bileşen kurulumu başlatılamadı.");
                await process.WaitForExitAsync().WaitAsync(TimeSpan.FromMinutes(8));
                if (process.ExitCode == 3010 || process.ExitCode == 1641) restart = true;
                else if (process.ExitCode != 0 && !(package.Id == "vcredist" && process.ExitCode == 1638 && VisualCppReady)) throw new IOException($"{package.Id} kurulamadı (kod {process.ExitCode}).");
            }
        }
        if ((!DriverReady || !VisualCppReady) && !restart) throw new IOException("Gerekli bileşenler henüz hazır değil; Windows'u yeniden başlatıp tekrar deneyebilirsin.");
        await VerifyPayloadAsync();
        await File.WriteAllTextAsync(ReadyFile, JsonSerializer.Serialize(new { Revision, Restart = restart, Boot = BootStamp }));
        return restart;
    }
    internal static async Task VerifyPayloadAsync()
    {
        AssertNoLinks(Root);
        foreach (var package in Packages.Where(p => p.Files.Count > 0))
            foreach (var pair in package.Files.Where(p => !p.Key.EndsWith(".bat", StringComparison.OrdinalIgnoreCase)))
            {
                string path = Path.Combine(Root, package.Id, pair.Key); AssertNoLinks(Path.GetDirectoryName(path)!);
                if (File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint)) throw new IOException("Geçersiz bileşen bağlantısı.");
                using var file = File.OpenRead(path);
                if (!Convert.ToHexString(await SHA256.HashDataAsync(file)).Equals(pair.Value, StringComparison.OrdinalIgnoreCase)) throw new IOException("Uyumluluk bileşeni değiştirilmiş: " + pair.Key);
            }
    }
    internal static void RemovePrivateFiles()
    {
        Task.Run(WarpSession.RecoverForCleanupAsync).GetAwaiter().GetResult();
        CompatibilityFirewall.Remove();
        if (!Directory.Exists(Root)) return;
        string expected = Path.GetFullPath(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "SilNet Compatibility")) + Path.DirectorySeparatorChar;
        if (!Path.GetFullPath(Root).StartsWith(expected, StringComparison.OrdinalIgnoreCase)) throw new IOException("Geçersiz temizleme hedefi.");
        AssertNoLinks(Root);
        foreach (string path in Directory.EnumerateFileSystemEntries(Root, "*", SearchOption.AllDirectories))
            if (File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint)) throw new IOException("Temizleme hedefinde bağlantı bulundu.");
        Directory.Delete(Root, true); // Shared Windows Packet Filter and VC++ installations remain installed.
    }
}
