using System.Text;
using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Pins the <c>-v</c> lines curl 8.24.0 writes for an HTTP/1.x upload stopped by a status of 300 or above that closes its
/// connection: after the response, not before its empty line (measured, BL-7439 Notes). The body is 30 bytes at 10 bytes a
/// second, and the server answers after the first 10.
/// </summary>
[TestClass]
public sealed class HttpClosingRefusalDuringUploadTests
{
    private const string DoneReading = "* we are done reading and this is set to close, stop send";

    private const string Aborted = "* abort upload after having sent 10 bytes";

    private const string ShuttingDown = "* shutting down connection #0";

    private const string StopSending = "* HTTP error before end of send, stop sending";

    private const string Close = "Connection: close\r\n";

    private static readonly TimeSpan NeverArrives = TimeSpan.FromSeconds(30);

    private readonly PushedBytesConnection server = new();

    private readonly RecordingTransferEvents events = new();

    private readonly FakeTimeProvider clock = new(DateTimeOffset.UnixEpoch);

    [TestMethod]
    [DataRow("413 X", Close + "Content-Length: 4\r\n", new[] { "< \r\n", DoneReading, Aborted, ShuttingDown }, DisplayName = "a counted body")]
    [DataRow("302 X", Close + "Content-Length: 4\r\n", new[] { "< \r\n", DoneReading, Aborted, ShuttingDown }, DisplayName = "a redirect without -L")]
    [DataRow("413 X", Close, new[] { "< \r\n", Aborted, ShuttingDown }, DisplayName = "a body the server's close ends")]
    [DataRow("413 X", "Content-Length: 4\r\n", new[] { StopSending, Aborted, "< \r\n", ShuttingDown }, DisplayName = "a connection kept open")]
    public async Task ExecuteAsync_RefusedWhileTheBodyIsSent_WritesTheLinesWhereCurlDoes(string status, string headers, string[] expected)
    {
        Task<TransferResult> transfer = Start("Expect:", followsRedirects: false);
        await clock.TimerCreatedAsync(TimeSpan.FromSeconds(1)).WaitAsync(NeverArrives);
        Answer(status, headers, "big\n");
        TransferResult result = await transfer.WaitAsync(NeverArrives);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        CollectionAssert.AreEqual(expected, LinesAfterTheHeaders());
    }

    [TestMethod]
    public async Task ExecuteAsync_ClosingRedirectFollowedWhileTheBodyIsSent_OnlyShutsDownAfterTheResponse()
    {
        Task<TransferResult> transfer = Start("Expect:", followsRedirects: true);
        await clock.TimerCreatedAsync(TimeSpan.FromSeconds(1)).WaitAsync(NeverArrives);
        Answer("302 X", Close + "Location: /next\r\nContent-Length: 0\r\n", string.Empty);
        TransferResult result = await transfer.WaitAsync(NeverArrives);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        CollectionAssert.AreEqual(new[] { "* Need to rewind upload for next request", "* close instead of sending 20 more bytes", "* Keep sending data to get tossed away", "< \r\n", ShuttingDown }, LinesAfterTheHeaders(), string.Join(" | ", LinesAfterTheHeaders()));
    }

    [TestMethod]
    [DataRow("Content-Length: 4\r\n", new[] { "< \r\n", DoneReading, "* abort upload", ShuttingDown }, DisplayName = "a counted body")]
    [DataRow("", new[] { "< \r\n", "* abort upload", ShuttingDown }, DisplayName = "a body the server's close ends")]
    public async Task ExecuteAsync_ClosingRefusalDuringTheContinueWait_SaysWhyItStopped(string headers, string[] expected)
    {
        Task<TransferResult> transfer = Start("Expect: 100-continue", followsRedirects: false);
        Answer("413 X", Close + headers, "big\n");
        TransferResult result = await transfer.WaitAsync(NeverArrives);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        CollectionAssert.AreEqual(expected, LinesAfterTheHeaders());
    }

    private void Answer(string status, string headers, string body)
    {
        server.Push(Encoding.ASCII.GetBytes($"HTTP/1.1 {status}\r\n{headers}\r\n{body}"));
        server.Close();
    }

    private string[] LinesAfterTheHeaders() =>
        [.. events.Events.SkipWhile(line => !line.StartsWith("< HTTP/", StringComparison.Ordinal)).Where(line => line.StartsWith("* ", StringComparison.Ordinal) || line == "< \r\n")];

    private Task<TransferResult> Start(string expect, bool followsRedirects)
    {
        TransferContext context = new()
        {
            Url = CurlUrl.Parse("http://example.com/"),
            Output = new MemoryStream(),
            Events = events,
            TimeProvider = clock,
            Http = new HttpRequestOptions
            {
                Headers = [expect],
                Body = new BytesBody(new byte[30], "a/b"),
                FollowRedirects = followsRedirects,
                SendBytesPerSecond = 10,
            },
        };

        return new HttpProtocolHandler(QueueConnector.For([server]), new SilentAuthenticator()).ExecuteAsync(context).AsTask();
    }
}
