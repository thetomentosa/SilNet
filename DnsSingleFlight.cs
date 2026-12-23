using System.Collections.Concurrent;

namespace SilNet;
// Only coalesce queries while their upstream request is running. Completed DNS
// packets are not cached with stale TTLs; Windows/app resolvers handle DNS TTLs.
internal sealed class DnsSingleFlight
{
    private readonly ConcurrentDictionary<string, Lazy<Task<byte[]>>> pending = new();
    public async Task<byte[]> ResolveAsync(string key, Func<Task<byte[]>> resolve)
    {
        var entry = pending.GetOrAdd(key, _ => new Lazy<Task<byte[]>>(resolve));
        try { return await entry.Value; }
        finally { pending.TryRemove(new KeyValuePair<string, Lazy<Task<byte[]>>>(key, entry)); }
    }
}
