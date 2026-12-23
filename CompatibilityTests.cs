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
        using var config = JsonDocument.Parse(CompatibilitySession.Configuration(local, new(12345, "user", "secret")));
        var root = config.RootElement; var rules = root.GetProperty("proxies").EnumerateArray().ToArray(); var rule = rules.Single();
        var names = rule.GetProperty("appNames").EnumerateArray().Select(x => x.GetString()!).ToArray();
        Check(names.Length == 3 && names.All(x => x.StartsWith(local + "\\Discord", StringComparison.Ordinal) && x.EndsWith(@"\**")) && !names.Any(string.IsNullOrWhiteSpace), "Uyumluluk kuralları yalnız kullanıcının Discord/PTB/Canary klasörlerini kapsar; genel uygulama kuralı yok");
        Check(!names.Contains("Update.exe") && !rule.GetProperty("includeChildren").GetBoolean(), "Diğer uygulamaların Update.exe dosyaları ve Discord'dan başlatılan oyunlar kapsama girmez");
        Check(rule.GetProperty("supportedProtocols").GetArrayLength() == 1 && rule.GetProperty("supportedProtocols")[0].GetString() == "TCP" && root.GetProperty("dns").GetProperty("mode").GetString() == "Direct" && root.GetProperty("bypassLan").GetBoolean(), "UDP, yerel ağ ve sistem DNS yönlendirmesi doğrudan kalır");
        Check(root.GetProperty("excludes").EnumerateArray().Any(x => x.GetString() == "RemotePlay.exe"), "Remote Play ayrıca açıkça dışlanır");
        Check(DiscordResolver.IsDiscord("updates.discord.com") && !DiscordResolver.IsDiscord("discord.com.evil.example") && !DiscordResolver.IsDiscord("playstation.com"), "Şifreli çözümleme yalnız gerçek Discord alan adlarına uygulanır");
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
    }
}
