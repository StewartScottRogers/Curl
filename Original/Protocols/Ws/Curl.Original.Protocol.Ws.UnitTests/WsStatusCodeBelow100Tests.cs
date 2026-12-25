using System.Text;
using Curl.Original.Protocol.Ws.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Original.Protocol.Ws;

/// <summary>
/// Pins how a <c>ws</c> reply with a status code below 100 ends (BL-7128), as curl 8.24.0 ends it (measured with its
/// official Windows build through <c>Record-CurlExchange.ps1</c>): the whole head is read, then exit 1.
/// </summary>
[TestClass]
public sealed class WsStatusCodeBelow100Tests
{
    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    [DataRow("HTTP/1.1 099 Sw\r\nX: y\r\n\r\n", 99, 1)]
    [DataRow("HTTP/1.1 000 Sw\r\n\r\n", 0, 0)]
    [DataRow("HTTP/1.1 103 E\r\nL: a\r\n\r\nHTTP/1.1 099 Sw\r\nX: y\r\n\r\n", 99, 1)]
    public async Task ExecuteAsync_WholeHeadWithCodeBelow100_WritesItThenFailsWith1(string reply, int responseCode, int headerCount)
    {
        (TransferResult result, string headers, RecordingTransferEvents events) = await RunAsync(reply);

        Assert.AreEqual(CurlExitCode.UnsupportedProtocol, result.ExitCode);
        Assert.AreEqual("Unsupported response code in HTTP response", result.ErrorMessage);
        Assert.AreEqual(reply, headers);
        Assert.AreEqual(responseCode, result.Report!.ResponseCode);
        Assert.AreEqual(reply.Length, result.Report.HeaderSize);
        Assert.AreEqual(headerCount, result.Report.PseudoHeaders.Count);
        Assert.AreEqual("closing connection #0", events.Info[^1]);
    }

    [TestMethod]
    public async Task ExecuteAsync_RefusedHeaderInAHeadWithCodeBelow100_FailsWith8First()
    {
        (TransferResult result, string headers, _) = await RunAsync("HTTP/1.1 099 Sw\r\nbad\r\n\r\n");

        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
        Assert.AreEqual("HTTP/1.1 099 Sw\r\n", headers);
    }

    [TestMethod]
    public async Task ExecuteAsync_HeadWithCodeBelow100CutByClose_Succeeds()
    {
        const string reply = "HTTP/1.1 099 Sw\r\nX: y\r\n";

        (TransferResult result, string headers, _) = await RunAsync(reply);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(reply, headers);
    }

    private async Task<(TransferResult Result, string Headers, RecordingTransferEvents Events)> RunAsync(string reply)
    {
        MemoryStream headers = new();
        var events = new RecordingTransferEvents();
        var handler = new WsProtocolHandler(
            new RecordingConnector(ConnectResult.Connected(new ScriptedConnection(Encoding.Latin1.GetBytes(reply)), null, connectionNumber: 0)),
            new RecordingAuthenticator(),
            new FixedRandomSource());
        TransferContext context = new()
        {
            Url = CurlUrl.Parse("ws://127.0.0.1:27128/"),
            Output = new MemoryStream(),
            HeaderOutput = headers,
            Events = events,
        };
        Diagnostics.Arrange("reply", reply);

        TransferResult result = await handler.ExecuteAsync(context);

        Diagnostics.Act("exit code, message, response code", $"{result.ExitCode}, {result.ErrorMessage}, {result.Report?.ResponseCode}");
        return (result, Encoding.Latin1.GetString(headers.ToArray()), events);
    }
}
