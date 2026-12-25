using Curl.Testing;
using Curl.Tls;
using static Curl.Quic.QuicTest;

namespace Curl.Quic;

/// <summary>
/// curl 8.24.0's HTTP/3 ClientHello on Windows, whose 1216-byte X25519MLKEM768 key share makes it fill two Initial
/// datagrams (BL-7322): how it is split, and that the handshake completes whichever arrives first or is lost.
/// </summary>
[TestClass]
public sealed class QuicTwoDatagramClientHelloTests
{
    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    public void Start_CurlSettings_SendsTheClientHelloInTwo1200ByteInitials()
    {
        using QuicClientConnectionState client = QuicClientConnectionStateTest.Client(QuicClientConnectionStateTest.CurlSettings);

        IReadOnlyList<byte[]> datagrams = client.Start();

        Diagnostics.Assert("datagram lengths", "1200, 1200", string.Join(", ", datagrams.Select(datagram => datagram.Length)));
        CollectionAssert.AreEqual(new[] { 1200, 1200 }, datagrams.Select(datagram => datagram.Length).ToArray());
        byte[] message = [.. datagrams.SelectMany(CryptoFrames).OrderBy(frame => frame.Offset).SelectMany(frame => frame.Data.ToArray())];
        ClientHello hello = ClientHello.Decode(HandshakeMessageReader.Read(message).Message!.Body).Value;
        KeyShareEntry[] shares = [.. KeyShareExtension.DecodeClientShares(hello.Extensions.Single(extension => extension.Type == TlsExtensionType.KeyShare).Data).Value];
        CollectionAssert.AreEqual(new ushort[] { 0x11ec, 0x001d }, shares.Select(share => share.Group).ToArray());
        CollectionAssert.AreEqual(new[] { 1216, 32 }, shares.Select(share => share.KeyExchange.Length).ToArray());
        CollectionAssert.AreNotEqual(shares[0].KeyExchange[1184..], shares[1].KeyExchange);
    }

    [TestMethod]
    [DataRow(false, DisplayName = "in order")]
    [DataRow(true, DisplayName = "the second first")]
    public void Receive_BothInitialsArrive_CompletesTheHandshake(bool reversed)
    {
        using QuicTestServer server = new();
        using QuicClientConnectionState client = QuicClientConnectionStateTest.Client(QuicClientConnectionStateTest.CurlSettings);
        IReadOnlyList<byte[]> datagrams = client.Start();

        QuicClientConnectionStateTests.Exchange(client, server, reversed ? datagrams.Reverse() : datagrams);

        AssertConfirmed(client, server);
    }

    [TestMethod]
    [DataRow(0, DisplayName = "the first is lost")]
    [DataRow(1, DisplayName = "the second is lost")]
    public void OnLossDetectionTimeout_OneInitialLost_SendsItAgainAndCompletes(int lost)
    {
        ManualTimerTimeProvider clock = new();
        using QuicTestServer server = new();
        using QuicClientConnectionState client = QuicClientConnectionStateTest.Client(QuicClientConnectionStateTest.CurlSettings, clock: clock);
        byte[] arrived = client.Start()[1 - lost];
        QuicClientConnectionStateTests.Exchange(client, server, [arrived]);
        Assert.IsFalse(client.IsComplete);

        for (var timeouts = 0; timeouts < 3 && !client.IsConfirmed; timeouts++)
        {
            clock.Advance((long)Math.Ceiling(client.TimeUntilLossDetectionTimeout.TotalMilliseconds));
            QuicClientConnectionStateTests.Exchange(client, server, client.OnLossDetectionTimeout());
        }

        AssertConfirmed(client, server);
    }

    private void AssertConfirmed(QuicClientConnectionState client, QuicTestServer server)
    {
        Diagnostics.Assert("failure", "null", client.Failure?.Message ?? "null");
        Assert.IsNull(client.Failure);
        Diagnostics.Assert("handshake confirmed", true, client.IsConfirmed);
        Assert.IsTrue(client.IsConfirmed);
        Assert.IsTrue(server.ClientFinishedReceived);
    }

    // The CRYPTO frames of one client Initial; QuicTestRandomSource hands out 00 to 13 as its first destination connection ID.
    private static IEnumerable<QuicCryptoFrame> CryptoFrames(byte[] datagram)
    {
        using QuicPacketProtection keys = QuicPacketProtection.CreateClientInitial([.. Enumerable.Range(0, 20).Select(value => (byte)value)]);
        QuicUnprotectResult result = keys.Unprotect(datagram, 0, null);
        Assert.AreEqual(QuicUnprotectStatus.Unprotected, result.Status, HexOf(datagram));
        return QuicFrameCodec.Decode(((QuicLongHeaderPacket)result.Packet!).Payload, QuicPacketType.Initial).OfType<QuicCryptoFrame>();
    }
}
