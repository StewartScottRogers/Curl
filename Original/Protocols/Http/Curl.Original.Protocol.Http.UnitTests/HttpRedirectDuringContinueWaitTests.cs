using System.Text;
using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Pins the <c>-v</c> lines curl 8.24.0 writes for a redirect <c>-L</c> follows whose request had a body (BL-7516, measured on
/// Windows and Linux): decided at the first <c>Location</c> header, and another line while the body waits for <c>100 Continue</c>.
/// </summary>
[TestClass]
public sealed class HttpRedirectDuringContinueWaitTests
{
    private const string StopSending = "* HTTP error before end of send, stop sending";

    private const string Aborted = "* abort upload";

    private const string Location = "< Location: /next\r\n";

    private const string ShuttingDown = "* shutting down connection #0";

    private static readonly TimeSpan NeverArrives = TimeSpan.FromSeconds(30);

    private readonly PushedBytesConnection server = new();

    private readonly RecordingTransferEvents events = new();

    [TestMethod]
    [DataRow(2000, "", new[] { "* close instead of sending 2000 more bytes", Location, ShuttingDown }, DisplayName = "2000 bytes left")]
    [DataRow(2000, "Connection: close\r\n", new[] { "* close instead of sending 2000 more bytes", Location, ShuttingDown }, DisplayName = "2000 bytes left on a closing connection")]
    [DataRow(1999, "", new[] { Location, StopSending, Aborted, ShuttingDown }, DisplayName = "1999 bytes left")]
    [DataRow(1999, "Connection: close\r\n", new[] { Location, ShuttingDown }, DisplayName = "1999 bytes left on a closing connection")]
    public async Task ExecuteAsync_FollowedRedirectDuringTheWait_WritesCurlsLines(int length, string connection, string[] expected)
    {
        Answer($"HTTP/1.1 302 X\r\nLocation: /next\r\n{connection}Content-Length: 0\r\n\r\n");

        await RunAsync("Expect: 100-continue", new BytesBody(new byte[length], "a/b"));

        CollectionAssert.AreEqual(expected, Lines(), string.Join(" | ", Lines()));
    }

    [TestMethod]
    public async Task ExecuteAsync_FollowedRedirectDuringTheWaitOfAnUnsizedBody_NamesNoLength()
    {
        Answer("HTTP/1.1 302 X\r\nLocation: /next\r\nContent-Length: 0\r\n\r\n");

        await RunAsync("Expect: 100-continue", new StreamBody(new MemoryStream(new byte[5]), null, "a/b"));

        CollectionAssert.AreEqual(new[] { "* close instead of sending unknown amount of more bytes", Location, ShuttingDown }, Lines(), string.Join(" | ", Lines()));
    }

    [TestMethod]
    [DataRow("X-A: 1\r\nLocation: /next\r\n", new[] { "< X-A: 1\r\n", "* Need to rewind upload for next request", Location }, DisplayName = "a Location after another header")]
    [DataRow("X-A: 1\r\n", new[] { "< X-A: 1\r\n" }, DisplayName = "no Location")]
    [DataRow("Location: \r\n", new[] { "< Location: \r\n" }, DisplayName = "an empty Location")]
    public async Task ExecuteAsync_RedirectAfterTheBodyWasSent_WritesTheRewindLineBeforeTheLocation(string headers, string[] expected)
    {
        Answer($"HTTP/1.1 302 X\r\n{headers}Content-Length: 0\r\n\r\n");

        await RunAsync("Expect:", new BytesBody("abc"u8.ToArray(), "a/b"));

        string[] lines = [.. events.Events.SkipWhile(line => !line.StartsWith("< HTTP/", StringComparison.Ordinal)).Skip(1).TakeWhile(line => !line.StartsWith("< Content-Length", StringComparison.Ordinal))];
        CollectionAssert.AreEqual(expected, lines, string.Join(" | ", lines));
    }

    private void Answer(string response)
    {
        server.Push(Encoding.ASCII.GetBytes(response));
        server.Close();
    }

    private string[] Lines() =>
        [.. events.Events.SkipWhile(line => !line.StartsWith("< HTTP/", StringComparison.Ordinal)).Where(line => line.StartsWith("* ", StringComparison.Ordinal) || line == Location).Where(line => line != "* Ignoring the response-body")];

    private async Task RunAsync(string expect, HttpRequestBody body)
    {
        TransferContext context = new()
        {
            Url = CurlUrl.Parse("http://example.com/"),
            Output = new MemoryStream(),
            Events = events,
            TimeProvider = new FakeTimeProvider(DateTimeOffset.UnixEpoch),
            Http = new HttpRequestOptions { Headers = [expect], Body = body, FollowRedirects = true },
        };

        TransferResult result = await new HttpProtocolHandler(QueueConnector.For([server]), new SilentAuthenticator()).ExecuteAsync(context).AsTask().WaitAsync(NeverArrives);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
    }
}
