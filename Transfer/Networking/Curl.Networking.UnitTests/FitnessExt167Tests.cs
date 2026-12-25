using System.Net;
using System.Net.Sockets;

using Curl.Networking.Fakes;
using Curl.Testing;

namespace Curl.Networking;

/// <summary>
/// Pins fitness finding EXT-167 (BL-6524): a CONNECT-UDP proxy's DATAGRAM capsule declaring more
/// than a UDP datagram can carry (RFC 9298) is refused when its header arrives, so the receive
/// buffer never grows without bound and coap and dns exit 56, not 2.
/// </summary>
[TestClass]
public sealed class FitnessExt167Tests
{
    private static readonly IPEndPoint Proxy = new(IPAddress.Parse("192.0.2.10"), 3128);

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    public async Task ReceiveAsync_ACapsuleDeclaringTwoGigabytes_FailsAtOnceWithTheHeaderAlone()
    {
        byte[] header = [0x00, 0xC0, 0x00, 0x00, 0x00, 0x7F, 0xFF, 0xFF, 0xFF, 0x00];
        await using var channel = new CapsuleDatagramChannel(new ScriptedConnection(header), Proxy);
        Diagnostics.Arrange("declared capsule length", 0x7FFFFFFF);

        var exception = await Assert.ThrowsExactlyAsync<SocketException>(() => channel.ReceiveAsync(new byte[8], CancellationToken.None).AsTask());
        Diagnostics.Act("socket error code", exception.SocketErrorCode);

        Diagnostics.Assert("socket error code", SocketError.ConnectionAborted, exception.SocketErrorCode);
        Assert.AreEqual(SocketError.ConnectionAborted, exception.SocketErrorCode);
    }

    [TestMethod]
    public void DecodeDatagram_APayloadOfExactlyTheUdpMaximum_IsNotRefusedForItsLength()
    {
        byte[] received = [0x00, 0x80, 0x00, 0xFF, 0xF8, 0x00];
        Diagnostics.Arrange("declared payload length", 65527);

        var status = CapsuleDatagramChannel.DecodeDatagram(received, new byte[8], out _, out _);
        Diagnostics.Act("status", status);

        Diagnostics.Assert("status", CapsuleDatagramChannel.DecodeStatus.NeedMoreBytes, status);
        Assert.AreEqual(CapsuleDatagramChannel.DecodeStatus.NeedMoreBytes, status);
    }

    [TestMethod]
    public void DecodeDatagram_APayloadOneByteOverTheUdpMaximum_IsMalformedAndConsumesNothing()
    {
        byte[] received = [0x00, 0x80, 0x00, 0xFF, 0xF9, 0x00];
        Diagnostics.Arrange("declared payload length", 65528);

        var status = CapsuleDatagramChannel.DecodeDatagram(received, new byte[8], out var consumed, out _);
        Diagnostics.Act("status", status);

        Diagnostics.Assert("status", CapsuleDatagramChannel.DecodeStatus.Malformed, status);
        Assert.AreEqual(CapsuleDatagramChannel.DecodeStatus.Malformed, status);
        Assert.AreEqual(0, consumed);
    }
}
