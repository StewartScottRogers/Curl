using Curl.Api.Codes;
using Curl.Api.EngineContracts;
using Curl.Api.EngineContracts.Headers;
using Curl.Api.Options;
using Curl.Api.Options.Network;
using Curl.Api.Options.Protocols;
using Curl.Core;
using Curl.Protocol.Abstractions;

namespace Curl.Engine;

// An RTSP answer's status and Content-Length reach the handle's info as its head is read, before its body, as libcurl's
// RTSP parses its head with HTTP's code; its headers stay out of the header API, which collects only HTTP's (BL-6610).
public sealed partial class ManagedEasyTransferTests
{
    private const string RtspDescribeSdp = "v=0\r\ns=Test\r\n";

    private static readonly string RtspDescribeReply =
        $"RTSP/1.0 200 OK\r\nCSeq: 1\r\nContent-Type: application/sdp\r\nContent-Length: {RtspDescribeSdp.Length}\r\n\r\n{RtspDescribeSdp}";

    [TestMethod]
    public async Task PerformAsync_RtspDescribeBodyArrives_InfoAlreadyHasTheStatusAndContentLengthAndTheHeaderApiHasNoHeaders()
    {
        RtspPacedConnector server = new(1, false, RtspDescribeReply);
        await using ManagedCurlEngine engine = new(TimeProvider.System, null, dialing: new EngineDialing(new RtspPacedTcpDialer(server), new LoopbackDnsResolver(), new RecordingDatagramConnector(CurlExitCode.CouldntConnect, ConnectFailure)));
        await using IEasyTransfer easy = engine.CreateEasy();
        List<(long ResponseCode, long ContentLength)> seenAtBody = [];
        easy.Options = new EasyOptions
        {
            Network = new EasyNetworkOptions { Url = "rtsp://127.0.0.1:47950/media" },
            Callbacks = new()
            {
                Write = data =>
                {
                    seenAtBody.Add((easy.Info.ResponseCode, easy.Info.ContentLengthDownload));
                    return data.Length;
                },
            },
            Protocols = new EasyProtocolOptions
            {
                Rtsp = new EasyRtspOptions { Request = RtspRequest.Describe, StreamUri = "rtsp://127.0.0.1:47950/media" },
            },
        };

        CurlCode code = await easy.PerformAsync(CancellationToken.None);

        Assert.AreEqual(CurlCode.Ok, code);
        Assert.IsNotEmpty(seenAtBody);
        Assert.AreEqual((200L, (long)RtspDescribeSdp.Length), seenAtBody[0]);
        Assert.AreEqual(CurlHeaderCode.NoHeaders, easy.Headers.Find("Content-Type", 0, CurlHeaderOrigin.Header, ITransferHeaders.LastRequest, out _));
    }
}
