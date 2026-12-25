using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Http;

// STD-565 and STD-570 as curl 8.24.0 answers them (measured with Record-CurlExchange.ps1, BL-7048).
public sealed partial class HttpProtocolHandlerTests
{
    [TestMethod]
    public async Task ExecuteAsync_Http2UpgradedHeadRequestAnsweredWithData_Succeeds()
    {
        byte[] response = [.. System.Text.Encoding.Latin1.GetBytes(SwitchingProtocolsHead), .. Convert.FromHexString(UpgradedResponseFrames)];
        MemoryStream output = new();

        TransferResult result = await Handler(QueueConnector.For(new ScriptedConnection(response, 65536)))
            .ExecuteAsync(UpgradeContext("http://127.0.0.1:48717/", output, output, new RecordingTransferEvents(), noBody: true));

        WriteResult(result);
        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(SwitchingProtocolsHead + "HTTP/2 200 \r\n\r\n", Latin1(output.ToArray()));
    }

    [TestMethod]
    public async Task ExecuteAsync_Http3FieldsCurlDrops_WritesNoneOfThemAndCountsTheTrailers()
    {
        FakeMultiplexedStream stream = new(0, Http3Response(
            Http3Head("103", ("content-length", "9")),
            Http3Head("200", ("x-a", " lead"), ("x-b", "trail\t"), ("x-c", "a\u0001b"), ("x-d", "kept")),
            Http3Data("ok\n"),
            Http3Head(null, ("content-length", "9"), ("x-t", "1"))));
        MemoryStream headers = new();

        TransferResult result = await Handler(QuicConnector(new FakeMultiplexedConnection(stream)))
            .ExecuteAsync(Http3Context("https://example.com/", new MemoryStream(), headers));

        WriteResult(result);
        const string Written = "HTTP/3 103 \r\n\r\nHTTP/3 200 \r\nx-d: kept\r\n\r\nx-t: 1\r\n";
        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(Written, Latin1(headers.ToArray()));
        Assert.AreEqual(Written.Length, result.Report!.HeaderSize);
    }
}
