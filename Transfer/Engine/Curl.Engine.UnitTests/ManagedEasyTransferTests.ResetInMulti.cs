using System.Net;
using System.Text;
using Curl.Api.Codes;
using Curl.Api.EngineContracts;
using Curl.Api.EngineContracts.Multi;
using Curl.Api.Options;
using Curl.Api.Options.Network;
using Curl.Api.Options.Protocols;
using Curl.Networking;
using Curl.Protocol.Abstractions;

namespace Curl.Engine;

// curl_easy_reset of curl 8.24.0 does nothing while the handle is added to a multi handle, and frees the RTSP Session ID
// the server gave (BL-6825).
public sealed partial class ManagedEasyTransferTests
{
    [TestMethod]
    public async Task Reset_HandleAddedToAMultiHandle_LeavesItsOptionsAsTheyWereUntilItIsRemoved()
    {
        await using ManagedCurlEngine engine = CreateEngine(new ScriptedConnector([]));
        await using IEasyTransfer easy = engine.CreateEasy();
        EasyOptions options = new() { Network = new EasyNetworkOptions { Url = "http://h/x" } };
        easy.Options = options;
        await using IMultiTransfer multi = engine.CreateMulti();
        multi.Add(easy);

        easy.Reset();

        Assert.IsTrue(easy.IsAddedToMulti);
        Assert.AreEqual(options, easy.Options);

        multi.Remove(easy);
        easy.Reset();

        Assert.IsFalse(easy.IsAddedToMulti);
        Assert.AreEqual(new EasyOptions(), easy.Options);
    }

    [TestMethod]
    public async Task Reset_AfterAnRtspReplyGaveASessionId_SendsNoSessionHeaderOnTheNextRequest()
    {
        ScriptedConnector server = new(
        [
            Encoding.ASCII.GetBytes("RTSP/1.0 200 OK\r\nCSeq: 1\r\nSession: abc123\r\n\r\n"),
            Encoding.ASCII.GetBytes("RTSP/1.0 200 OK\r\nCSeq: 2\r\n\r\n"),
            Encoding.ASCII.GetBytes("RTSP/1.0 200 OK\r\nCSeq: 3\r\n\r\n"),
        ]);
        await using ManagedCurlEngine engine = new(TimeProvider.System, null, dialing: new EngineDialing(new ScriptedTcpDialer(server), new LoopbackDnsResolver(), new RecordingDatagramConnector(CurlExitCode.CouldntConnect, ConnectFailure)));
        await using IEasyTransfer easy = engine.CreateEasy();

        await PerformRtspRequestAsync(easy, RtspRequest.Setup);
        await PerformRtspRequestAsync(easy, RtspRequest.Options);
        string requestsBeforeTheReset = Encoding.ASCII.GetString(server.Written);
        easy.Reset();
        await PerformRtspRequestAsync(easy, RtspRequest.Options);

        string requestsAfterTheReset = Encoding.ASCII.GetString(server.Written)[requestsBeforeTheReset.Length..];
        Assert.Contains("Session: abc123", requestsBeforeTheReset);
        Assert.IsEmpty(requestsAfterTheReset.Split("\r\n", StringSplitOptions.RemoveEmptyEntries).Where(line => line.StartsWith("Session:", StringComparison.Ordinal)));
        Assert.Contains("OPTIONS rtsp://127.0.0.1:47951/media", requestsAfterTheReset);
    }

    private static async Task PerformRtspRequestAsync(IEasyTransfer easy, RtspRequest request)
    {
        easy.Options = new EasyOptions
        {
            Network = new EasyNetworkOptions { Url = "rtsp://127.0.0.1:47951/media" },
            Protocols = new EasyProtocolOptions
            {
                Rtsp = new EasyRtspOptions { Request = request, StreamUri = "rtsp://127.0.0.1:47951/media", Transport = "RTP/AVP/TCP;interleaved=0-1" },
            },
        };

        Assert.AreEqual(CurlCode.Ok, await easy.PerformAsync(CancellationToken.None));
    }

    /// <summary>A dialer whose every connection is one of the scripted connector's, so a real connector runs over it.</summary>
    private sealed class ScriptedTcpDialer(ScriptedConnector server) : ITcpDialer
    {
        public async ValueTask<DialedTcpConnection> DialAsync(IPEndPoint endPoint, CancellationToken cancellationToken)
        {
            ConnectResult connected = await server.ConnectAsync(new ConnectTarget(endPoint.Address.ToString(), endPoint.Port, false), cancellationToken);
            return new DialedTcpConnection(connected.Connection!, new IPEndPoint(IPAddress.Loopback, 50000));
        }

        public ValueTask<DialedTcpConnection> DialFromAsync(IPEndPoint endPoint, IPEndPoint localEndPoint, int localPortCount, CancellationToken cancellationToken) =>
            DialAsync(endPoint, cancellationToken);

        public async ValueTask<IConnection> DialUnixSocketAsync(UnixSocketAddress address, CancellationToken cancellationToken)
        {
            ConnectResult connected = await server.ConnectAsync(new ConnectTarget("unix:" + address.Path, 1, false), cancellationToken);
            return connected.Connection!;
        }
    }
}
