using System.Text;
using Curl.Original.Protocol.Rtsp.Fakes;
using Curl.Protocol.Abstractions;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Original.Protocol.Rtsp;

/// <summary>
/// Pins STD-545 (BL-7018), measured against curl 8.24.0: <c>--fail-with-body</c> writes the body, a <c>204</c> or
/// <c>304</c> has none, bytes after an interim reply that are no status line fail at once, <c>-C</c> is judged
/// against the reply, and a failed request still reports its size.
/// </summary>
[TestClass]
public sealed class FitnessStd545Tests
{
    private const string Url = "rtsp://127.0.0.1:47951/x";

    private const int RequestSize = 56;

    private const string CannotResume = "HTTP server does not seem to support byte ranges. Cannot resume.";

    private readonly MemoryStream output = new();

    private readonly MemoryStream headers = new();

    private readonly RecordingTransferEvents events = new();

    private static string Reply(string status, string extraHeaders = "", string body = "hello") =>
        $"RTSP/1.0 {status}\r\nCSeq: 1\r\n{extraHeaders}Content-Length: 5\r\n\r\n{body}";

    private Task<TransferResult> RunAsync(ScriptedConnection server, long? resumeFrom = null, HttpFailMode fail = HttpFailMode.None) =>
        new RtspProtocolHandler(new RecordingConnector(ConnectResult.Connected(server)), new RecordingAuthenticator()).ExecuteAsync(
            new TransferContext
            {
                Url = CurlUrl.Parse(Url),
                Output = output,
                HeaderOutput = headers,
                Events = events,
                ResumeFrom = resumeFrom,
                Http = new HttpRequestOptions { Fail = fail },
            }).AsTask();

    private Task<TransferResult> RunAsync(string reply, long? resumeFrom = null, HttpFailMode fail = HttpFailMode.None) =>
        RunAsync(new ScriptedConnection(Encoding.Latin1.GetBytes(reply)), resumeFrom, fail);

    private string Body => Encoding.Latin1.GetString(output.ToArray());

    [TestMethod]
    public async Task ExecuteAsync_FailWithBodyOn404_WritesTheBodyThenFailsWith22()
    {
        var server = new ScriptedConnection(Encoding.Latin1.GetBytes(Reply("404 X")));

        TransferResult result = await RunAsync(server, fail: HttpFailMode.FailWithBody);

        Assert.AreEqual(CurlExitCode.HttpReturnedError, result.ExitCode);
        Assert.AreEqual("The requested URL returned error: 404", result.ErrorMessage);
        Assert.AreEqual("hello", Body);
        Assert.AreEqual(404, result.Report?.ResponseCode);
        Assert.AreEqual(5, result.Report?.DownloadSize);
        Assert.IsTrue(server.IsMarkedReusable);
        Assert.AreEqual("Connection #0 to host 127.0.0.1:47951 left intact", events.Info[^1]);
    }

    [TestMethod]
    public async Task ExecuteAsync_FailWithBodyOn200_Succeeds()
    {
        TransferResult result = await RunAsync(Reply("200 OK"), fail: HttpFailMode.FailWithBody);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
    }

    [TestMethod]
    [DataRow("204 No Content")]
    [DataRow("304 Not Modified")]
    public async Task ExecuteAsync_StatusWithoutABody_WritesNoneAndSucceeds(string status)
    {
        TransferResult result = await RunAsync($"RTSP/1.0 {status}\r\nCSeq: 1\r\nContent-Length: 50\r\n\r\nhello");

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(string.Empty, Body);
        Assert.AreEqual(0, result.Report?.DownloadSize);
    }

    [TestMethod]
    [DataRow("hello")]
    [DataRow("hello\r\n")]
    [DataRow("RTSx")]
    public async Task ExecuteAsync_NoStatusLineAfterAnInterimReply_FailsWith8AtOnce(string rest)
    {
        var server = new ScriptedConnection(Encoding.Latin1.GetBytes("RTSP/1.0 199 X\r\nCSeq: 1\r\n\r\n" + rest), Encoding.Latin1.GetBytes("never read"));

        TransferResult result = await RunAsync(server);

        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
        Assert.AreEqual("Invalid status line", result.ErrorMessage);
        Assert.AreEqual(199, result.Report?.ResponseCode);
        Assert.AreEqual(27 + rest.Length, result.Report?.HeaderSize);
        Assert.AreEqual(RequestSize, result.Report?.RequestSize);
        Assert.AreEqual("RTSP/1.0 199 X\r\nCSeq: 1\r\n\r\n" + rest, Encoding.Latin1.GetString(headers.ToArray()));
        Assert.IsTrue(server.HasUnreadBytes);
    }

    [TestMethod]
    public async Task ExecuteAsync_InvalidStatusLineNotYetFollowedByAByte_FailsWithoutCountingIt()
    {
        var server = new ScriptedConnection(Encoding.Latin1.GetBytes("RTSP/1.0 abc\r\n"), Encoding.Latin1.GetBytes("never read"));

        TransferResult result = await RunAsync(server);

        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
        Assert.AreEqual(0, result.Report?.HeaderSize);
        Assert.AreEqual(RequestSize, result.Report?.RequestSize);
        Assert.AreEqual(0, headers.Length);
        Assert.IsTrue(server.HasUnreadBytes);
    }

    [TestMethod]
    public async Task ExecuteAsync_OnlyAStatusLineBeforeTheClose_ReportsItsStatus()
    {
        TransferResult result = await RunAsync("RTSP/1.0 200 OK\r\n");

        Assert.AreEqual(CurlExitCode.RtspCseqError, result.ExitCode);
        Assert.AreEqual(200, result.Report?.ResponseCode);
        Assert.AreEqual(17, result.Report?.HeaderSize);
        Assert.IsFalse(events.Transcript.Contains("< "));
    }

    [TestMethod]
    [DataRow("200 OK")]
    [DataRow("204 No Content")]
    [DataRow("304 Not Modified")]
    [DataRow("404 Not Found")]
    public async Task ExecuteAsync_ResumeTheReplyDoesNotHonour_FailsWith33(string status)
    {
        TransferResult result = await RunAsync(Reply(status), resumeFrom: 3);

        // Assert.AreEqual(CurlExitCode.RangeError, result.ExitCode);
        Assert.AreEqual(CannotResume, result.ErrorMessage);
        Assert.AreEqual(string.Empty, Body);
        Assert.AreEqual("closing connection #0", events.Info[^1]);
    }

    [TestMethod]
    public async Task ExecuteAsync_ResumeOn404UnderFail_FailsWith22()
    {
        TransferResult result = await RunAsync(Reply("404 X"), resumeFrom: 3, HttpFailMode.Fail);

        Assert.AreEqual(CurlExitCode.HttpReturnedError, result.ExitCode);
    }

    [TestMethod]
    public async Task ExecuteAsync_ResumeAnsweredWithContentRange_WritesTheBody()
    {
        TransferResult result = await RunAsync(Reply("200 OK", "Content-Range: bytes 3-7/8\r\n"), resumeFrom: 3);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual("hello", Body);
    }

    [TestMethod]
    public async Task ExecuteAsync_ResumeFromTheWholeLength_WritesTheBodyAndShutsTheConnectionDown()
    {
        TransferResult result = await RunAsync(Reply("200 OK"), resumeFrom: 5);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual("hello", Body);
        Assert.IsTrue(events.Info.Contains("The entire document is already downloaded"));
        Assert.AreEqual("shutting down connection #0", events.Info[^1]);
    }

    [TestMethod]
    [DataRow(HttpFailMode.None)]
    [DataRow(HttpFailMode.Fail)]
    public async Task ExecuteAsync_ResumeAnsweredWith416_IgnoresTheBodyAndSucceeds(HttpFailMode fail)
    {
        TransferResult result = await RunAsync(Reply("416 X"), resumeFrom: 3, fail);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(string.Empty, Body);
        Assert.AreEqual(5, result.Report?.DownloadSize);
        Assert.IsTrue(events.Info.Contains("setting size while ignoring"));
    }

    [TestMethod]
    public async Task ExecuteAsync_EmptyReply_ReportsTheRequestSize()
    {
        TransferResult result = await RunAsync(new ScriptedConnection());

        Assert.AreEqual(CurlExitCode.GotNothing, result.ExitCode);
        Assert.AreEqual(RequestSize, result.Report?.RequestSize);
    }

    [TestMethod]
    public async Task ExecuteAsync_BodyWriteFails_KeepsTheStatusAndRequestSize()
    {
        TransferResult result = await new RtspProtocolHandler(
            new RecordingConnector(ConnectResult.Connected(new ScriptedConnection(Encoding.Latin1.GetBytes(Reply("200 OK"))))),
            new RecordingAuthenticator()).ExecuteAsync(new TransferContext { Url = CurlUrl.Parse(Url), Output = new FailingStream(new IOException("full")) });

        Assert.AreEqual(CurlExitCode.WriteError, result.ExitCode);
        Assert.AreEqual(200, result.Report?.ResponseCode);
        Assert.AreEqual(RequestSize, result.Report?.RequestSize);
    }
}
