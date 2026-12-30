using System.Net;
using System.Text;

using Curl.Api.Callbacks;
using Curl.Api.Codes;
using Curl.Api.EngineContracts;
using Curl.Api.Options;
using Curl.Api.Options.Network;
using Curl.Api.Options.Proxy;
using Curl.Networking;
using Curl.Protocol.Abstractions;

namespace Curl.Engine;

/// <summary>Pins a folded CONNECT reply as libcurl's header callback receives it: unfolded, no byte lost (BL-7623).</summary>
public sealed partial class ManagedEasyTransferTests
{
    [TestMethod]
    public async Task PerformAsync_ThroughATunnelWhoseStatusLineIsFolded_GivesTheHeaderCallbackTheUnfoldedHead()
    {
        QueuedConnection proxy = new();
        proxy.Enqueue(
            Encoding.Latin1.GetBytes("HTTP/1.1 200 OK\r\n folded\r\nX: y\r\n\r\n"),
            Encoding.Latin1.GetBytes("HTTP/1.1 200 OK\r\nContent-Length: 0\r\n\r\n"));
        await using ManagedCurlEngine engine = new(
            TimeProvider.System,
            null,
            dialing: new EngineDialing(new OneConnectionDialer(proxy), new LoopbackDnsResolver(), new RecordingDatagramConnector(CurlExitCode.CouldntConnect, "no udp")));
        StringBuilder headers = new();
        IEasyTransfer easy = engine.CreateEasy();
        easy.Options = new EasyOptions
        {
            Network = new EasyNetworkOptions { Url = "http://10.0.0.1/" },
            Proxy = new EasyProxyOptions { Proxy = "http://127.0.0.1:3128", HttpProxyTunnel = true },
            Callbacks = new()
            {
                Header = bytes =>
                {
                    headers.Append(Encoding.Latin1.GetString(bytes));
                    return bytes.Length;
                },
            },
        };

        CurlCode code = await easy.PerformAsync(CancellationToken.None);

        Assert.AreEqual(CurlCode.Ok, code);
        Assert.StartsWith("HTTP/1.1 200 OK folded\r\nX: y\r\n\r\n", headers.ToString());
    }

    private sealed class OneConnectionDialer(IConnection connection) : ITcpDialer
    {
        public ValueTask<DialedTcpConnection> DialAsync(IPEndPoint endPoint, CancellationToken cancellationToken) =>
            ValueTask.FromResult(new DialedTcpConnection(connection, new IPEndPoint(IPAddress.Loopback, 40000)));

        public ValueTask<DialedTcpConnection> DialFromAsync(IPEndPoint endPoint, IPEndPoint localEndPoint, int localPortCount, CancellationToken cancellationToken) =>
            DialAsync(endPoint, cancellationToken);

        public ValueTask<IConnection> DialUnixSocketAsync(UnixSocketAddress address, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }
}
