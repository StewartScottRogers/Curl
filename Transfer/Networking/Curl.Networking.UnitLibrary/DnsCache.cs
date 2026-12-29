using System.Collections.Concurrent;

namespace Curl.Networking;

/// <summary>
/// curl 8.21.0's DNS cache for one run: the host and port pairs resolved, and the <c>--resolve</c>
/// entries loaded, keyed on <c>host:port</c> without regard to letter case. curl keeps one for the
/// whole command line, so a later <c>-:</c>/<c>--next</c> option group answers a host an earlier
/// group resolved, or an earlier group's <c>--resolve</c> entry (a <c>+</c> one included), from it
/// and reports <c>Hostname H was found in DNS cache</c> (measured, BL-1053). Hand one to every
/// group's <see cref="TcpConnector" /> to share it; a connector given none keeps one of its own. A
/// <c>tftp://</c> transfer's <see cref="UdpDatagramConnector" /> answers from it and adds to it too
/// (<see cref="UdpDatagramConnector.WithDnsCache" />, BL-7547).
/// </summary>
public sealed class DnsCache
{
    private readonly ConcurrentDictionary<string, DnsCacheEntry> _entries = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, int> _failedLookUps = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Gets the entry cached for <paramref name="key" />, or <see langword="null" />.</summary>
    internal DnsCacheEntry? Find(string key) => _entries.GetValueOrDefault(key);

    /// <summary>
    /// Gets the entry that answers for <paramref name="host" /> and <paramref name="port" />: the pair's own, else the
    /// one a <c>--resolve *:port</c> entry left for every host; <see langword="null" /> for neither.
    /// </summary>
    internal DnsCacheEntry? FindFor(string host, int port) => Find(KeyOf(host, port)) ?? Find(KeyOf("*", port));

    /// <summary>Gives the key an entry for <paramref name="host" /> and <paramref name="port" /> is cached under.</summary>
    internal static string KeyOf(string host, int port) => $"{host}:{port}";

    /// <summary>Tells whether an entry is cached for <paramref name="key" />.</summary>
    internal bool Contains(string key) => _entries.ContainsKey(key);

    /// <summary>Caches <paramref name="entry" /> for <paramref name="key" />, in place of any entry there.</summary>
    internal void Store(string key, DnsCacheEntry entry) => _entries[key] = entry;

    /// <summary>
    /// Counts one more look-up for <paramref name="key" /> that answered no address, and gives how many
    /// there have been, which decides when a negative entry is cached (ADR-1505).
    /// </summary>
    internal int CountFailedLookUp(string key) => _failedLookUps.AddOrUpdate(key, 1, static (_, failures) => failures + 1);

    /// <summary>Drops the entry cached for <paramref name="key" />, if there is one, and its failed look-up count.</summary>
    internal void Remove(string key)
    {
        _entries.TryRemove(key, out _);
        _failedLookUps.TryRemove(key, out _);
    }

    /// <summary>
    /// Drops every entry, <c>--resolve</c> ones included, as libcurl's <c>CURLMNWC_CLEAR_DNS</c> empties
    /// its DNS cache when the network changed, and every failed look-up count; the next lookup of every
    /// name resolves it again.
    /// </summary>
    public void Clear()
    {
        _entries.Clear();
        _failedLookUps.Clear();
    }
}
