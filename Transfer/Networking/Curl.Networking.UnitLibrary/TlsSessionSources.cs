namespace Curl.Networking;

/// <summary>
/// The last completed handshake with each server or on each connection, whose session an FTP data connection resumes (ADR-1468).
/// Past <see cref="MaximumBeforeClosedAreDropped" /> the oldest whose connection has closed are dropped, so a long run does not keep
/// one for every server it visits; that of an open connection stays, because a data connection may still need it (ADR-1927).
/// </summary>
internal sealed class TlsSessionSources
{
    /// <summary>How many are kept before the closed ones are dropped: as many as <see cref="TlsSessionCache.MaximumPeers" />.</summary>
    internal const int MaximumBeforeClosedAreDropped = TlsSessionCache.MaximumPeers;

    private readonly List<(string Key, TlsSessionSource Source)> _oldestFirst = [];

    // -Z transfers share one provider.
    private readonly Lock _gate = new();

    /// <summary>Remembers <paramref name="source" /> under <paramref name="key" />, in place of what was there.</summary>
    /// <param name="key">What names the server or the connection.</param>
    /// <param name="source">The completed handshake.</param>
    internal void Remember(string key, TlsSessionSource source)
    {
        lock (_gate)
        {
            _oldestFirst.RemoveAll(held => held.Key == key);
            _oldestFirst.Add((key, source));
            DropOldestClosed(_oldestFirst.Count - MaximumBeforeClosedAreDropped);
        }
    }

    private void DropOldestClosed(int excess)
    {
        foreach (var closed in _oldestFirst.Where(held => held.Source.IsClosed).Take(excess).ToList())
        {
            _oldestFirst.Remove(closed);
        }
    }

    /// <summary>Finds what <see cref="Remember" /> last kept under <paramref name="key" />.</summary>
    /// <param name="key">What names the server or the connection.</param>
    /// <returns>The handshake, or <see langword="null" /> when none is kept.</returns>
    internal TlsSessionSource? Find(string key)
    {
        lock (_gate)
        {
            return _oldestFirst.Find(held => held.Key == key).Source;
        }
    }
}
