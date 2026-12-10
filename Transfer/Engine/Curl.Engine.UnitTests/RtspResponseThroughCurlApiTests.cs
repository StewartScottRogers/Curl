using Curl.Api;
using Curl.Api.Options.Protocols;
using Curl.Core;
using Curl.Protocol.Abstractions;

namespace Curl.Engine;

/// <summary>
/// Pins an RTSP answer from <see cref="CurlClient" /> through the managed engine over a fake connection: the status
/// line gives <see cref="CurlResponse.StatusCode" />, <see cref="CurlResponse.ReasonPhrase" /> and the response code on
/// <see cref="CurlResponse.Info" />, and is not one of <see cref="CurlResponse.Headers" /> (BL-6609).
/// </summary>
[TestClass]
public sealed class RtspResponseThroughCurlApiTests
{
    private const string Sdp = "v=0\r\ns=Test\r\n";

    private const string Url = "rtsp://127.0.0.1:47950/media";

    private const string NoBodyReply = "RTSP/1.0 200 OK\r\nCSeq: 1\r\nContent-Length: 0\r\n\r\n";

    private static readonly string DescribeReply =
        $"RTSP/1.0 200 OK\r\nCSeq: 1\r\nContent-Type: application/sdp\r\nContent-Length: {Sdp.Length}\r\n\r\n{Sdp}";

    [TestMethod]
    public async Task SendAsync_RtspDescribeAnsweredWithSdpBody_ReportsStatusReasonBodyAndInfoWithoutAStatusLineHeader()
    {
        await DescribeAsync(DescribeReply, async (response, body) =>
        {
            Assert.AreEqual(200, response.StatusCode);
            Assert.AreEqual("OK", response.ReasonPhrase);
            Assert.AreEqual(200L, response.Info.ResponseCode);
            Assert.IsFalse(response.Headers.Any(header => header.Key.StartsWith("RTSP/", StringComparison.Ordinal)));
            Assert.IsTrue(response.Headers.Any(header => header.Key == "Content-Type" && header.Value == "application/sdp"));
            Assert.AreEqual(Sdp, body);
            await Task.CompletedTask;
        });
    }

    [TestMethod]
    public async Task SendAsync_RtspDescribeAnsweredWithoutABody_ReportsTheSameStatusReasonAndHeaders()
    {
        await DescribeAsync(NoBodyReply, async (response, body) =>
        {
            Assert.AreEqual(200, response.StatusCode);
            Assert.AreEqual("OK", response.ReasonPhrase);
            Assert.AreEqual(200L, response.Info.ResponseCode);
            Assert.IsFalse(response.Headers.Any(header => header.Key.StartsWith("RTSP/", StringComparison.Ordinal)));
            Assert.IsTrue(response.Headers.Any(header => header.Key == "CSeq" && header.Value == "1"));
            Assert.AreEqual(string.Empty, body);
            await Task.CompletedTask;
        });
    }

    private static async Task DescribeAsync(string reply, Func<CurlResponse, string, Task> assertOn)
    {
        RtspPacedConnector server = new(1, false, reply);
        await using ManagedCurlEngine engine = new(TimeProvider.System, null, dialing: new EngineDialing(new RtspPacedTcpDialer(server), new LoopbackDnsResolver(), new RecordingDatagramConnector(CurlExitCode.CouldntConnect, "no udp")));
        await using CurlClient client = new(engine);
        CurlRequest request = new(HttpMethod.Get, Url)
        {
            Rtsp = new CurlRtspOptions { Request = RtspRequest.Describe, StreamUri = Url },
        };

        CurlResponse response = await client.SendAsync(request, CancellationToken.None);
        await using Stream bodyStream = response.Body;
        string body = await new StreamReader(bodyStream).ReadToEndAsync();
        await assertOn(response, body);
    }
}
