using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text.Json;

namespace SilNet;
internal sealed class CompatibilitySession : IDisposable
{
    private readonly KillJob job = new();
    private readonly List<Process> children = new();
    private CompatibilityProxy? proxy;
    private CompatibilityFirewall? firewall;
    public ProxyConnectionInfo Info => proxy!.Info;
    public long Connections => proxy?.Connections ?? 0;
    internal string ProbeStatus => $"SOCKS attempts={proxy?.Attempts}, relays={Connections}, last={proxy?.LastFailure}";
    internal static string[] DiscordFolders(string local) => new[] { "Discord", "DiscordPTB", "DiscordCanary" }.Select(n => Path.Combine(local, n)).ToArray();
    internal static string Configuration(string local, ProxyConnectionInfo info, bool diagnostic = false, CompatibilityOptions? options = null, string? registeredRoblox = null) => JsonSerializer.Serialize(new
    {
        logLevel = diagnostic ? "Debug" : "Error", bypassLan = true,
        proxies = new[] { new { id = "silnet-selected", appNames = (options ?? new()).Validate().Patterns(local, Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), registeredRoblox), includeChildren = false, socks5ProxyEndpoint = "127.0.0.1:" + info.Port,
            username = info.Username, password = info.Password, socks5Transport = "TCP", supportedProtocols = new[] { "TCP" }, supportedAddressFamilies = new[] { "IPv4", "IPv6" } } },
        excludes = new[] { "RemotePlay.exe", "chiaki.exe", "chiaki-ng.exe", Environment.ProcessPath!, Path.Combine(CompatibilityComponents.Root, "byedpi", "ciadpi.exe") },
        dns = new { mode = "Direct" }
    }, new JsonSerializerOptions { WriteIndented = true });
    internal async Task StartAsync(Action<string> log, bool ciIgnoreRestart = false, CompatibilityOptions? options = null)
    {
        options = (options ?? new()).Validate();
        if (!CompatibilityComponents.Ready) throw new IOException("Uyumluluk bileşenlerini önce hazırla.");
        if (CompatibilityComponents.RestartPending && !ciIgnoreRestart) throw new IOException("Uyumluluk kurulumu tamamlandı. Windows'u yeniden başlattıktan sonra Bağlan'a bas.");
        string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var conflicts = Diagnostics.Conflicts().Concat(Process.GetProcessesByName("ProxiFyre").Select(_ => "ProxiFyre")).Distinct().ToArray();
        if (conflicts.Length > 0) throw new IOException("Uyumluluk modundan önce diğer bağlantı aracını kapat: " + string.Join(", ", conflicts));
        await CompatibilityComponents.VerifyPayloadAsync();
        var reserve = new TcpListener(IPAddress.Loopback, 0); reserve.Start(); int port = ((IPEndPoint)reserve.LocalEndpoint).Port; reserve.Stop();
        var bye = Start(Path.Combine(CompatibilityComponents.Root, "byedpi", "ciadpi.exe"), ["--ip", "127.0.0.1", "--port", port.ToString(), "--no-udp", "--split", "1", "--disorder", "3+s", "--mod-http=h,d", "--auto=torst", "--tlsrec", "1+s"], log);
        bool listening = false;
        for (int i = 0; i < 30 && !bye.HasExited; i++)
        {
            try { using var test = new TcpClient(); await test.ConnectAsync(IPAddress.Loopback, port).WaitAsync(TimeSpan.FromMilliseconds(200)); listening = true; break; }
            catch (Exception ex) when (ex is SocketException or TimeoutException) { await Task.Delay(100); }
        }
        if (!listening || bye.HasExited) throw new IOException("Yerel ByeDPI proxy başlatılamadı.");
        proxy = new CompatibilityProxy(port, options.Hosts);
        string directory = Path.Combine(CompatibilityComponents.Root, "proxifyre");
        await File.WriteAllTextAsync(Path.Combine(directory, "app-config.json"), Configuration(local, proxy.Info, ciIgnoreRestart, options, CompatibilityOptions.RegisteredRoblox()));
        var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var redirect = Start(Path.Combine(directory, "ProxiFyre.exe"), [], line =>
        {
            log(line);
            if (line.Contains("The ProxiFyreService service is now running", StringComparison.Ordinal)) ready.TrySetResult();
        });
        var exited = redirect.WaitForExitAsync();
        var completed = await Task.WhenAny(ready.Task, exited, Task.Delay(TimeSpan.FromSeconds(20)));
        if (completed != ready.Task || redirect.HasExited) throw new IOException("ProxiFyre hazır duruma gelemedi. Windows Packet Filter kurulumu veya güvenli klasör izinleri kontrol edilmeli.");
        firewall = new CompatibilityFirewall(redirect.Id, Path.Combine(directory, "ProxiFyre.exe"));
        log("Uyumluluk modu: " + options.Label + " TCP bağlantıları yönlendiriliyor; UDP ve seçilmemiş uygulamalar doğrudan.");
    }
    private Process Start(string path, string[] arguments, Action<string> log)
    {
        var info = new ProcessStartInfo(path) { WorkingDirectory = Path.GetDirectoryName(path)!, UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (string arg in arguments) info.ArgumentList.Add(arg);
        var process = Process.Start(info) ?? throw new IOException("Uyumluluk işlemi başlatılamadı.");
        children.Add(process); job.Assign(process);
        async Task Read(StreamReader reader)
        {
            try { int count = 0; while (await reader.ReadLineAsync() is { } line) if (++count <= 30 && !line.Contains("password", StringComparison.OrdinalIgnoreCase) && !line.Contains("username", StringComparison.OrdinalIgnoreCase)) log(line.Length > 300 ? line[..300] : line); } catch { }
        }
        _ = Read(process.StandardError); _ = Read(process.StandardOutput); return process;
    }
    internal bool Running => children.Count == 2 && children.All(x => !x.HasExited);
    public void Dispose()
    {
        proxy?.Dispose(); proxy = null; job.Dispose();
        foreach (var process in children) { try { if (!process.HasExited) process.Kill(true); process.WaitForExit(3000); } catch { } process.Dispose(); }
        children.Clear();
        firewall?.Dispose(); firewall = null;
    }
}
