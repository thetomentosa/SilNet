using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace SilNet;
public sealed record ProxyConnectionInfo(int Port, string Username, string Password)
{
    public IWebProxy CreateProxy() => new WebProxy($"socks5://127.0.0.1:{Port}") { Credentials = new NetworkCredential(Username, Password) };
}
internal sealed class CompatibilityResolver : IDisposable
{
    private readonly HttpClient google = Client("8.8.8.8"), cloudflare = Client("1.1.1.1");
    private readonly ConcurrentDictionary<string, (IPAddress Ip, DateTimeOffset Until)> cache = new();
    private readonly string[] hosts;
    internal CompatibilityResolver(string[] hosts) => this.hosts = hosts.Select(Domains.Normalize).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
    internal bool Matches(string host) => DnsBypass.Matches(host, hosts);
    private static HttpClient Client(string ip) => new(new SocketsHttpHandler
    {
        UseProxy = false, AllowAutoRedirect = false, ConnectTimeout = TimeSpan.FromSeconds(4),
        ConnectCallback = async (context, ct) =>
        {
            var socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
            try { await socket.ConnectAsync(new IPEndPoint(IPAddress.Parse(ip), context.DnsEndPoint.Port), ct); return new NetworkStream(socket, true); }
            catch { socket.Dispose(); throw; }
        }
    }) { Timeout = TimeSpan.FromSeconds(5) };
    internal async Task<IPAddress> ResolveAsync(string host, CancellationToken token)
    {
        host = Domains.Normalize(host);
        if (!Matches(host)) throw new IOException("Uyumluluk çözümleyicisi yalnızca seçili alan adlarını işler.");
        if (cache.TryGetValue(host, out var saved) && saved.Until > DateTimeOffset.UtcNow) return saved.Ip;
        foreach (var endpoint in new[] { (google, "https://dns.google/resolve"), (cloudflare, "https://cloudflare-dns.com/dns-query") })
        {
            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Get, endpoint.Item2 + "?name=" + Uri.EscapeDataString(host) + "&type=A");
                request.Headers.Accept.ParseAdd("application/dns-json");
                using var response = await endpoint.Item1.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token); response.EnsureSuccessStatusCode();
                if (response.Content.Headers.ContentLength > 32768) throw new IOException("DNS yanıtı çok büyük.");
                await using var stream = await response.Content.ReadAsStreamAsync(token);
                using var memory = new MemoryStream(); byte[] buffer = new byte[4096]; int read;
                while ((read = await stream.ReadAsync(buffer, token)) > 0) { await memory.WriteAsync(buffer.AsMemory(0, read), token); if (memory.Length > 32768) throw new IOException("DNS sınırı aşıldı."); }
                using var json = JsonDocument.Parse(memory.ToArray());
                if (json.RootElement.GetProperty("Status").GetInt32() != 0) continue;
                foreach (var answer in json.RootElement.GetProperty("Answer").EnumerateArray())
                    if (answer.GetProperty("type").GetInt32() == 1 && IPAddress.TryParse(answer.GetProperty("data").GetString(), out var ip) && PublicAddress(ip))
                    {
                        int ttl = Math.Clamp(answer.GetProperty("TTL").GetInt32(), 0, 60);
                        if (cache.Count > 256) cache.Clear();
                        if (ttl > 0) cache[host] = (ip, DateTimeOffset.UtcNow.AddSeconds(ttl)); return ip;
                    }
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { throw; }
            catch (Exception ex) when (ex is HttpRequestException or IOException or JsonException or OperationCanceledException or KeyNotFoundException) { }
        }
        throw new IOException("Seçili alan adı şifreli DNS üzerinden çözümlenemedi.");
    }
    private static bool PublicAddress(IPAddress ip)
    {
        if (ip.AddressFamily != AddressFamily.InterNetwork) return false;
        var b = ip.GetAddressBytes();
        return b[0] is not (0 or 10 or 127) && b[0] < 224 && !(b[0] == 192 && b[1] == 168) && !(b[0] == 172 && b[1] is >= 16 and <= 31) && !(b[0] == 169 && b[1] == 254);
    }
    public void Dispose() { google.Dispose(); cloudflare.Dispose(); }
}

internal sealed class CompatibilityProxy : IDisposable
{
    private readonly TcpListener listener = new(IPAddress.Loopback, 0);
    private readonly CancellationTokenSource stop = new();
    private readonly ConcurrentDictionary<TcpClient, byte> clients = new();
    private readonly SemaphoreSlim limit = new(128);
    private readonly CompatibilityResolver resolver;
    private readonly int upstreamPort;
    private long accepted;
    internal long Attempts;
    internal string LastFailure = "none";
    public long Connections => Interlocked.Read(ref accepted);
    public ProxyConnectionInfo Info { get; }
    public CompatibilityProxy(int upstreamPort, string[]? hosts = null)
    {
        this.upstreamPort = upstreamPort; resolver = new CompatibilityResolver(hosts ?? new CompatibilityOptions().Hosts); listener.Start();
        Info = new(((IPEndPoint)listener.LocalEndpoint).Port, Convert.ToHexString(RandomNumberGenerator.GetBytes(16)), Convert.ToHexString(RandomNumberGenerator.GetBytes(24)));
        _ = AcceptAsync();
    }
    private async Task AcceptAsync()
    {
        try
        {
            while (!stop.IsCancellationRequested)
            {
                var client = await listener.AcceptTcpClientAsync(stop.Token);
                Interlocked.Increment(ref Attempts);
                if (!limit.Wait(0)) { client.Dispose(); continue; }
                clients[client] = 0; _ = ServeAsync(client);
            }
        }
        catch (Exception ex) when (ex is OperationCanceledException or SocketException or ObjectDisposedException) { }
    }
    private static async Task<byte[]> Read(Stream stream, int length, CancellationToken token)
    { byte[] bytes = new byte[length]; await stream.ReadExactlyAsync(bytes, token); return bytes; }
    private async Task ServeAsync(TcpClient client)
    {
        using (client)
        using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(stop.Token))
        {
            timeout.CancelAfter(TimeSpan.FromSeconds(20)); var token = timeout.Token;
            try
            {
                var input = client.GetStream(); var greeting = await Read(input, 2, token);
                if (greeting[0] != 5 || greeting[1] == 0) throw new IOException("Geçersiz SOCKS bağlantısı.");
                var methods = await Read(input, greeting[1], token);
                if (!methods.Contains((byte)2)) { await input.WriteAsync(new byte[] { 5, 255 }, token); return; }
                await input.WriteAsync(new byte[] { 5, 2 }, token);
                var auth = await Read(input, 2, token);
                if (auth[0] != 1 || auth[1] == 0) return;
                byte[] user = await Read(input, auth[1], token); int passwordLength = (await Read(input, 1, token))[0]; byte[] password = await Read(input, passwordLength, token);
                if (!CryptographicOperations.FixedTimeEquals(user, Encoding.ASCII.GetBytes(Info.Username)) || !CryptographicOperations.FixedTimeEquals(password, Encoding.ASCII.GetBytes(Info.Password))) { await input.WriteAsync(new byte[] { 1, 1 }, token); return; }
                await input.WriteAsync(new byte[] { 1, 0 }, token);
                var header = await Read(input, 4, token); if (header[0] != 5 || header[1] != 1 || header[2] != 0) return;
                string host = header[3] switch
                {
                    1 => new IPAddress(await Read(input, 4, token)).ToString(),
                    4 => new IPAddress(await Read(input, 16, token)).ToString(),
                    3 => Encoding.ASCII.GetString(await Read(input, (await Read(input, 1, token))[0], token)),
                    _ => throw new IOException("SOCKS adres türü desteklenmiyor.")
                };
                int port = BinaryPrimitives.ReadUInt16BigEndian(await Read(input, 2, token)); if (port == 0) return;
                bool domain = !IPAddress.TryParse(host, out var address);
                if (domain) address = await resolver.ResolveAsync(host, token);
                // Transparent redirection gives an IP, not a domain. Inspect only the
                // plaintext ClientHello name; encrypted records/certificates are untouched.
                await input.WriteAsync(new byte[] { 5, 0, 0, 1, 127, 0, 0, 1, 0, 0 }, token);
                byte[] prefix = [];
                if (!domain && port == 443)
                {
                    var hello = await ReadHelloAsync(input, token); prefix = hello.Bytes;
                    if (hello.Host is { } sni && resolver.Matches(sni)) address = await resolver.ResolveAsync(sni, token);
                }
                using var upstream = await OpenUpstreamAsync(upstreamPort, address!, port, token);
                var output = upstream.GetStream(); if (prefix.Length > 0) await output.WriteAsync(prefix, token);
                Interlocked.Increment(ref accepted); timeout.CancelAfter(Timeout.InfiniteTimeSpan);
                using var relay = CancellationTokenSource.CreateLinkedTokenSource(stop.Token);
                var send = input.CopyToAsync(output, relay.Token); var receive = output.CopyToAsync(input, relay.Token);
                await Task.WhenAny(send, receive); relay.Cancel();
                try { await Task.WhenAll(send, receive); } catch (Exception ex) when (ex is IOException or OperationCanceledException) { }
            }
            catch (Exception ex) when (ex is IOException or SocketException or OperationCanceledException or ObjectDisposedException or ArgumentException) { LastFailure = ex.GetType().Name + ": " + ex.Message; }
            finally { clients.TryRemove(client, out _); limit.Release(); }
        }
    }
    private static async Task<TcpClient> OpenUpstreamAsync(int proxyPort, IPAddress target, int port, CancellationToken token)
    {
        var client = new TcpClient(AddressFamily.InterNetwork);
        try
        {
            await client.ConnectAsync(IPAddress.Loopback, proxyPort, token); var stream = client.GetStream();
            await stream.WriteAsync(new byte[] { 5, 1, 0 }, token); var method = await Read(stream, 2, token); if (method[0] != 5 || method[1] != 0) throw new IOException("ByeDPI hazır değil.");
            byte[] ip = target.GetAddressBytes(), request = new byte[6 + ip.Length]; request[0] = 5; request[1] = 1; request[3] = (byte)(ip.Length == 4 ? 1 : 4); ip.CopyTo(request, 4); BinaryPrimitives.WriteUInt16BigEndian(request.AsSpan(4 + ip.Length), (ushort)port);
            await stream.WriteAsync(request, token); var reply = await Read(stream, 4, token);
            if (reply[0] != 5 || reply[1] != 0) throw new IOException("Hedefe bağlantı kurulamadı.");
            int length = reply[3] switch { 1 => 4, 4 => 16, 3 => (await Read(stream, 1, token))[0], _ => throw new IOException("Geçersiz SOCKS yanıtı.") };
            await Read(stream, length + 2, token); return client;
        }
        catch { client.Dispose(); throw; }
    }
    internal static async Task<(byte[] Bytes, string? Host)> ReadHelloAsync(Stream stream, CancellationToken token)
    {
        using var raw = new MemoryStream(); using var handshake = new MemoryStream();
        while (raw.Length < 65536)
        {
            var first = await Read(stream, 1, token); raw.Write(first);
            if (first[0] != 22) return (raw.ToArray(), null);
            var rest = await Read(stream, 4, token); raw.Write(rest);
            int length = BinaryPrimitives.ReadUInt16BigEndian(rest.AsSpan(2));
            if (rest[0] != 3 || length > 16640 || raw.Length + length > 65536) return (raw.ToArray(), null);
            var data = await Read(stream, length, token); raw.Write(data); handshake.Write(data);
            byte[] body = handshake.ToArray();
            if (body.Length >= 4 && body.Length >= 4 + (body[1] << 16 | body[2] << 8 | body[3])) return (raw.ToArray(), ClientHelloName(body));
        }
        return (raw.ToArray(), null);
    }
    internal static string? ClientHelloName(ReadOnlySpan<byte> hello)
    {
        try
        {
            if (hello.Length < 39 || hello[0] != 1) return null;
            int p = 38; int session = hello[p++]; p += session;
            int ciphers = BinaryPrimitives.ReadUInt16BigEndian(hello.Slice(p, 2)); p += 2 + ciphers;
            int compression = hello[p++]; p += compression;
            int extensions = BinaryPrimitives.ReadUInt16BigEndian(hello.Slice(p, 2)); p += 2; int end = checked(p + extensions);
            if (end > hello.Length) return null;
            while (p + 4 <= end)
            {
                int type = BinaryPrimitives.ReadUInt16BigEndian(hello.Slice(p, 2)), length = BinaryPrimitives.ReadUInt16BigEndian(hello.Slice(p + 2, 2)); p += 4;
                if (p + length > end) return null;
                if (type == 0 && length >= 5)
                {
                    if (hello[p + 2] != 0) return null;
                    int nameLength = BinaryPrimitives.ReadUInt16BigEndian(hello.Slice(p + 3, 2));
                    if (nameLength == 0 || nameLength + 5 > length) return null;
                    return Domains.Normalize(Encoding.ASCII.GetString(hello.Slice(p + 5, nameLength)));
                }
                p += length;
            }
        }
        catch (Exception ex) when (ex is ArgumentOutOfRangeException or IndexOutOfRangeException or InvalidDataException or OverflowException) { }
        return null;
    }
    public void Dispose()
    {
        stop.Cancel(); listener.Stop(); foreach (var client in clients.Keys) client.Dispose(); resolver.Dispose();
    }
}
