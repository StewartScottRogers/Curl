using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Http;

// HTTP/3 trailers that arrived before the response failed, as curl 8.24.0 writes them (measured, BL-7110).
public sealed partial class HttpProtocolHandlerTests
{
    [TestMethod]
    public async Task ExecuteAsync_Http3DataAfterTheTrailers_WritesAndReportsThemBeforeFailing()
    {
        FakeMultiplexedStream stream = new(0, Http3Response(Http3Head("200"), Http3Data("ok\n"), Http3Head(null, ("x-t", "1")), Http3Data("more")));
        MemoryStream output = new();
        RecordingTransferEvents events = new();

        TransferResult result = await Handler(QuicConnector(new FakeMultiplexedConnection(stream)))
            .ExecuteAsync(Http3Context("https://example.com/", output, output, events: events));

        WriteResult(result);
        Assert.AreEqual(CurlExitCode.RecvError, result.ExitCode);
        Assert.AreEqual("HTTP/3 200 \r\n\r\nok\nx-t: 1\r\n", Latin1(output.ToArray()));
        Assert.Contains("< x-t: 1\r\n", events.Events);
        Assert.AreEqual(1, result.Report!.TrailerCount);
    }
}
