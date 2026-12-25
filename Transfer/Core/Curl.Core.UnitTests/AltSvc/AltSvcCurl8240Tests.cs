using Curl.Core.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Core.AltSvc;

/// <summary>
/// Pins what curl 8.24.0 changed in Alt-Svc handling: invalid destination hosts are refused
/// (upstream tests 1654 and 1997), <c>ma</c> is capped at two years, a percent-encoded
/// protocol-id maps like its decoded form, and a new header flushes the origin over every ALPN.
/// </summary>
[TestClass]
public sealed class AltSvcCurl8240Tests
{
    [TestMethod]
    [DataRow("../../x", false)]
    [DataRow("../../admin?x=", false)]
    [DataRow("a b", false)]
    [DataRow("example.com..", false)]
    [DataRow(".", false)]
    [DataRow("example.com.", true)]
    [DataRow("shiny_host-1.example.com", true)]
    [DataRow("[::1]", true)]
    [DataRow("fe80::1%eth0", true)]
    [DataRow("1.2.3.4:80", false)]
    [DataRow("::1", true)]
    [DataRow("[not:ipv6]", false)]
    public void IsValid_Destination_FollowsCurl(string host, bool expected) =>
        Assert.AreEqual(expected, AltSvcDestinationHost.IsValid(host));

    [TestMethod]
    public void Parse_HeaderWithInvalidDestinationHost_SkipsItWithBadHostname()
    {
        AltSvcHeader header = AltSvcHeaderParser.Parse("h2=\"../../x:443\"");

        Assert.AreEqual(0, header.Alternatives.Count);
        Assert.AreEqual(AltSvcSkipReason.BadHostname, header.SkipReason);
    }

    [TestMethod]
    public void Parse_HeaderWithInvalidIpv6Destination_SkipsItWithBadHostname()
    {
        AltSvcHeader header = AltSvcHeaderParser.Parse("h2=\"[a b]:443\"");

        Assert.AreEqual(0, header.Alternatives.Count);
        Assert.AreEqual(AltSvcSkipReason.BadHostname, header.SkipReason);
    }

    [TestMethod]
    public void Parse_FileLineWithInvalidDestinationHost_IsNotAnEntry() =>
        Assert.IsNull(AltSvcFileLineParser.Parse("h2 example.com 443 h3 ../../admin?x= 8443 \"20191231 00:00:00\" 0 0"));

    [TestMethod]
    [DataRow("9223372036854775807", AltSvcHeaderParser.MaximumMaxAgeSeconds)]
    [DataRow("63072001", 63072000L)]
    [DataRow("63072000", 63072000L)]
    [DataRow("60", 60L)]
    public void Parse_MaxAge_IsCappedAtTwoYears(string ma, long expected)
    {
        AltSvcHeader header = AltSvcHeaderParser.Parse($"h2=\":443\"; ma={ma}");

        Assert.AreEqual(expected, header.Alternatives[0].MaxAgeSeconds);
    }

    [TestMethod]
    [DataRow("%68%32", AltSvcAlpn.H2)]
    [DataRow("h%33", AltSvcAlpn.H3)]
    [DataRow("h%2", null)]
    [DataRow("h%zz", null)]
    [DataRow("h%00", null)]
    [DataRow("http%2F1.1", AltSvcAlpn.H1)]
    public void ParseProtocolId_PercentEncoded_MapsLikeTheDecodedForm(string protocolId, AltSvcAlpn? expected) =>
        Assert.AreEqual(expected, AltSvcAlpnToken.ParseProtocolId(protocolId));

    [TestMethod]
    public void Parse_PercentEncodedProtocolId_IsReadAsKnownAlpn()
    {
        AltSvcHeader header = AltSvcHeaderParser.Parse("h%32=\":443\"");

        Assert.AreEqual(AltSvcAlpn.H2, header.Alternatives[0].Alpn);
    }

    [TestMethod]
    public void ApplyHeader_FromAnotherAlpn_FlushesTheOriginsEntriesOverEveryAlpn()
    {
        AltSvcCache cache = new(new FakeTimeProvider(new DateTimeOffset(2026, 9, 29, 5, 21, 46, TimeSpan.Zero)));
        cache.ApplyHeader("h3=\"a.example:443\"", AltSvcAlpn.H1, "origin.example", 80);

        cache.ApplyHeader("h2=\"b.example:443\"", AltSvcAlpn.H2, "origin.example", 80);

        Assert.IsNull(cache.Find(AltSvcAlpn.H1, "origin.example", 80, new HashSet<AltSvcAlpn> { AltSvcAlpn.H3 }));
        Assert.IsNotNull(cache.Find(AltSvcAlpn.H2, "origin.example", 80, new HashSet<AltSvcAlpn> { AltSvcAlpn.H2 }));
    }

    [TestMethod]
    public void ApplyHeader_HugeMaxAge_ExpiresTwoYearsFromNow()
    {
        DateTimeOffset now = new(2014, 9, 1, 6, 0, 0, TimeSpan.Zero);
        AltSvcCache cache = new(new FakeTimeProvider(now));

        cache.ApplyHeader("h1=\"nowhere.foo:80\"; ma=9223372036854775807", AltSvcAlpn.H1, "origin.example", 80);

        AltSvcEntry? entry = cache.Find(AltSvcAlpn.H1, "origin.example", 80, new HashSet<AltSvcAlpn> { AltSvcAlpn.H1 });
        Assert.AreEqual(now.AddSeconds(63072000), entry?.Expires);
    }

    [TestMethod]
    public void ApplyHeader_ClockNearTheLastRepresentableSecond_ExpiresAtIt()
    {
        AltSvcCache cache = new(new FakeTimeProvider(DateTimeOffset.MaxValue.AddSeconds(-10)));

        cache.ApplyHeader("h2=\":8443\"; ma=60", AltSvcAlpn.H1, "origin.example", 80);

        Assert.AreEqual(DateTimeOffset.MaxValue.ToUnixTimeSeconds(), cache.Entries[0].Expires.ToUnixTimeSeconds());
    }
}
