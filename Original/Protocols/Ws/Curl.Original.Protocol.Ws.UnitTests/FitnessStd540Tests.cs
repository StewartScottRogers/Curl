using System.Net;
using System.Text;
using Curl.Original.Protocol.Ws.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Original.Protocol.Ws;

/// <summary>
/// Pins fitness finding STD-540 for <c>ws</c>: the reply head lines read before an upgrade fails are written to
/// <c>-D</c> and reported, and the status line is judged as curl 8.24.0 judges it (measured with its official Windows
/// build through <c>Record-CurlExchange.ps1</c>).
/// </summary>
[TestClass]
public sealed class FitnessStd540Tests
{
    private const string Interim = "HTTP/1.1 103 Info\r\nLink: </a>\r\n\r\n";

    private const string Status101 = "HTTP/1.1 101 Sw\r\n";

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    [DataRow("", CurlExitCode.GotNothing, 103, Interim)]
    [DataRow("HTTP/1.1 1", CurlExitCode.GotNothing, 103, Interim)]
    [DataRow("garbage\r\n", CurlExitCode.WeirdServerReply, 103, Interim)]
    [DataRow("HTTP/2 200 OK\r\n\r\n", CurlExitCode.WeirdServerReply, 103, Interim)]
    [DataRow("HTTP/4 200\r\n\r\n", CurlExitCode.UnsupportedProtocol, 103, Interim)]
    [DataRow("HTTP/1.7 101 Sw\r\n\r\n", CurlExitCode.UnsupportedProtocol, 103, Interim)]
    [DataRow(Status101 + "badline\r\n\r\n", CurlExitCode.WeirdServerReply, 101, Interim + Status101)]
    [DataRow(Status101 + "Upgrade: websocket\r\n", CurlExitCode.GotNothing, 101, Interim + Status101 + "Upgrade: websocket\r\n")]
    public async Task ExecuteAsync_FailsAfterAnInterimHead_KeepsTheLinesRead(string after, CurlExitCode exitCode, int responseCode, string written)
    {
        (TransferResult result, string headers) = await RunAsync(Interim + after);

        Assert.AreEqual(exitCode, result.ExitCode);
        Assert.AreEqual(written, headers);
        Assert.AreEqual(responseCode, result.Report!.ResponseCode);
        Assert.AreEqual(written.Length, result.Report.HeaderSize);
    }

    [TestMethod]
    public async Task ExecuteAsync_InterimHeadWithARefusedLine_KeepsTheLinesBeforeIt()
    {
        (TransferResult result, string headers) = await RunAsync("HTTP/1.1 103 Info\r\nbadline\r\n\r\n");

        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
        Assert.AreEqual("HTTP/1.1 103 Info\r\n", headers);
        Assert.AreEqual(103, result.Report!.ResponseCode);
    }

    [TestMethod]
    [DataRow("HTTP/2 200\r\n\r\n")]
    [DataRow("HTTP/2 101\r\n\r\n")]
    [DataRow("HTTP/3 101\r\n\r\n")]
    [DataRow("HTTP/2.0 101\r\n\r\n")]
    [DataRow("HTTP/2\r\n\r\n")]
    [DataRow("HTTP/2 200x\r\n\r\n")]
    [DataRow("http/1.1 101 Sw\r\n\r\n")]
    public async Task ExecuteAsync_StatusLineTakenAsHttp10_IsRefusedAs200(string reply)
    {
        (TransferResult result, string headers) = await RunAsync(Interim + reply);

        Assert.AreEqual(CurlExitCode.HttpReturnedError, result.ExitCode);
        Assert.AreEqual("Refused WebSocket upgrade: 200", result.ErrorMessage);
        Assert.AreEqual(Interim + reply, headers);
        Assert.AreEqual(200, result.Report!.ResponseCode);
        Assert.AreEqual(HttpVersion.Version10, result.Report.HttpVersion);
    }

    [TestMethod]
    [DataRow("HTTP/2 101 Sw\r\n\r\n", "2")]
    [DataRow("HTTP/2 101 \r\n\r\n", "2")]
    [DataRow("HTTP/3\t200\tOK\r\n\r\n", "3")]
    public async Task ExecuteAsync_Http2OrHttp3StatusLineFirst_IsAVersionMismatchWithNothingWritten(string reply, string major)
    {
        (TransferResult result, string headers) = await RunAsync(reply);

        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
        Assert.AreEqual($"Version mismatch (from HTTP/1 to HTTP/{major})", result.ErrorMessage);
        Assert.AreEqual("", headers);
    }

    [TestMethod]
    [DataRow(Interim, 103)]
    [DataRow(Interim + Status101, 101)]
    [DataRow("HTTP/1.1 200 OK\r\nX: y\r\n", 200)]
    public async Task ExecuteAsync_CancelledWaitingForTheRestOfTheHead_WritesTheLinesReadAndReportsThem(string reply, int responseCode)
    {
        using var cancellation = new CancellationTokenSource();
        MemoryStream headers = new();
        var connection = new CancelledAfterReplyConnection(Encoding.Latin1.GetBytes(reply), cancellation);
        TransferContext context = Context(headers, cancellation.Token);

        OperationCanceledException cancelled = await Assert.ThrowsAsync<OperationCanceledException>(async () => await Handler(connection).ExecuteAsync(context));

        var report = (TransferReport)cancelled.Data["Curl.Engine.TransferReport"]!;
        Diagnostics.Act("response code, header size", $"{report.ResponseCode}, {report.HeaderSize}");
        Assert.AreEqual(reply, Encoding.Latin1.GetString(headers.ToArray()));
        Assert.AreEqual(responseCode, report.ResponseCode);
        Assert.AreEqual(reply.Length, report.HeaderSize);
    }

    [TestMethod]
    public async Task ExecuteAsync_CancelledBeforeAnyReply_CarriesNoReport()
    {
        using var cancellation = new CancellationTokenSource();
        var connection = new CancelledAfterReplyConnection([], cancellation);

        OperationCanceledException cancelled = await Assert.ThrowsAsync<OperationCanceledException>(
            async () => await Handler(connection).ExecuteAsync(Context(new MemoryStream(), cancellation.Token)));

        Assert.IsFalse(cancelled.Data.Contains("Curl.Engine.TransferReport"));
    }

    private static WsProtocolHandler Handler(IConnection connection) =>
        new(new RecordingConnector(ConnectResult.Connected(connection, null, connectionNumber: 0)), new RecordingAuthenticator(), new FixedRandomSource());

    private static TransferContext Context(Stream headers, CancellationToken cancellationToken) =>
        new() { Url = CurlUrl.Parse("ws://127.0.0.1:23540/"), Output = new MemoryStream(), HeaderOutput = headers, CancellationToken = cancellationToken };

    private async Task<(TransferResult Result, string Headers)> RunAsync(string reply)
    {
        MemoryStream headers = new();
        Diagnostics.Arrange("reply", reply);

        TransferResult result = await Handler(new ScriptedConnection(Encoding.Latin1.GetBytes(reply))).ExecuteAsync(Context(headers, CancellationToken.None));

        Diagnostics.Act("exit code, message, response code", $"{result.ExitCode}, {result.ErrorMessage}, {result.Report?.ResponseCode}");
        return (result, Encoding.Latin1.GetString(headers.ToArray()));
    }
}
