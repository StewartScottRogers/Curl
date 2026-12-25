using System.Text;
using Curl.Original.Protocol.Ws.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Original.Protocol.Ws;

/// <summary>
/// Pins fitness finding STD-538: a WebSocket upgrade reply is limited as curl 8.24.0 limits any HTTP reply, to 102399
/// bytes a line and 307200 bytes over all its heads, not to 102400 bytes a head.
/// </summary>
[TestClass]
public sealed class FitnessStd538Tests
{
    private const string Status101 = "HTTP/1.1 101 Sw\r\n";

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    public async Task ReadAsync_FourHeaderLinesOfFiftyKilobytes_IsAccepted()
    {
        string head = Status101 + string.Concat(Enumerable.Repeat(HeaderLine(50000), 4)) + "\r\n";
        Diagnostics.Arrange("head length", head.Length);

        WsUpgradeResponse response = await ReadAsync(head);

        Diagnostics.Act("status, head length", $"{response.StatusCode}, {response.Head.Length}");
        Assert.AreEqual(101, response.StatusCode);
        Assert.AreEqual(head.Length, response.Head.Length);
    }

    [TestMethod]
    public async Task ReadAsync_HeaderLineOf102399Bytes_IsAccepted()
    {
        WsUpgradeResponse response = await ReadAsync(Status101 + HeaderLine(102399) + "\r\n");

        Assert.AreEqual(101, response.StatusCode);
    }

    [TestMethod]
    [DataRow(102400, "\r\n")]
    [DataRow(102402, "")]
    public async Task ReadAsync_HeaderLineOf102400BytesOrMore_FailsWithExit100(int lineLength, string blankLine)
    {
        string line = HeaderLine(lineLength);

        (WsTransferException failure, WsReceivedReplyHeads received) = await FailsAsync(Status101 + (blankLine.Length > 0 ? line + blankLine : line[..102400]));

        Assert.AreEqual(CurlExitCode.TooLarge, failure.ExitCode);
        Assert.AreEqual("A value or data field grew larger than allowed", failure.Message);
        Assert.AreEqual(101, received.StatusCode);
        Assert.AreEqual(Status101.Length, received.Length);
    }

    [TestMethod]
    public async Task ReadAsync_HeadsOfExactly307200Bytes_IsAccepted()
    {
        string interim = "HTTP/1.1 103 Early\r\n" + HeaderLine(100000) + "\r\n";
        string last = Status101 + HeaderLine(307200 - (3 * interim.Length) - Status101.Length - 2) + "\r\n";

        WsUpgradeResponse response = await ReadAsync(string.Concat(interim, interim, interim, last));

        Assert.AreEqual(307200, response.InterimHeads.Length + response.Head.Length);
    }

    [TestMethod]
    public async Task ReadAsync_SixInterimHeadsPassing307200Bytes_FailsWithExit56AndTheSizeReached()
    {
        string interim = "HTTP/1.1 103 Early\r\n" + HeaderLine(60009) + "\r\n";

        (WsTransferException failure, WsReceivedReplyHeads received) = await FailsAsync(string.Concat(Enumerable.Repeat(interim, 6)) + Status101 + "\r\n");

        Assert.AreEqual(CurlExitCode.RecvError, failure.ExitCode);
        Assert.AreEqual("Too large response headers: 360184 > 307200", failure.Message);
        Assert.AreEqual(103, received.StatusCode);
        Assert.AreEqual(360184, received.Length);
    }

    [TestMethod]
    public async Task ReadAsync_StatusLineTooLongAfterAnInterimHead_FailsWithTheStatusOfThatHead()
    {
        string interim = "HTTP/1.1 103 Early\r\n" + HeaderLine(100) + "\r\n";

        (WsTransferException failure, WsReceivedReplyHeads received) = await FailsAsync(interim + "HTTP/1.1 101 " + new string('a', 102400));

        Assert.AreEqual(CurlExitCode.TooLarge, failure.ExitCode);
        Assert.AreEqual(103, received.StatusCode);
    }

    [TestMethod]
    public async Task ExecuteAsync_HeadsPassing307200Bytes_WritesTheHeadersReadAndReportsThem()
    {
        string interim = "HTTP/1.1 103 Early\r\n" + HeaderLine(60009) + "\r\n";
        string served = string.Concat(Enumerable.Repeat(interim, 6)) + Status101 + "\r\n";
        MemoryStream headers = new();
        var connection = new ScriptedConnection(Encoding.Latin1.GetBytes(served));
        var handler = new WsProtocolHandler(
            new RecordingConnector(ConnectResult.Connected(connection, null, connectionNumber: 0)),
            new RecordingAuthenticator(),
            new FixedRandomSource());

        TransferResult result = await handler.ExecuteAsync(new TransferContext
        {
            Url = CurlUrl.Parse("ws://127.0.0.1:23538/"),
            Output = new MemoryStream(),
            HeaderOutput = headers,
        });

        Diagnostics.Act("exit code, header bytes, response code", $"{result.ExitCode}, {headers.Length}, {result.Report?.ResponseCode}");
        Assert.AreEqual(CurlExitCode.RecvError, result.ExitCode);
        Assert.AreEqual(360184L, headers.Length);
        Assert.AreEqual(103, result.Report!.ResponseCode);
        Assert.AreEqual(360184L, result.Report.HeaderSize);
    }

    /// <summary>Gives a header line of <paramref name="length" /> bytes, its CRLF included.</summary>
    private static string HeaderLine(int length) => "X: " + new string('a', length - 5) + "\r\n";

    private static ValueTask<WsUpgradeResponse> ReadAsync(string reply, WsReceivedReplyHeads? received = null) =>
        WsUpgradeResponseReader.ReadAsync(new ScriptedConnection(Encoding.Latin1.GetBytes(reply)), received ?? new(), CancellationToken.None);

    private async Task<(WsTransferException Failure, WsReceivedReplyHeads Received)> FailsAsync(string reply)
    {
        WsReceivedReplyHeads received = new();
        WsTransferException failure = await Assert.ThrowsExactlyAsync<WsTransferException>(async () => await ReadAsync(reply, received));
        Diagnostics.Act("failure", $"{failure.ExitCode} ({failure.Message}) status {received.StatusCode}");
        return (failure, received);
    }
}
