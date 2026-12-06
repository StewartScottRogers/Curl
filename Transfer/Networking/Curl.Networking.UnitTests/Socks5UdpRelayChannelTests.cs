using System.Net;

using Curl.Networking.Fakes;

namespace Curl.Networking;

/// <summary>
/// <see cref="Socks5UdpRelayChannel" /> (BL-6469): datagrams through a SOCKS5 proxy's UDP relay, each behind the
/// RFC 1928 section 7 header (<c>RSV</c>, <c>FRAG</c>, <c>ATYP</c>, <c>DST.ADDR</c>, <c>DST.PORT</c>), and the datagrams
/// a client that does not reassemble fragments drops.
/// </summary>
[TestClass]
public sealed class Socks5UdpRelayChannelTests
{
    private static readonly IPEndPoint Relay = new(IPAddress.Parse("192.0.2.10"), 40000);

    // RSV, FRAG 0, ATYP 1 and 192.0.2.53, port 53.
    private static readonly byte[] Header = [0, 0, 0, 1, 192, 0, 2, 53, 0, 53];

    [TestMethod]
    public async Task SendAsync_SendsTheDatagramBehindTheHeaderToTheRelayWhateverTheDestination()
    {
        var relay = new ScriptedRelayDatagramChannel(Relay);
        await using var channel = new Socks5UdpRelayChannel(new ScriptedConnection([]), relay, Header);

        await channel.SendAsync(new byte[] { 7, 8, 9 }, new DnsEndPoint("dns.test", 53), CancellationToken.None);

        var (datagram, to) = relay.Sent.Single();
        CollectionAssert.AreEqual(new byte[] { 0, 0, 0, 1, 192, 0, 2, 53, 0, 53, 7, 8, 9 }, datagram);
        Assert.AreEqual(Relay, to);
    }

    [TestMethod]
    [DataRow(new byte[] { 0, 0, 0, 1, 192, 0, 2, 53, 0, 53, 7, 8, 9 }, DisplayName = "IPv4")]
    [DataRow(new byte[] { 0, 0, 0, 3, 3, (byte)'d', (byte)'n', (byte)'s', 0, 53, 7, 8, 9 }, DisplayName = "host name")]
    [DataRow(new byte[] { 0, 0, 0, 4, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1, 0, 53, 7, 8, 9 }, DisplayName = "IPv6")]
    public async Task ReceiveAsync_AnswerFromTheRelay_GivesThePayloadWithoutTheHeaderFromTheServerEndPoint(byte[] fromRelay)
    {
        await using var channel = new Socks5UdpRelayChannel(new ScriptedConnection([]), new ScriptedRelayDatagramChannel(Relay, (fromRelay, Relay)), Header);
        var buffer = new byte[16];

        var received = await channel.ReceiveAsync(buffer, CancellationToken.None);

        CollectionAssert.AreEqual(new byte[] { 7, 8, 9 }, buffer[..received.Length]);
        Assert.AreEqual(Relay, received.RemoteEndPoint);
    }

    [TestMethod]
    public async Task ReceiveAsync_DropsDatagramsNotFromTheRelayFragmentedOrMalformed_AndGivesTheNextGoodOne()
    {
        var relay = new ScriptedRelayDatagramChannel(
            Relay,
            ([0, 0, 0, 1, 192, 0, 2, 53, 0, 53, 1], new IPEndPoint(IPAddress.Parse("198.51.100.1"), 40000)),
            ([0, 0, 1, 1, 192, 0, 2, 53, 0, 53, 2], Relay),
            ([1, 0, 0, 1, 192, 0, 2, 53, 0, 53, 3], Relay),
            ([0, 1, 0, 1, 192, 0, 2, 53, 0, 53, 4], Relay),
            ([0, 0, 0, 9, 192, 0, 2, 53, 0, 53, 5], Relay),
            ([0, 0, 0, 1, 192, 0, 2, 53, 0], Relay),
            ([0, 0, 0, 1], Relay),
            ([0, 0, 0, 1, 192, 0, 2, 53, 0, 53, 6], Relay));
        await using var channel = new Socks5UdpRelayChannel(new ScriptedConnection([]), relay, Header);
        var buffer = new byte[16];

        var received = await channel.ReceiveAsync(buffer, CancellationToken.None);

        CollectionAssert.AreEqual(new byte[] { 6 }, buffer[..received.Length]);
    }

    [TestMethod]
    public async Task ReceiveAsync_PayloadLongerThanTheBuffer_IsCutToIt()
    {
        var relay = new ScriptedRelayDatagramChannel(Relay, ([0, 0, 0, 1, 192, 0, 2, 53, 0, 53, 1, 2, 3, 4], Relay));
        await using var channel = new Socks5UdpRelayChannel(new ScriptedConnection([]), relay, Header);
        var buffer = new byte[2];

        var received = await channel.ReceiveAsync(buffer, CancellationToken.None);

        Assert.AreEqual(2, received.Length);
        CollectionAssert.AreEqual(new byte[] { 1, 2 }, buffer);
    }

    [TestMethod]
    public void EndPoints_AreTheRelaySockets()
    {
        var relay = new ScriptedRelayDatagramChannel(Relay);
        var channel = new Socks5UdpRelayChannel(new ScriptedConnection([]), relay, Header);

        Assert.AreEqual(Relay, channel.ServerEndPoint);
        Assert.AreEqual(relay.LocalEndPoint, channel.LocalEndPoint);
    }

    [TestMethod]
    public async Task DisposeAsync_DisposesTheRelaySocketAndTheControlConnectionOnce()
    {
        var control = new ScriptedConnection([]);
        var relay = new ScriptedRelayDatagramChannel(Relay);
        var channel = new Socks5UdpRelayChannel(control, relay, Header);

        await channel.DisposeAsync();
        await channel.DisposeAsync();

        Assert.IsTrue(control.IsDisposed);
        Assert.AreEqual(1, relay.DisposeCount);
    }
}
