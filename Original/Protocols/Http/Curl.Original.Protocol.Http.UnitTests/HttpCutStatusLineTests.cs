using System.Text;
using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Pins how a status line the peer's close cuts ends (BL-7402), as curl 8.24.0 ends it (measured with its official
/// Windows build through <c>Record-CurlExchange.ps1</c>).
/// </summary>
[TestClass]
public sealed class HttpCutStatusLineTests
{
    private const string Interim = "HTTP/1.1 103 E\r\n\r\n";

    private const string Invalid = "Invalid response header";

    private const string Empty = "Empty reply from server";

    [TestMethod]
    [DataRow("HTTP/1.1 200 OK\r", "HTTP/1.1 200 OK\r", Invalid)]
    [DataRow("HTTP/1.1 2\r", "HTTP/1.1 2\r", Invalid)]
    [DataRow(Interim + "HTTP/1.1 200 OK\r", "HTTP/1.1 200 OK\r", Invalid)]
    [DataRow("HTTP/1.1 200 OK", "HTTP/1.1 200 OK", Empty)]
    public async Task ExecuteAsync_StatusLineCutByClose_ShowsItAndEndsAsCurlDoes(string reply, string cutLine, string message)
    {
        RecordingTransferEvents events = new();

        TransferResult result = await new HttpProtocolHandler(QueueConnector.For(new ScriptedConnection(Encoding.Latin1.GetBytes(reply), 65536)), new SilentAuthenticator())
            .ExecuteAsync(new TransferContext
            {
                Url = CurlUrl.Parse("http://127.0.0.1:27402/"),
                Output = new MemoryStream(),
                Events = events,
                Http = new HttpRequestOptions { Version = HttpVersionPreference.Http11 },
            });

        string[] expected = message == Invalid ? ["< " + cutLine, "* " + Invalid, "* " + Empty] : ["< " + cutLine, "* " + Empty];
        string[] shown = [.. events.Events.SkipWhile(line => line != "< " + cutLine).Take(expected.Length)];
        Assert.AreEqual(CurlExitCode.GotNothing, result.ExitCode);
        Assert.AreEqual(message, result.ErrorMessage);
        CollectionAssert.AreEqual(expected, shown);
    }

    [TestMethod]
    [DataRow("HTTP/1.1 200 OK\r", "< HTTP/1.1 200 OK\r|* Invalid response header")]
    [DataRow("HTTP/1.1 200 OK", "< HTTP/1.1 200 OK")]
    public async Task ExecuteAsync_MaxTimePassesInTheStatusLine_ShowsWhatCameAfterTheTimeoutMessage(string reply, string shownAfter)
    {
        FakeTimeProvider time = new(DateTimeOffset.UnixEpoch);
        StalledConnection connection = new(Encoding.Latin1.GetBytes(reply), 65536);
        RecordingTransferEvents events = new();
        Task<TransferResult> transfer = new HttpProtocolHandler(QueueConnector.For(connection), new SilentAuthenticator())
            .ExecuteAsync(new TransferContext
            {
                Url = CurlUrl.Parse("http://127.0.0.1:27402/"),
                Output = new MemoryStream(),
                Events = events,
                TimeProvider = time,
                MaxTime = TimeSpan.FromSeconds(1),
                Http = new HttpRequestOptions { Version = HttpVersionPreference.Http11 },
            }).AsTask();
        await connection.Stalled.WaitAsync(TimeSpan.FromSeconds(30));
        time.Advance(TimeSpan.FromMilliseconds(1000));

        TransferResult result = await transfer.WaitAsync(TimeSpan.FromSeconds(30));

        string[] expected = ["* Operation timed out after 1000 milliseconds with 0 bytes received", .. shownAfter.Split('|')];
        string[] shown = [.. events.Events.SkipWhile(line => line != expected[0]).Take(expected.Length)];
        Assert.AreEqual(CurlExitCode.OperationTimedOut, result.ExitCode);
        CollectionAssert.AreEqual(expected, shown);
    }
}
