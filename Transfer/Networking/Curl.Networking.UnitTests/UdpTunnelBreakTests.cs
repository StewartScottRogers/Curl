using System.Net;
using System.Net.Sockets;

using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// Pins how a write to a CONNECT-UDP tunnel that fails is told apart (BL-7598, ADR-2039): on an HTTP/2 proxy's stream it is
/// the receive's failure, which curl 8.24.0 ends with exit 56, and on an HTTP/1.1 proxy's connection the write's own.
/// Also pins that a read the caller cancelled is no broken tunnel.
/// </summary>
[TestClass]
public sealed class UdpTunnelBreakTests
{
    private static readonly IPEndPoint Proxy = new(IPAddress.Parse("192.0.2.10"), 3128);

    [TestMethod]
    public async Task SendAsync_WhenAWriteToAnHttp2ProxysStreamFails_ThrowsItAsABrokenTunnelWithTheSendsWords()
    {
        var reset = new IOException("gone", new SocketException((int)SocketError.ConnectionReset));
        await using var channel = new CapsuleDatagramChannel(new ScriptedConnection([]) { ExceptionOnWrite = reset }, Proxy, isOverHttp2: true);

        var broken = await Assert.ThrowsExactlyAsync<SocketException>(() => channel.SendAsync(new byte[] { 1 }, Proxy, CancellationToken.None).AsTask());

        Assert.AreEqual(SocketError.ConnectionReset, broken.SocketErrorCode);
        Assert.AreEqual("Send failure: Connection was reset", channel.Break!.CurlLine(isWindows: true));
    }

    [TestMethod]
    public async Task SendAsync_WhenAWriteToAnHttp1ProxysConnectionFails_ThrowsTheWritesOwnFailure()
    {
        var reset = new IOException("gone", new SocketException((int)SocketError.ConnectionReset));
        await using var channel = new CapsuleDatagramChannel(new ScriptedConnection([]) { ExceptionOnWrite = reset }, Proxy);

        var thrown = await Assert.ThrowsExactlyAsync<IOException>(() => channel.SendAsync(new byte[] { 1 }, Proxy, CancellationToken.None).AsTask());

        Assert.AreSame(reset, thrown);
        Assert.IsNull(channel.Break);
    }

    [TestMethod]
    public void CurlLine_OfAWriteThatFoundTheStreamEnded_GivesTheEndsWords()
    {
        const string words = "HTTP/2 stream 1 reset by server (error 0x7 REFUSED_STREAM)";

        Assert.AreEqual(words, new UdpTunnelBreak(new HttpProxyTunnelEndedException(words), isWrite: true).CurlLine(isWindows: true));
    }

    /// <summary>
    /// A read the caller's own cancellation aborted on Windows keeps <see cref="SocketError.OperationAborted" />, which the QUIC
    /// loop takes for its own cancel. As a broken tunnel it failed a working HTTP/3 transfer with exit 56 now and then (BL-7598).
    /// </summary>
    [TestMethod]
    public async Task ReceiveAsync_WhenACancelAbortsTheRead_ThrowsOperationAbortedAndNotABrokenTunnel()
    {
        var aborted = new IOException("Unable to read data from the transport connection.", new SocketException((int)SocketError.OperationAborted));
        await using var channel = new CapsuleDatagramChannel(new ScriptedConnection([]) { ReadException = aborted }, Proxy);

        var exception = await Assert.ThrowsExactlyAsync<SocketException>(() => channel.ReceiveAsync(new byte[8], CancellationToken.None).AsTask());

        Assert.AreEqual(SocketError.OperationAborted, exception.SocketErrorCode);
    }
}
