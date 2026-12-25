using Curl.Tls;

namespace Curl.Networking;

/// <summary>
/// Which servers' sessions <see cref="TlsSessionCache" /> still holds once a run has visited more than
/// <see cref="TlsSessionCache.MaximumPeers" />, measured with curl 8.24.0 over TLS 1.2 and TLS 1.3 (BL-7326, ADR-1927).
/// </summary>
[TestClass]
public sealed class TlsSessionCachePeerLimitTests
{
    private static readonly DateTimeOffset Made = DateTimeOffset.FromUnixTimeSeconds(1_800_000_000);

    // "1-25 1" visits servers 1 to 25, then 1 again; what counts is whether the last visit resumes.
    [TestMethod]
    [DataRow("1-25 1", true)]
    [DataRow("1-26 1", false)]
    [DataRow("1-26 2", true)]
    [DataRow("1-25 1 26 1", true)]
    [DataRow("1-25 1 26 2", false)]
    [DataRow("1-27 26", false)]
    [DataRow("1-27 27", true)]
    [DataRow("1-27 2", true)]
    [DataRow("1-25 1-25 26 1", false)]
    [DataRow("1-25 1-25 26 2", true)]
    [DataRow("1-25 1-25 26 27 26", false)]
    [DataRow("1-25 1-25 26 27 2", true)]
    public void Visits_ToManyServers_ResumeOnlyWhereCurlDoes(string visits, bool resumes)
    {
        foreach (Func<TlsSessionCache, int, bool> visit in new Func<TlsSessionCache, int, bool>[] { VisitOverTls12, VisitOverTls13 })
        {
            TlsSessionCache cache = new(new FixedClock());

            // ToList, because Select(...).Last() would make the last visit alone.
            bool last = ServersOf(visits).Select(server => visit(cache, server)).ToList()[^1];

            Assert.AreEqual(resumes, last, visit.Method.Name);
        }
    }

    // A server whose sessions are gone gives up its place before any that still holds one.
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ANewServer_TakesThePlaceOfOneWithoutASession(bool refused)
    {
        TlsSessionCache cache = new(new FixedClock());
        foreach (int server in ServersOf("1-25"))
        {
            VisitOverTls13(cache, server);
        }

        if (refused)
        {
            cache.RemoveAll(KeyOf(10));
        }
        else
        {
            _ = cache.Take(KeyOf(10));
        }

        VisitOverTls13(cache, 26);

        Assert.HasCount(TlsSessionCache.MaximumPeers, cache.ListSessions());
        Assert.AreEqual(KeyOf(26), cache.ListSessions()[9].PeerKey);
        Assert.IsNotNull(cache.Take(KeyOf(1)));
    }

    // A refused server starts again as one never taken from.
    [TestMethod]
    public void RemoveAll_ForgetsThatThePeerWasUsed()
    {
        TlsSessionCache cache = new(new FixedClock());
        foreach (int server in ServersOf("1-25 2-25 1"))
        {
            VisitOverTls12(cache, server);
        }

        cache.RemoveAll(KeyOf(1));
        VisitOverTls12(cache, 1);
        VisitOverTls12(cache, 26);

        Assert.IsNull(cache.FindTls12(KeyOf(1)));
        Assert.IsNotNull(cache.FindTls12(KeyOf(2)));
    }

    [TestMethod]
    public void ImportSession_OfMorePeersThanTheLimit_KeepsNoMore()
    {
        TlsSessionCache from = new(new FixedClock());
        TlsSessionCache to = new(new FixedClock());
        foreach (int server in ServersOf("1-27"))
        {
            from.Add(KeyOf(server), Session());
            HeldTlsSession session = from.ListSessions().Single(held => held.PeerKey == KeyOf(server));

            Assert.AreEqual(0, to.ImportSession(null, session.SaltAndHmac, session.PackedSession));
        }

        Assert.HasCount(TlsSessionCache.MaximumPeers, to.ListSessions());
        Assert.IsNull(to.Take(KeyOf(1)));
        Assert.IsNull(to.Take(KeyOf(26)));
        Assert.IsNotNull(to.Take(KeyOf(27)));
    }

    private static bool VisitOverTls12(TlsSessionCache cache, int server)
    {
        bool resumed = cache.FindTls12(KeyOf(server)) is not null;
        cache.HoldTls12(KeyOf(server), new HeldTls12Session(new Tls12Session(TlsProtocolVersion.Tls12, 0xc02b, [], [1], 0, new byte[48], true), null, Made));
        return resumed;
    }

    private static bool VisitOverTls13(TlsSessionCache cache, int server)
    {
        bool resumed = cache.Take(KeyOf(server)) is not null;
        cache.Add(KeyOf(server), Session());
        return resumed;
    }

    private static TlsSessionRecord Session() => new(0x0304, 0x1301, new byte[32], new byte[32], [9], 7200, 5, 0, Made);

    private static string KeyOf(int server) => $"https:127.0.0.1:{7000 + server}:IMPL-Curl/3:G";

    private static IEnumerable<int> ServersOf(string visits) =>
        visits.Split(' ').Select(part => part.Split('-').Select(int.Parse).ToArray()).SelectMany(range => Enumerable.Range(range[0], range[^1] - range[0] + 1));

    private sealed class FixedClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => Made;
    }
}
