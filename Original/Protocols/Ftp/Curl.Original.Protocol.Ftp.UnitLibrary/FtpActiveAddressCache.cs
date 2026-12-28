using System.Collections.Concurrent;

namespace Curl.Original.Protocol.Ftp;

/// <summary>
/// The <c>-P</c> addresses a run has resolved, remembered for the 60 seconds curl's DNS cache holds them: curl 8.24.0 writes
/// <c>Hostname H was found in DNS cache</c> before <c>EPRT</c> or <c>PORT</c> from the second active transfer on (BL-7517).
/// </summary>
internal sealed class FtpActiveAddressCache
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromSeconds(60);

    private readonly ConcurrentDictionary<string, long> resolved = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Tells whether <paramref name="host" /> was resolved within the lifetime, and remembers it when it was not.</summary>
    /// <param name="host">The name or address given to <c>-P</c>, or the control connection's address for <c>-P -</c>.</param>
    /// <param name="clock">The transfer's clock.</param>
    /// <returns><see langword="true" /> when the name is still cached.</returns>
    internal bool FindOrRemember(string host, TimeProvider clock)
    {
        if (resolved.TryGetValue(host, out long added) && clock.GetElapsedTime(added) < Lifetime)
        {
            return true;
        }

        resolved[host] = clock.GetTimestamp();
        return false;
    }
}
