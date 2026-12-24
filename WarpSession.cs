using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Text.Json;

namespace SilNet;
public sealed record WarpConnectionInfo(string Protocol, string Location, bool Verified, string State);
internal sealed record WarpOwnership(WarpPreferences Before, string Mode, string Protocol, string? Options, bool ModeChanged, bool ProtocolChanged, bool OptionsChanged);
internal sealed record WarpRecovery(int ProcessId, DateTime ProcessStart, WarpOwnership Ownership);

internal sealed class WarpController(IWarpCli cli, Func<CancellationToken, Task<string>> verify, Action<string> log, Action<WarpOwnership?> changed, int polls = 18, Func<CancellationToken, Task>? pause = null)
{
    private readonly SemaphoreSlim gate = new(1);
    internal WarpOwnership? Ownership { get; private set; }
    internal WarpConnectionInfo? Info { get; private set; }
    private DateTimeOffset verifiedAt;
    internal static bool RegistrationMissing(JsonElement json) => json.TryGetProperty("reason", out var reason) && reason.ValueKind == JsonValueKind.Object && reason.TryGetProperty("RegistrationMissing", out _);
    internal static string Status(JsonElement json)
    {
        string status = json.GetProperty("status").GetString() ?? "";
        return status is "Connected" or "Connecting" or "Disconnected" or "Unable" or "Disconnecting" ? status : throw new IOException("WARP durum yanıtı tanınmadı.");
    }
    private void Save(WarpOwnership value) { Ownership = value; changed(value); }
    internal async Task<WarpConnectionInfo> ConnectAsync(bool consent, CancellationToken ct)
    {
        if (!consent) throw new IOException("Cloudflare koşulları için ilk kullanım onayı gerekli.");
        await gate.WaitAsync(ct);
        try
        {
            var organization = await cli.RunAsync(["registration", "organization"], ct);
            if (!organization.TryGetProperty("organization", out var org) || org.ValueKind != JsonValueKind.String || !string.IsNullOrEmpty(org.GetString())) throw new IOException("Kurumsal Cloudflare kaydı SilNet tarafından yönetilmez.");
            var status = await cli.RunAsync(["status"], ct);
            if (Status(status) is "Connected" or "Connecting" or "Disconnecting") throw new IOException("WARP başka bir uygulamada etkin. Önce resmî WARP uygulamasından bağlantıyı kapat.");
            var initial = WarpPreferences.Parse(await cli.RunAsync(["settings", "list"], ct));
            if (RegistrationMissing(status))
            {
                log("Cloudflare'ın ücretsiz bireysel cihaz kaydı hazırlanıyor…");
                await cli.RunAsync(["registration", "new"], ct);
            }
            var before = WarpPreferences.Parse(await cli.RunAsync(["settings", "list"], ct)) with { Mode = initial.Mode };
            string desiredMode = before.Mode is "warp" or "warp+doh" or "warp+dot" ? before.Mode : "warp";
            Save(new(before, desiredMode, before.Protocol, before.MasqueOptions, false, false, false));
            if (before.Mode != desiredMode)
            {
                Save(Ownership! with { ModeChanged = true });
                await cli.RunAsync(["mode", desiredMode], ct);
            }
            foreach (var attempt in new[] { ("masque", "h3-with-h2-fallback", "MASQUE · otomatik UDP / HTTPS"), ("masque", "h2-only", "MASQUE · HTTPS/TCP"), ("wireguard", (string?)null, "WireGuard") })
            {
                ct.ThrowIfCancellationRequested();
                if (Info is not null) await cli.RunAsync(["disconnect"], ct);
                log(attempt.Item3 + " bağlantısı deneniyor…");
                var current = WarpPreferences.Parse(await cli.RunAsync(["settings", "list"], ct));
                if (current.Protocol != attempt.Item1)
                {
                    Save(Ownership! with { Protocol = attempt.Item1, ProtocolChanged = true });
                    await cli.RunAsync(["tunnel", "protocol", "set", attempt.Item1 == "masque" ? "MASQUE" : "WireGuard"], ct);
                }
                if (attempt.Item1 == "masque" && current.MasqueOptions != attempt.Item2 && !(current.MasqueOptions is null && attempt.Item2 == "h3-with-h2-fallback"))
                {
                    Save(Ownership! with { Options = attempt.Item2, OptionsChanged = true });
                    await cli.RunAsync(["tunnel", "masque-options", "set", attempt.Item2!], ct);
                }
                Info = new(attempt.Item3, "", false, "Connecting");
                await cli.RunAsync(["connect"], ct);
                for (int poll = 0; poll < polls; poll++)
                {
                    ct.ThrowIfCancellationRequested();
                    string state = Status(await cli.RunAsync(["status"], ct));
                    Info = Info with { State = state };
                    if (state == "Connected")
                    {
                        try
                        {
                            string location = await verify(ct); verifiedAt = DateTimeOffset.UtcNow;
                            Info = Info with { Verified = true, Location = location }; return Info;
                        }
                        catch (Exception ex) when (!ct.IsCancellationRequested && ex is IOException or HttpRequestException or OperationCanceledException) { }
                    }
                    if (state == "Unable" && poll > 1) break;
                    await (pause?.Invoke(ct) ?? Task.Delay(TimeSpan.FromSeconds(2), ct));
                }
                log("Bu yöntem doğrulanamadı. Sonraki resmî yöntem deneniyor…");
            }
            throw new IOException("WARP bağlantısı bu ağda doğrulanamadı. Sağlayıcı, modem veya güvenlik yazılımı tüneli engelliyor olabilir. Tünel kapatıldı; önceki WARP tercihleri geri yükleniyor.");
        }
        catch { await StopCoreAsync(); throw; }
        finally { gate.Release(); }
    }
    internal async Task<WarpConnectionInfo> HealthAsync(CancellationToken ct, bool force = false)
    {
        await gate.WaitAsync(ct);
        try
        {
            if (Info is null || Ownership is null) throw new IOException("SilNet'e ait WARP oturumu yok.");
            string state = Status(await cli.RunAsync(["status"], ct));
            bool previouslyConnected = Info.State == "Connected" && Info.Verified;
            Info = Info with { State = state, Verified = state == "Connected" && Info.Verified };
            if (state == "Connected" && (force || !previouslyConnected || DateTimeOffset.UtcNow - verifiedAt > TimeSpan.FromMinutes(1)))
            {
                try { Info = Info with { Location = await verify(ct), Verified = true }; verifiedAt = DateTimeOffset.UtcNow; }
                catch (Exception ex) when (!ct.IsCancellationRequested && ex is IOException or HttpRequestException or OperationCanceledException) { Info = Info with { Verified = false }; }
            }
            return Info;
        }
        finally { gate.Release(); }
    }
    internal async Task StopAsync()
    { await gate.WaitAsync(); try { await StopCoreAsync(); } finally { gate.Release(); } }
    internal async Task RecoverAsync(WarpOwnership ownership)
    { await gate.WaitAsync(); try { Ownership = ownership; await StopCoreAsync(); } finally { gate.Release(); } }
    private async Task StopCoreAsync()
    {
        var owned = Ownership; if (owned is null) return;
        await cli.RunAsync(["disconnect"], default);
        var current = WarpPreferences.Parse(await cli.RunAsync(["settings", "list"], default));
        // Restore only preferences still matching SilNet's last values. A change
        // made in the official GUI takes priority over our earlier snapshot.
        if (owned.OptionsChanged && (current.MasqueOptions == owned.Options || current.Protocol == "wireguard" && owned.Protocol == "wireguard" && current.MasqueOptions is null))
            await cli.RunAsync(owned.Before.OptionsOverride && owned.Before.MasqueOptions is { } option ? ["tunnel", "masque-options", "set", option] : ["tunnel", "masque-options", "reset"], default);
        if (owned.ProtocolChanged && current.Protocol == owned.Protocol)
            await cli.RunAsync(owned.Before.ProtocolOverride ? ["tunnel", "protocol", "set", owned.Before.Protocol == "masque" ? "MASQUE" : "WireGuard"] : ["tunnel", "protocol", "reset"], default);
        if (owned.ModeChanged && current.Mode == owned.Mode) await cli.RunAsync(["mode", owned.Before.Mode], default);
        Ownership = null; Info = null; changed(null);
    }
}

internal sealed class WarpSession : IDisposable
{
    private readonly Semaphore lease = new(1, 1, "Global\\SilNet.Warp.Consumer");
    private readonly CancellationTokenSource cancel = new();
    private readonly WarpController controller;
    private bool leased, disposed;
    private static string RecoveryFile => Path.Combine(CompatibilityComponents.Root, "warp-session.json");
    public WarpConnectionInfo? Info => controller.Info;
    public bool Running => controller.Info is not null && !cancel.IsCancellationRequested;
    internal WarpSession(Action<string> log) => controller = new(new WarpCli(), VerifyAsync, log, Save);
    private static void Save(WarpOwnership? ownership)
    {
        if (ownership is null) { if (File.Exists(RecoveryFile)) File.Delete(RecoveryFile); return; }
        string root = CompatibilityComponents.Root;
        CompatibilityComponents.SecureDirectory(Path.GetDirectoryName(root)!, shared: true); CompatibilityComponents.SecureDirectory(root);
        if (File.Exists(RecoveryFile) && File.GetAttributes(RecoveryFile).HasFlag(FileAttributes.ReparsePoint)) throw new IOException("Geçersiz WARP oturum dosyası.");
        using var process = Process.GetCurrentProcess();
        string temporary = RecoveryFile + ".tmp";
        if (File.Exists(temporary) && File.GetAttributes(temporary).HasFlag(FileAttributes.ReparsePoint)) throw new IOException("Geçersiz WARP oturum geçici dosyası.");
        File.WriteAllText(temporary, JsonSerializer.Serialize(new WarpRecovery(process.Id, process.StartTime.ToUniversalTime(), ownership)));
        File.Move(temporary, RecoveryFile, true);
    }
    internal static async Task RecoverForCleanupAsync()
    {
        if (!File.Exists(RecoveryFile)) return;
        if (!WarpComponents.Installed) return; // The separate official client was already uninstalled.
        WarpComponents.VerifyCli();
        using var session = new WarpSession(_ => { });
        if (!session.lease.WaitOne(0)) throw new IOException("WARP oturumu açık. Önce SilNet'i tamamen kapat."); session.leased = true;
        CompatibilityComponents.AssertNoLinks(Path.GetDirectoryName(RecoveryFile)!);
        if (File.GetAttributes(RecoveryFile).HasFlag(FileAttributes.ReparsePoint)) throw new IOException("Geçersiz WARP kurtarma dosyası.");
        var recovery = JsonSerializer.Deserialize<WarpRecovery>(await File.ReadAllTextAsync(RecoveryFile)) ?? throw new IOException("WARP kurtarma kaydı okunamadı.");
        await session.controller.RecoverAsync(recovery.Ownership);
    }
    internal async Task<WarpConnectionInfo> ConnectAsync(bool consent)
    {
        if (!consent) throw new IOException("Cloudflare ilk kullanım onayı gerekli.");
        WarpComponents.VerifyCli();
        if (!lease.WaitOne(0)) throw new IOException("Başka bir SilNet oturumu WARP kullanıyor."); leased = true;
        if (File.Exists(RecoveryFile))
        {
            CompatibilityComponents.AssertNoLinks(Path.GetDirectoryName(RecoveryFile)!);
            var recovery = JsonSerializer.Deserialize<WarpRecovery>(await File.ReadAllTextAsync(RecoveryFile)) ?? throw new IOException("WARP kurtarma kaydı okunamadı.");
            bool alive = false;
            try { using var p = Process.GetProcessById(recovery.ProcessId); alive = p.StartTime.ToUniversalTime() == recovery.ProcessStart; } catch { }
            if (alive) throw new IOException("Önceki SilNet WARP oturumu hâlâ açık.");
            await controller.RecoverAsync(recovery.Ownership);
        }
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancel.Token); deadline.CancelAfter(TimeSpan.FromMinutes(3));
        return await controller.ConnectAsync(consent, deadline.Token);
    }
    internal Task<WarpConnectionInfo> HealthAsync(bool force = false) => controller.HealthAsync(cancel.Token, force);
    internal void Cancel() => cancel.Cancel();
    internal static string TraceLocation(string text)
    {
        if (text.Length > 16384) throw new IOException("WARP doğrulama yanıtı geçersiz.");
        var lines = text.Split('\n', StringSplitOptions.TrimEntries);
        if (!lines.Any(line => line is "warp=on" or "warp=plus")) throw new IOException("HTTPS isteği WARP tünelinden geçmedi.");
        string location = lines.FirstOrDefault(line => line.StartsWith("colo=", StringComparison.Ordinal))?[5..] ?? "";
        return location.Length == 3 && location.All(char.IsAsciiLetterUpper) ? location : "";
    }
    internal static async Task<string> VerifyAsync(CancellationToken ct)
    {
        using var client = new HttpClient(new SocketsHttpHandler { UseProxy = false, AllowAutoRedirect = false, ConnectTimeout = TimeSpan.FromSeconds(4) }) { Timeout = TimeSpan.FromSeconds(8) };
        using var response = await client.GetAsync("https://www.cloudflare.com/cdn-cgi/trace", HttpCompletionOption.ResponseHeadersRead, ct);
        response.EnsureSuccessStatusCode();
        await using var input = await response.Content.ReadAsStreamAsync(ct); using var memory = new MemoryStream(); byte[] buffer = new byte[2048]; int read;
        while ((read = await input.ReadAsync(buffer, ct)) > 0) { memory.Write(buffer, 0, read); if (memory.Length > 16384) throw new IOException("WARP doğrulama yanıtı sınırı aşıldı."); }
        return TraceLocation(System.Text.Encoding.UTF8.GetString(memory.ToArray()));
    }
    public void Dispose()
    {
        if (disposed) return; disposed = true; cancel.Cancel();
        try { Task.Run(controller.StopAsync).GetAwaiter().GetResult(); }
        finally { if (leased) { lease.Release(); leased = false; } lease.Dispose(); cancel.Dispose(); }
    }
}
