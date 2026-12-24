using System.Buffers.Binary;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;

namespace SilNet;
internal static class CompatibilityTests
{
    internal static byte[] Hello(string host)
    {
        byte[] name = Encoding.ASCII.GetBytes(host); using var body = new MemoryStream();
        body.Write(new byte[] { 3, 3 }); body.Write(new byte[32]); body.WriteByte(0);
        body.Write(new byte[] { 0, 2, 0x13, 1, 1, 0 });
        void Length(int n) { body.WriteByte((byte)(n >> 8)); body.WriteByte((byte)n); }
        Length(name.Length + 9); Length(0); Length(name.Length + 5); Length(name.Length + 3); body.WriteByte(0); Length(name.Length); body.Write(name);
        byte[] message = new byte[body.Length + 4]; message[0] = 1; message[1] = (byte)(body.Length >> 16); message[2] = (byte)(body.Length >> 8); message[3] = (byte)body.Length; body.ToArray().CopyTo(message, 4); return message;
    }
    internal static byte[] Record(byte[] bytes)
    {
        byte[] result = new byte[bytes.Length + 5]; result[0] = 22; result[1] = result[2] = 3;
        BinaryPrimitives.WriteUInt16BigEndian(result.AsSpan(3), (ushort)bytes.Length); bytes.CopyTo(result, 5); return result;
    }
    internal static async Task RunAsync(List<string> checks)
    {
        void Check(bool ok, string label) { if (!ok) throw new Exception("FAIL: " + label); checks.Add("PASS: " + label); }
        const string local = @"C:\Users\Test User\AppData\Local";
        using var config = JsonDocument.Parse(CompatibilitySession.Configuration(local, new(12345, "user", "secret"), options: new() { Roblox = false }));
        var root = config.RootElement; var rules = root.GetProperty("proxies").EnumerateArray().ToArray(); var rule = rules.Single();
        var names = rule.GetProperty("appNames").EnumerateArray().Select(x => x.GetString()!).ToArray();
        Check(names.Length == 3 && names.All(x => x.StartsWith(local + "\\Discord", StringComparison.Ordinal) && x.EndsWith(@"\**")) && !names.Any(string.IsNullOrWhiteSpace), "Uyumluluk kuralları yalnız kullanıcının Discord/PTB/Canary klasörlerini kapsar; genel uygulama kuralı yok");
        Check(!names.Contains("Update.exe") && !rule.GetProperty("includeChildren").GetBoolean(), "Diğer uygulamaların Update.exe dosyaları ve Discord'dan başlatılan oyunlar kapsama girmez");
        Check(rule.GetProperty("supportedProtocols").GetArrayLength() == 1 && rule.GetProperty("supportedProtocols")[0].GetString() == "TCP" && root.GetProperty("dns").GetProperty("mode").GetString() == "Direct" && root.GetProperty("bypassLan").GetBoolean(), "UDP, yerel ağ ve sistem DNS yönlendirmesi doğrudan kalır");
        Check(root.GetProperty("excludes").EnumerateArray().Any(x => x.GetString() == "RemotePlay.exe"), "Remote Play ayrıca açıkça dışlanır");
        using var resolver = new CompatibilityResolver(new CompatibilityOptions().Hosts);
        Check(resolver.Matches("updates.discord.com") && resolver.Matches("clientsettingscdn.roblox.com") && resolver.Matches("setup.rbxcdn.com") && !resolver.Matches("roblox.com.evil.example") && !resolver.Matches("discord.com.evil.example") && !resolver.Matches("playstation.com"), "Şifreli çözümleme yalnız seçili Discord/Roblox alan adlarına uygulanır");
        using var discordOnly = new CompatibilityResolver(new CompatibilityOptions { Roblox = false }.Hosts);
        Check(!discordOnly.Matches("roblox.com"), "Seçilmeyen Roblox şifreli DNS kapsamına alınmaz");
        var custom = new CompatibilityOptions { Executables = [@"D:\My Games\SelectedGame.exe"], Domains = ["login.example.org"] }.Validate();
        var patterns = custom.Patterns(local, @"C:\Program Files", @"C:\Program Files (x86)");
        Check(patterns.Any(p => p == local + @"\Roblox\Versions\**\RobloxPlayerBeta.exe") && patterns.Any(p => p.Contains(@"WindowsApps\ROBLOXCORPORATION.ROBLOX_*")) && patterns.Contains(@"**\D:\My Games\SelectedGame.exe"), "Roblox sürüm/Store kuralları ve özel oyunun tam dosya yolu oluşturulur");
        Check(!patterns.Contains("Update.exe") && !patterns.Contains("") && !patterns.Any(p => p.EndsWith(@"\chrome.exe")), "Genel tarayıcı, güncelleyici veya tüm oyunları kapsayan kural eklenmez");
        Check(JsonSerializer.Deserialize<Settings>("{\"CompatibilityMode\":true}")!.Compatibility.Roblox, "0.7.0 ayarları yeni seçenek olmadan yüklenirken Roblox varsayılan olarak etkinleşir");
        foreach (string invalid in new[] { @"C:\Games\*.exe", @"\\server\game.exe", @"C:\Games\RemotePlay.exe", @"C:\Games\game.exe:stream.exe" })
        {
            bool blocked = false; try { CompatibilityOptions.Executable(invalid); } catch (IOException) { blocked = true; }
            Check(blocked, "Geçersiz/korunan uygulama yolu reddedilir: " + invalid);
        }
        Check(custom.TestHosts.Contains("discord.com") && custom.TestHosts.Contains("roblox.com") && custom.TestHosts.Contains("login.example.org"), "Bağlantı testi bütün seçili uyumluluk hedeflerini kapsar");
        Check(CompatibilityComponents.Packages.Length == 4 && CompatibilityComponents.Packages.All(p => CompatibilityComponents.TrustedDownload(new(p.Url)) && p.Sha256.Length == 64 && p.Size > 0), "Dört gerekli bileşenin resmi URL, sabit sürüm ve SHA-256 bilgisi mevcut");
        bool rejected = false; try { await CompatibilityComponents.InstallAsync("../outside", _ => { }); } catch (IOException) { rejected = true; }
        Check(rejected, "Geçersiz kurulum kimliği herhangi bir dosya değişmeden reddedilir");
        var hello = Hello("updates.discord.com");
        Check(CompatibilityProxy.ClientHelloName(hello) == "updates.discord.com" && CompatibilityProxy.ClientHelloName(hello.AsSpan(0, 10)) is null, "ClientHello adı okunur; eksik veri güvenli biçimde reddedilir");
        byte[] fragmented = Record(hello[..17]).Concat(Record(hello[17..])).ToArray();
        var captured = await CompatibilityProxy.ReadHelloAsync(new MemoryStream(fragmented), default);
        Check(captured.Host == "updates.discord.com" && captured.Bytes.SequenceEqual(fragmented), "Birden fazla TLS kaydına bölünmüş ClientHello değiştirilmeden aktarılır");
        using var plain = new MemoryStream("HTTP data"u8.ToArray()); var prefix = await CompatibilityProxy.ReadHelloAsync(plain, default);
        Check(prefix.Host is null && prefix.Bytes.SequenceEqual("H"u8.ToArray()) && plain.Position == 1, "TLS olmayan veri değiştirilmez ve gereksiz okunmaz");
        using var proxy = new CompatibilityProxy(1);
        using var client = new TcpClient(); await client.ConnectAsync(IPAddress.Loopback, proxy.Info.Port);
        await client.GetStream().WriteAsync(new byte[] { 5, 1, 0 }); byte[] reply = new byte[2]; await client.GetStream().ReadExactlyAsync(reply);
        Check(reply.SequenceEqual(new byte[] { 5, 255 }) && proxy.Connections == 0, "Yerel uyumluluk proxy'si kimliksiz SOCKS istemcisini kabul etmez");
        Check(((IPEndPoint)client.Client.RemoteEndPoint!).Address.MapToIPv4().Equals(IPAddress.Loopback), "Uyumluluk proxy'si yalnızca loopback üzerinde dinler");
        Check(CompatibilityFirewall.ListeningPorts(Environment.ProcessId).Contains(proxy.Info.Port), "TCP port tespiti yalnız istenen sürecin gerçek dinleme portlarını okur");
        await RelayAsync();
        Check(true, "Kimlik doğrulamalı SOCKS oturumu üst proxy ile el sıkışır ve veriyi iki yönde değiştirmeden aktarır");
    }
    private static async Task RelayAsync()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5)); var ct = timeout.Token;
        using var upstream = new TcpListener(IPAddress.Loopback, 0); upstream.Start();
        using var relay = new CompatibilityProxy(((IPEndPoint)upstream.LocalEndpoint).Port);
        var server = Task.Run(async () =>
        {
            using var accepted = await upstream.AcceptTcpClientAsync(ct); var stream = accepted.GetStream();
            byte[] greeting = new byte[3]; await stream.ReadExactlyAsync(greeting, ct);
            if (!greeting.SequenceEqual(new byte[] { 5, 1, 0 })) throw new IOException("Upstream greeting");
            await stream.WriteAsync(new byte[] { 5, 0 }, ct);
            byte[] connect = new byte[10]; await stream.ReadExactlyAsync(connect, ct);
            if (!connect.SequenceEqual(new byte[] { 5, 1, 0, 1, 192, 0, 2, 1, 0, 80 })) throw new IOException("Upstream CONNECT");
            await stream.WriteAsync(new byte[] { 5, 0, 0, 1, 127, 0, 0, 1, 0, 0 }, ct);
            byte[] payload = new byte[4]; await stream.ReadExactlyAsync(payload, ct);
            if (!payload.SequenceEqual("ping"u8.ToArray())) throw new IOException("Relay payload");
            await stream.WriteAsync("pong"u8.ToArray(), ct);
        }, ct);
        using var client = new TcpClient(); await client.ConnectAsync(IPAddress.Loopback, relay.Info.Port, ct); var input = client.GetStream();
        await input.WriteAsync(new byte[] { 5, 1, 2 }, ct); byte[] response = new byte[2]; await input.ReadExactlyAsync(response, ct);
        if (!response.SequenceEqual(new byte[] { 5, 2 })) throw new IOException("Auth method");
        byte[] user = Encoding.ASCII.GetBytes(relay.Info.Username), password = Encoding.ASCII.GetBytes(relay.Info.Password);
        await input.WriteAsync(new byte[] { 1, (byte)user.Length }.Concat(user).Concat(new[] { (byte)password.Length }).Concat(password).ToArray(), ct);
        await input.ReadExactlyAsync(response, ct); if (!response.SequenceEqual(new byte[] { 1, 0 })) throw new IOException("Auth result");
        await input.WriteAsync(new byte[] { 5, 1, 0, 1, 192, 0, 2, 1, 0, 80 }, ct);
        byte[] reply = new byte[10]; await input.ReadExactlyAsync(reply, ct); if (reply[1] != 0) throw new IOException("CONNECT reply");
        await input.WriteAsync("ping"u8.ToArray(), ct); byte[] result = new byte[4]; await input.ReadExactlyAsync(result, ct);
        if (!result.SequenceEqual("pong"u8.ToArray()) || relay.Connections != 1) throw new IOException("Relay response");
        await server;
    }
}
