using System.Net;
using System.Net.Sockets;

using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Networking;

/// <summary>
/// Pins fitness finding EXT-166 (BL-6523): a CONNECT-UDP proxy that resets the TCP tunnel after
/// its 101 fails the receive as a closed tunnel does, so coap and dns exit 56, not 2.
/// </summary>
[TestClass]
public sealed class FitnessExt166Tests
{
    private static readonly IPEndPoint Proxy = new(IPAddress.Parse("192.0.2.10"), 3128);

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    public async Task ReceiveAsync_WhenTheProxyResetsTheTunnel_ThrowsConnectionReset()
    {
        var reset = new IOException("An existing connection was forcibly closed by the remote host.", new SocketException((int)SocketError.ConnectionReset));
        await using var channel = new CapsuleDatagramChannel(new ScriptedConnection([]) { ReadException = reset }, Proxy);
        Diagnostics.Arrange("read failure", reset.GetType().Name);

        var exception = await Assert.ThrowsExactlyAsync<SocketException>(() => channel.ReceiveAsync(new byte[8], CancellationToken.None).AsTask());
        Diagnostics.Act("socket error code", exception.SocketErrorCode);

        Diagnostics.Assert("socket error code", SocketError.ConnectionReset, exception.SocketErrorCode);
        Assert.AreEqual(SocketError.ConnectionReset, exception.SocketErrorCode);
        Assert.IsFalse(DatagramAddressWalk.IsPortUnreachable(exception), "A subclass is a refused UDP port to coap and dns: exit 7, not 56 (BL-7612).");
    }
}
