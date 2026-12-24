using Curl.Tls;

namespace Curl.Networking;

/// <summary>What <see cref="TlsSessionCache" /> does with the TLS 1.2 session of a peer (BL-7291).</summary>
[TestClass]
public sealed class TlsSessionCacheTls12Tests
{
    private const string PeerKey = "https:example.com:443:IMPL-Curl/3:G";

    private static readonly DateTimeOffset Made = DateTimeOffset.FromUnixTimeSeconds(1_800_000_000);

    private readonly AdvancingClock _clock = new() { Now = Made };

    [TestMethod]
    public void FindTls12_AHeldSession_IsFoundEachTimeForItsPeerOnly()
    {
        TlsSessionCache cache = new(_clock);
        HeldTls12Session held = Held(ticket: [1]);

        cache.HoldTls12(PeerKey, held);

        Assert.AreSame(held, cache.FindTls12(PeerKey));
        Assert.AreSame(held, cache.FindTls12(PeerKey));
        Assert.IsNull(cache.FindTls12("https:other.example:443:IMPL-Curl/3:G"));
        Assert.IsNull(cache.Take(PeerKey));
        Assert.IsEmpty(cache.ListSessions());
        Assert.AreEqual(string.Empty, cache.Export());
    }

    [TestMethod]
    public void HoldTls12_ReplacesThePeersOtherSessionsAndATls13OneReplacesIt()
    {
        TlsSessionCache cache = new(_clock);
        TlsSessionRecord tls13 = Tls13Session();
        cache.Add(PeerKey, tls13);

        cache.HoldTls12(PeerKey, Held(ticket: [1]));

        Assert.IsNull(cache.Take(PeerKey));
        cache.Add(PeerKey, tls13);
        Assert.IsNull(cache.FindTls12(PeerKey));
        Assert.IsNotNull(cache.Take(PeerKey));
    }

    [TestMethod]
    public void RemoveAll_DropsTheTls12Session()
    {
        TlsSessionCache cache = new(_clock);
        cache.HoldTls12(PeerKey, Held(ticket: [1]));

        cache.RemoveAll(PeerKey);

        Assert.IsNull(cache.FindTls12(PeerKey));
    }

    [TestMethod]
    [DataRow(true, false, true)]
    [DataRow(false, true, true)]
    [DataRow(false, false, false)]
    public void HoldTls12_HoldsOnlyWhatAServerCanResume(bool hasTicket, bool hasSessionId, bool expected)
    {
        TlsSessionCache cache = new(_clock);

        cache.HoldTls12(PeerKey, Held(hasTicket ? [1] : null, hasSessionId ? [2] : []));

        Assert.AreEqual(expected, cache.FindTls12(PeerKey) is not null);
    }

    // OpenSSL's client keeps a session 7,200 seconds; a ticket's shorter lifetime (RFC 5077 section 3.3) is kept to as well.
    [TestMethod]
    [DataRow(0u, 7199, true)]
    [DataRow(0u, 7200, false)]
    [DataRow(300u, 299, true)]
    [DataRow(300u, 300, false)]
    [DataRow(100_000u, 7199, true)]
    [DataRow(100_000u, 7200, false)]
    public void FindTls12_ExpiresByAgeAndTheTicketsLifetime(uint lifetimeHint, int age, bool expected)
    {
        TlsSessionCache cache = new(_clock);
        cache.HoldTls12(PeerKey, Held(ticket: [1], lifetimeHint: lifetimeHint));

        _clock.Now = Made.AddSeconds(age);

        Assert.AreEqual(expected, cache.FindTls12(PeerKey) is not null);
    }

    private static HeldTls12Session Held(byte[]? ticket, byte[]? sessionId = null, uint lifetimeHint = 0) =>
        new(new Tls12Session(TlsProtocolVersion.Tls12, 0xc02b, sessionId ?? [], ticket, lifetimeHint, new byte[48], true), null, Made);

    private static TlsSessionRecord Tls13Session() =>
        new(0x0304, 0x1301, new byte[32], new byte[32], [9], 7200, 5, 0, Made);

    private sealed class AdvancingClock : TimeProvider
    {
        internal DateTimeOffset Now { get; set; }

        public override DateTimeOffset GetUtcNow() => Now;
    }
}
