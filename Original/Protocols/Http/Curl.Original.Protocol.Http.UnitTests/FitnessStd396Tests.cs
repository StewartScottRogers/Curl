using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// STD-396: <c>-v</c> of a reply refused as HTTP/0.9 writes the lines curl 8.23.0 writes
/// (<c>Record-CurlExchange.ps1</c> against <c>HELLOHTTP/1.1 200 OK\r\n\r\n</c>, BL-6628 Notes).
/// </summary>
public sealed partial class HttpProtocolHandlerTests
{
    [TestMethod]
    public async Task ExecuteAsync_WholeFirstLineRefusedAsHttp09_ReportsRefusalLineAndInvalidResponseHeader()
    {
        RecordingTransferEvents events = new();
        const string Response = "HELLOHTTP/1.1 200 OK\r\n\r\n";
        Diagnostics.Arrange("response", OneLine(Response));

        TransferResult result = await Handler(QueueConnector.For(Connection(Response, 65536, LoopbackGet)))
            .ExecuteAsync(new TransferContext { Url = CurlUrl.Parse(LoopbackUrl), Output = new MemoryStream(), Events = events });

        WriteResult(result);
        string[] afterRequest = [.. events.Events.SkipWhile(line => !line.StartsWith("* Received", StringComparison.Ordinal)).Take(3)];
        Diagnostics.Assert("exit code", CurlExitCode.UnsupportedProtocol, result.ExitCode);
        Assert.AreEqual(CurlExitCode.UnsupportedProtocol, result.ExitCode);
        CollectionAssert.AreEqual(
            new[] { "* Received HTTP/0.9 when not allowed", "< HELLOHTTP/1.1 200 OK\r\n", "* Invalid response header" },
            afterRequest);
    }

    [TestMethod]
    [DataRow("a:b\n")]
    [DataRow(":\n")]
    [DataRow(" a b:c\r\n")]
    public async Task ExecuteAsync_FirstLineRefusedAsHttp09HoldingAColon_ReportsNoInvalidResponseHeader(string response)
    {
        // curl 8.24.0: "a:b\n" draws the refusal and "< a:b" alone, "ab\n" the header refusal too (BL-7671).
        RecordingTransferEvents events = new();

        TransferResult result = await Handler(QueueConnector.For(Connection(response, 65536, LoopbackGet)))
            .ExecuteAsync(new TransferContext { Url = CurlUrl.Parse(LoopbackUrl), Output = new MemoryStream(), Events = events });

        WriteResult(result);
        Assert.AreEqual(CurlExitCode.UnsupportedProtocol, result.ExitCode);
        Assert.Contains("< " + response, events.Events);
        Assert.DoesNotContain("* Invalid response header", events.Events);
    }
}
