namespace SilNet;

public sealed record ProbeTarget(string Name, string Host);
public sealed record ConnectionAttempt(string? ProfileId, ProbeResult[] Results, bool Direct, bool DnsOnly = false);

internal static class ConnectionSearch
{
    internal static (int Reachable, int Success) Score(IEnumerable<ProbeResult> results) => (results.Count(x => x.TransportReachable), results.Count(x => x.Success));
    internal static async Task<ConnectionAttempt> RunAsync(string[] hosts, IEnumerable<string> candidates,
        Func<string[], CancellationToken, Task<ProbeResult[]>> probe,
        Func<string, CancellationToken, Task> start, Func<Task> pause, Func<Task> stop,
        Action<string> status, bool secureDns, CancellationToken token, Func<Task>? startDns = null)
    {
        if (hosts.Length == 0) throw new InvalidOperationException("En az bir hedef seçilmeli.");
        async Task<ProbeResult[]> Test(string[] selected)
        {
            var result = await probe(selected, token); token.ThrowIfCancellationRequested();
            if (result.Length != selected.Length || !selected.ToHashSet(StringComparer.OrdinalIgnoreCase).SetEquals(result.Select(x => x.Host)))
                throw new InvalidOperationException("Test hedeflerinin tamamı sonuçlanmadı.");
            return result;
        }
        try
        {
        var baseline = await Test(hosts);
        if (baseline.All(x => x.TransportReachable)) return new(null, baseline, true);
        if (!secureDns && baseline.Any(x => x.Detail.StartsWith("DNS engelleme")))
            throw new InvalidOperationException("DNS engeli algılandı. Ayarlar’dan seçili sitelerde şifreli DNS seçeneğini açıp tekrar dene.");
        ProbeResult[]? dnsResults = null;
        if (secureDns && startDns is not null)
        {
            token.ThrowIfCancellationRequested(); status("Önce yalnızca şifreli DNS deneniyor…");
            await startDns(); dnsResults = await Test(hosts);
            if (dnsResults.All(x => x.TransportReachable)) return new(null, dnsResults, false, true);
            await pause();
        }
        var unresolved = baseline.Where(x => !x.TransportReachable).Select(x => x.Host).ToHashSet(StringComparer.OrdinalIgnoreCase);
        string? best = null; var bestScore = Score(baseline);
        if (dnsResults is not null && Score(dnsResults).CompareTo(bestScore) > 0) bestScore = Score(dnsResults);
        foreach (string id in candidates.Distinct())
        {
            token.ThrowIfCancellationRequested(); status(Profile.Find(id).Name + " deneniyor…");
            try { await start(id, token); }
            catch (EngineCommandException ex) { status(ex.Message); continue; }
            var subset = unresolved.ToArray();
            var result = await Test(subset);
            var replacements = result.ToDictionary(x => x.Host, StringComparer.OrdinalIgnoreCase);
            var combined = baseline.Select(x => replacements.GetValueOrDefault(x.Host, x)).ToArray();
            if (result.All(x => x.TransportReachable))
            {
                // A winning candidate must also preserve access to previously reachable targets.
                combined = subset.Length == hosts.Length ? combined : await Test(hosts);
                if (combined.All(x => x.TransportReachable)) return new(id, combined, false);
                unresolved.UnionWith(combined.Where(x => !x.TransportReachable).Select(x => x.Host));
            }
            var score = Score(combined);
            if (score.CompareTo(bestScore) > 0) { bestScore = score; best = id; }
            await pause();
        }
        if (best is not null)
        {
            await start(best, token); var confirmed = await Test(hosts);
            if (Score(confirmed).CompareTo(Score(baseline)) > 0) return new(best, confirmed, false);
        }
        if (dnsResults is not null && startDns is not null && Score(dnsResults).CompareTo(Score(baseline)) > 0)
        {
            await startDns(); var confirmed = await Test(hosts);
            if (Score(confirmed).CompareTo(Score(baseline)) > 0) return new(null, confirmed, false, true);
        }
        await stop(); return new(null, baseline, false);
        }
        catch { try { await stop(); } catch { } throw; }
    }
}

internal sealed class RetainedResource<T> : IDisposable where T : class, IDisposable
{
    private T? value;
    private string? key;
    public T Ensure(string desiredKey, Func<T> create)
    {
        if (value is not null && key == desiredKey) return value;
        Dispose(); value = create(); key = desiredKey; return value;
    }
    public void Dispose() { var previous = value; value = null; key = null; previous?.Dispose(); }
}
