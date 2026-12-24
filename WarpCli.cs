using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.Json;

namespace SilNet;
internal interface IWarpCli
{
    Task<JsonElement> RunAsync(string[] arguments, CancellationToken ct);
}
internal sealed class WarpCli : IWarpCli
{
    public async Task<JsonElement> RunAsync(string[] arguments, CancellationToken ct)
    {
        var info = new ProcessStartInfo(WarpComponents.CliPath) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true, RedirectStandardInput = true };
        foreach (string arg in new[] { "--accept-tos", "--no-ansi", "--json" }.Concat(arguments)) info.ArgumentList.Add(arg);
        using var process = Process.Start(info) ?? throw new IOException("WARP komut istemcisi açılamadı.");
        process.StandardInput.Close();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct); timeout.CancelAfter(TimeSpan.FromSeconds(12));
        async Task<string> Read(StreamReader reader)
        {
            var value = new StringBuilder(); char[] buffer = new char[2048]; int read;
            while ((read = await reader.ReadAsync(buffer, timeout.Token)) > 0)
            { value.Append(buffer, 0, read); if (value.Length > 65536) throw new IOException("WARP komut yanıtı sınırı aşıldı."); }
            return value.ToString();
        }
        try
        {
            var output = Read(process.StandardOutput); var error = Read(process.StandardError);
            await Task.WhenAll(process.WaitForExitAsync(timeout.Token), output, error);
            if (process.ExitCode != 0) throw new IOException($"WARP {arguments[0]} komutu tamamlanamadı (kod {process.ExitCode}). Resmî istemci ve ağ bağlantısını kontrol et.");
            bool readOnly = arguments[0] is "status" or "settings" || arguments is ["registration", "organization"];
            if (!readOnly) return JsonSerializer.SerializeToElement(new { success = true });
            using var json = JsonDocument.Parse(await output); return json.RootElement.Clone();
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { throw new IOException("WARP hizmeti yanıt vermedi. Biraz bekleyip tekrar deneyebilirsin."); }
        finally { try { if (!process.HasExited) process.Kill(true); } catch { } }
    }
}
internal sealed record WarpPreferences(string Mode, string Protocol, bool ProtocolOverride, string? MasqueOptions, bool OptionsOverride)
{
    internal static WarpPreferences Parse(JsonElement root)
    {
        var values = root.GetProperty("settings"); var sources = root.GetProperty("sources");
        if (values.TryGetProperty("always_on", out var always) && always.GetBoolean() || values.TryGetProperty("switch_locked", out var locked) && locked.GetBoolean()) throw new IOException("Kuruluş tarafından yönetilen WARP ayarları SilNet tarafından değiştirilemez.");
        string mode = values.GetProperty("operation_mode").GetString() ?? "";
        if (mode is not ("warp" or "warp+doh" or "warp+dot" or "doh" or "dot" or "proxy" or "tunnel_only")) throw new IOException("WARP bağlantı modu tanınmadı.");
        string protocol = values.TryGetProperty("warp_tunnel_protocol", out var p) ? p.GetString() ?? "" : "masque";
        if (protocol is not ("masque" or "wireguard")) throw new IOException("WARP tünel protokolü tanınmadı.");
        static bool Overridden(JsonElement sources, string name) => sources.TryGetProperty(name, out var value) && value.GetString() is "override" or "consumer_overrides" or "user_set";
        bool protocolOverride = Overridden(sources, "warp_tunnel_protocol");
        string? options = values.TryGetProperty("masque_http_version", out var mo) ? mo.GetString() : null;
        options = options switch { null => null, "MASQUE (HTTP/2)" => "h2-only", "MASQUE (HTTP/3)" => "h3-only", _ when options.StartsWith("MASQUE (") && options.Contains("HTTP/3") && options.Contains("HTTP/2") => "h3-with-h2-fallback", _ => throw new IOException("WARP MASQUE seçeneği tanınmadı.") };
        bool optionsOverride = Overridden(sources, "masque_http_version");
        return new(mode, protocol, protocolOverride, options, optionsOverride);
    }
}
