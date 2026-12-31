using System.Net;
using System.Net.Sockets;
using Curl.Networking;
using Curl.Protocol.Abstractions;

namespace Curl.Console;

public sealed partial class CurlCompositionProxyTests
{
    // Measured with curl 8.24.0 (BL-7628): a CONNECT answered 407 with Connection: close, whose reconnect to send the
    // answer is refused, leaves the next URL's CONNECT without a Proxy-Authorization. A --retry of the same URL differs.
    [TestMethod]
    [DataRow("--proxy-anyauth", "Digest realm=\"r\", nonce=\"n1\", qop=\"auth\"")]
    [DataRow("--proxy-anyauth", "Basic realm=\"r\"")]
    [DataRow("--proxy-digest", "Digest realm=\"r\", nonce=\"n1\", qop=\"auth\"")]
    public async Task RunAsync_TunnelReconnectRefused_SendsTheNextUrlsConnectWithNoProxyAuthorization(string option, string challenge)
    {
        ScriptedConnector server = new(
        [
            Latin1($"HTTP/1.1 407 P\r\nProxy-Authenticate: {challenge}\r\nConnection: close\r\nContent-Length: 0\r\n\r\n"),
            Latin1("HTTP/1.1 403 F\r\nContent-Length: 0\r\nConnection: close\r\n\r\n"),
        ]);
        string[] arguments = ["-sS", option, "-U", "u:p", "-p", "-x", "127.0.0.1:18238", "http://h.invalid/", "http://h.invalid/"];
        TcpConnector connector = new(new LoopbackDnsResolver(), new SecondDialRefused(new ScriptedTcpDialer(server)), new PassThroughTlsProvider(), TimeProvider.System, TunnelOptionsFor(arguments));

        Run run = await RunAsync(connector, [], arguments);

        const string Connect = "CONNECT h.invalid:80 HTTP/1.1\r\nHost: h.invalid:80\r\nUser-Agent: curl/8.24.0\r\nProxy-Connection: Keep-Alive\r\n\r\n";
        Assert.AreEqual(7, run.ExitCode);
        Assert.AreEqual(Connect + Connect, Latin1(server.Written));
    }

    private sealed class SecondDialRefused(ITcpDialer inner) : ITcpDialer
    {
        private int dials;

        public ValueTask<DialedTcpConnection> DialAsync(IPEndPoint endPoint, CancellationToken cancellationToken) =>
            ++dials == 2
                ? throw new SocketException((int)SocketError.ConnectionRefused)
                : inner.DialAsync(endPoint, cancellationToken);

        public ValueTask<DialedTcpConnection> DialFromAsync(IPEndPoint endPoint, IPEndPoint localEndPoint, int localPortCount, CancellationToken cancellationToken) =>
            inner.DialFromAsync(endPoint, localEndPoint, localPortCount, cancellationToken);

        public ValueTask<IConnection> DialUnixSocketAsync(UnixSocketAddress address, CancellationToken cancellationToken) =>
            inner.DialUnixSocketAsync(address, cancellationToken);
    }
}
