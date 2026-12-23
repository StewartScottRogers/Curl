using System.Text;
using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Pins how an HTTP/1.1 reply head the peer's close cuts off ends (BL-7127), as curl 8.24.0 ends it (measured with its
/// official Windows build through <c>Record-CurlExchange.ps1</c>).
/// </summary>
[TestClass]
public sealed class HttpReplyHeadCutByCloseTests
{
    private const string Status101 = "HTTP/1.1 101 Sw\r\n";

    private const string Status200 = "HTTP/1.1 200 OK\r\n";

    private const string Interim = "HTTP/1.1 103 E\r\n";

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    [DataRow(Status101, Status101, 101)]
    [DataRow(Status101 + "Upgr", Status101, 101)]
    [DataRow(Status101 + "X: y\r\nZ: par", Status101 + "X: y\r\n", 101)]
    [DataRow(Status101 + "Upgrade: websocket\r\n ", Status101, 101)]
    [DataRow(Status200 + "X: y\r\n", Status200 + "X: y\r\n", 200)]
    [DataRow(Status200 + "X: a\r\n b\r\n ", Status200, 200)]
    [DataRow(Status200 + " ", Status200, 200)]
    [DataRow(Interim, Interim, 103)]
    [DataRow(Interim + "L", Interim, 103)]
    [DataRow(Interim + "L: a\r\n ", Interim, 103)]
    [DataRow(Interim + "L: a\r\nZ: par", Interim + "L: a\r\n", 103)]
    [DataRow(Interim + "\r\n" + Status101, Interim + "\r\n" + Status101, 101)]
    public async Task ExecuteAsync_HeadCutByCloseIsComplete_Succeeds(string reply, string written, int responseCode)
    {
        (TransferResult result, string headers) = await RunAsync(reply, HttpFailMode.Fail);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(written, headers);
        Assert.AreEqual(responseCode, result.Report!.ResponseCode);
        Assert.AreEqual(written.Length, result.Report.HeaderSize);
    }

    [TestMethod]
    [DataRow(Status101 + "X: y\r\n")]
    [DataRow(Status101 + "\r")]
    [DataRow(Interim + "L: a\r\n")]
    [DataRow(Interim + "\r")]
    [DataRow(Interim + "L: a\r\n\r\n")]
    public async Task ExecuteAsync_InformationalHeadCutAfterAHeader_IsAnEmptyReply(string reply)
    {
        (TransferResult result, string headers) = await RunAsync(reply, HttpFailMode.None);

        Assert.AreEqual(CurlExitCode.GotNothing, result.ExitCode);
        Assert.AreEqual(reply, headers);
    }

    [TestMethod]
    [DataRow(404)]
    [DataRow(401)]
    public async Task ExecuteAsync_CutHeadUnderFail_Succeeds(int status)
    {
        (TransferResult result, _) = await RunAsync($"HTTP/1.1 {status} X\r\nX: y\r\n", HttpFailMode.Fail);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
    }

    [TestMethod]
    public async Task ExecuteAsync_CutHeadUnderFailWithBody_ExitsWith22()
    {
        (TransferResult result, _) = await RunAsync("HTTP/1.1 404 NF\r\nX: y\r\n", HttpFailMode.FailWithBody);

        Assert.AreEqual(CurlExitCode.HttpReturnedError, result.ExitCode);
    }

    [TestMethod]
    [DataRow(Status200 + "X: y\r\n")]
    [DataRow(Status101 + "X: y\r\n")]
    public async Task ExecuteAsync_CutHead_ReportsNoClosingRead(string reply)
    {
        var events = new RecordingTransferEvents();

        await RunAsync(reply, HttpFailMode.None, events);

        Assert.IsFalse(events.Events.Any(line => line.StartsWith('{')));
    }

    private async Task<(TransferResult Result, string Headers)> RunAsync(string reply, HttpFailMode fail, RecordingTransferEvents? events = null)
    {
        MemoryStream headers = new();
        TransferContext context = new()
        {
            Url = CurlUrl.Parse("http://127.0.0.1:27127/"),
            Output = new MemoryStream(),
            HeaderOutput = headers,
            Events = events ?? new RecordingTransferEvents(),
            Http = new HttpRequestOptions { Version = HttpVersionPreference.Http11, Fail = fail },
        };
        var handler = new HttpProtocolHandler(QueueConnector.For(new ScriptedConnection(Encoding.Latin1.GetBytes(reply), 65536)), new SilentAuthenticator());
        Diagnostics.Arrange("reply", reply);

        TransferResult result = await handler.ExecuteAsync(context);

        Diagnostics.Act("exit code, message, response code", $"{result.ExitCode}, {result.ErrorMessage}, {result.Report?.ResponseCode}");
        return (result, Encoding.Latin1.GetString(headers.ToArray()));
    }
}
