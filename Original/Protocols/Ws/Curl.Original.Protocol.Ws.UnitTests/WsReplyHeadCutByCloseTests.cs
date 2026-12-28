using System.Text;
using Curl.Original.Protocol.Ws.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Original.Protocol.Ws;

/// <summary>
/// Pins how a <c>ws</c> reply head the peer's close cuts off ends (BL-7127), as curl 8.24.0 ends it (measured with its
/// official Windows build through <c>Record-CurlExchange.ps1</c>).
/// </summary>
[TestClass]
public sealed class WsReplyHeadCutByCloseTests
{
    private const string Status101 = "HTTP/1.1 101 Sw\r\n";

    private const string Status200 = "HTTP/1.1 200 OK\r\n";

    private const string Interim = "HTTP/1.1 103 E\r\n";

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    /// <summary>
    /// The colon-less last line and the dropped folded or unfinished line are shown by <c>-v</c> and are no part of the
    /// head (BL-7139).
    /// </summary>
    [TestMethod]
    [DataRow(Status200 + "bad", Status200, "< bad")]
    [DataRow(Status200 + "bad\r\n", Status200, "< bad\r\n|* Invalid response header")]
    [DataRow(Status101 + "bad\r\n", Status101, "< bad\r\n|* Invalid response header")]
    [DataRow(Status200 + "bad\r\n ", Status200, "< bad")]
    [DataRow(Status101 + "A: 1\r\nbad\r\n", Status101 + "A: 1\r\n", "< A: 1\r\n|< bad\r\n|* Invalid response header")]
    [DataRow(Interim + "bad\r\n", Interim, "< bad\r\n|* Invalid response header")]
    [DataRow(Status101 + "Upgrade: websocket\r\n ", Status101, "< Upgrade: websocket")]
    [DataRow(Status101 + "Upgrade: websocket\r\nZ: par", Status101 + "Upgrade: websocket\r\n", "< Upgrade: websocket\r\n|< Z: par")]
    [DataRow(Status200 + "A: 1", Status200, "< A: 1")]
    public async Task ExecuteAsync_CutOffLine_IsShownByVerboseAndNotWritten(string reply, string written, string shown)
    {
        (TransferResult result, string headers, RecordingTransferEvents events) = await RunAsync(reply, HttpFailMode.None);

        string[] expected = ["< " + written[..(written.IndexOf('\n') + 1)], .. shown.Split('|')];
        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(written, headers);
        CollectionAssert.AreEqual(expected, VerboseLines(events));
    }
    private static string[] VerboseLines(RecordingTransferEvents events) =>
        [.. events.Transcript.Where(line => line.StartsWith("< ", StringComparison.Ordinal) || line == "* Invalid response header")];

    [TestMethod]
    [DataRow(Status101, Status101, 101, 0)]
    [DataRow(Status101 + "Upgr", Status101, 101, 0)]
    [DataRow(Status101 + "X: y\r\nZ: par", Status101 + "X: y\r\n", 101, 1)]
    [DataRow(Status101 + "Upgrade: websocket\r\n ", Status101, 101, 0)]
    [DataRow(Status101 + "bad\r\n", Status101, 101, 0)]
    [DataRow(Status200, Status200, 200, 0)]
    [DataRow(Status200 + "X: y\r\n", Status200 + "X: y\r\n", 200, 1)]
    [DataRow(Status200 + "X: y\r\nZ: par", Status200 + "X: y\r\n", 200, 1)]
    [DataRow(Status200 + "X: y\r\n\r", Status200 + "X: y\r\n\r", 200, 1)]
    [DataRow(Status200 + "\t", Status200, 200, 0)]
    [DataRow(Status200 + "Content-Length: 5\r\n", Status200 + "Content-Length: 5\r\n", 200, 1)]
    [DataRow("HTTP/1.1 404 NF\r\nX: y\r\n", "HTTP/1.1 404 NF\r\nX: y\r\n", 404, 1)]
    [DataRow(Interim, Interim, 103, 0)]
    [DataRow(Interim + "L: a\r\nZ: par", Interim + "L: a\r\n", 103, 1)]
    [DataRow(Interim + "L: a\r\n\r\n" + Status101, Interim + "L: a\r\n\r\n" + Status101, 101, 0)]
    [DataRow(Interim + "\r\n" + Status200 + "X: y\r\n", Interim + "\r\n" + Status200 + "X: y\r\n", 200, 1)]
    [DataRow(Status200 + "Location: /a\r\nLocation: /b\r\n", Status200 + "Location: /a\r\nLocation: /b\r\n", 200, 2)]
    [DataRow(Status200 + "A: 1\rB\r\n", Status200 + "A: 1\rB\r\n", 200, 1)]
    [DataRow(Status200 + "bad\0\r\n", Status200, 200, 0)]
    public async Task ExecuteAsync_HeadCutByCloseIsComplete_SucceedsWithoutUpgradeOrRefusal(string reply, string written, int responseCode, int headerCount)
    {
        (TransferResult result, string headers, RecordingTransferEvents events) = await RunAsync(reply, HttpFailMode.Fail);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(written, headers);
        Assert.AreEqual(responseCode, result.Report!.ResponseCode);
        Assert.AreEqual(written.Length, result.Report.HeaderSize);
        Assert.AreEqual(headerCount, result.Report.PseudoHeaders.Count);
        Assert.AreEqual("shutting down connection #0", events.Info[^1]);
    }

    [TestMethod]
    [DataRow(Status101 + "X: y\r\n", 101, 1)]
    [DataRow(Status101 + "Upgrade: websocket\r\nConnection: Upgrade\r\n", 101, 2)]
    [DataRow(Status101 + "X: y\r\n\r", 101, 1)]
    [DataRow(Status101 + "\r", 101, 0)]
    [DataRow(Interim + "L: a\r\n", 103, 1)]
    [DataRow(Interim + "\r", 103, 0)]
    public async Task ExecuteAsync_InformationalHeadCutAfterAHeader_IsAnEmptyReply(string reply, int responseCode, int headerCount)
    {
        (TransferResult result, string headers, RecordingTransferEvents events) = await RunAsync(reply, HttpFailMode.None);

        Assert.AreEqual(CurlExitCode.GotNothing, result.ExitCode);
        Assert.AreEqual("Empty reply from server", result.ErrorMessage);
        Assert.AreEqual(reply, headers);
        Assert.AreEqual(responseCode, result.Report!.ResponseCode);
        Assert.AreEqual(headerCount, result.Report.PseudoHeaders.Count);
        Assert.AreEqual("shutting down connection #0", events.Info[^1]);
    }

    [TestMethod]
    [DataRow(Status200 + "bad\r\nZ")]
    [DataRow(Status200 + "bad\r\nX: y\r\n")]
    [DataRow(Status101 + "bad\r\nbad\r\n")]
    public async Task ExecuteAsync_CutHeadWithARefusedLineShownWhole_FailsWithIt(string reply)
    {
        (TransferResult result, string headers, _) = await RunAsync(reply, HttpFailMode.None);

        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
        Assert.AreEqual(reply[..reply.IndexOf("bad", StringComparison.Ordinal)], headers);
    }

    [TestMethod]
    public async Task ExecuteAsync_CutHeadOf404UnderFailWithBody_ExitsWith22()
    {
        const string reply = "HTTP/1.1 404 NF\r\nX: y\r\n";

        (TransferResult result, string headers, _) = await RunAsync(reply, HttpFailMode.FailWithBody);

        Assert.AreEqual(CurlExitCode.HttpReturnedError, result.ExitCode);
        Assert.AreEqual("The requested URL returned error: 404", result.ErrorMessage);
        Assert.AreEqual(reply, headers);
    }

    private async Task<(TransferResult Result, string Headers, RecordingTransferEvents Events)> RunAsync(string reply, HttpFailMode fail)
    {
        MemoryStream headers = new();
        var events = new RecordingTransferEvents();
        var handler = new WsProtocolHandler(
            new RecordingConnector(ConnectResult.Connected(new ScriptedConnection(Encoding.Latin1.GetBytes(reply)), null, connectionNumber: 0)),
            new RecordingAuthenticator(),
            new FixedRandomSource());
        TransferContext context = new()
        {
            Url = CurlUrl.Parse("ws://127.0.0.1:27127/"),
            Output = new MemoryStream(),
            HeaderOutput = headers,
            Events = events,
            Http = new Curl.Protocol.Abstractions.HttpRequestOptions { Fail = fail },
        };
        Diagnostics.Arrange("reply", reply);

        TransferResult result = await handler.ExecuteAsync(context);

        Diagnostics.Act("exit code, message, response code", $"{result.ExitCode}, {result.ErrorMessage}, {result.Report?.ResponseCode}");
        return (result, Encoding.Latin1.GetString(headers.ToArray()), events);
    }
}
