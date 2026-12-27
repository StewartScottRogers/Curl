using System.Text;
using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Pins the "out of N bytes" of <c>-m</c>'s message for a cut reply head, and the closing <c>-v</c> line of one
/// with a <c>Content-Length</c> too large to hold, as curl 8.24.0 writes them (measured, BL-7456).
/// </summary>
[TestClass]
public sealed class HttpCutHeadSizeTests
{
    private const string Ok = "HTTP/1.1 200 OK\r\n";

    private const string Five = "Content-Length: 5\r\n";

    private const string Huge = "Content-Length: 99999999999999999999\r\n";

    private const string NoSize = "0 bytes received";

    private const string OfFive = "0 out of 5 bytes received";

    private const string OfNone = "0 out of 0 bytes received";

    [TestMethod]
    [DataRow(Ok + Five + "A: 1\r\n", false, OfFive)]
    [DataRow(Ok + Five, false, NoSize)]
    [DataRow(Ok + Five + "B", false, OfFive)]
    [DataRow(Ok + Five + "\r", false, OfFive)]
    [DataRow(Ok + Five + " ", false, NoSize)]
    [DataRow(Ok + Five + "A: 1\r\n ", false, OfFive)]
    [DataRow(Ok + Five + "A: 1\r\n", true, NoSize)]
    [DataRow(Ok + Huge + "A: 1\r\n", false, NoSize)]
    [DataRow("HTTP/1.1 204 No\r\n", false, OfNone)]
    [DataRow("HTTP/1.1 304 No\r\n" + Five + "A: 1\r\n", false, OfNone)]
    [DataRow("HTTP/1.1 103 E\r\n" + Five + "A: 1\r\n", false, NoSize)]
    [DataRow("HTTP/1.1 103 E\r\n" + Five + "\r\n" + Ok + "A: 1\r\n", false, NoSize)]
    public async Task ExecuteAsync_HeadCutByMaxTime_NamesTheSizeItsActedHeadersGave(string reply, bool ignoresContentLength, string ending)
    {
        FakeTimeProvider time = new(DateTimeOffset.UnixEpoch);
        StalledConnection connection = new(Encoding.Latin1.GetBytes(reply), 65536);
        Task<TransferResult> transfer = RunAsync(connection, new RecordingTransferEvents(), time, ignoresContentLength).AsTask();
        await connection.Stalled.WaitAsync(TimeSpan.FromSeconds(30));
        time.Advance(TimeSpan.FromMilliseconds(1000));

        TransferResult result = await transfer.WaitAsync(TimeSpan.FromSeconds(30));

        Assert.AreEqual(CurlExitCode.OperationTimedOut, result.ExitCode);
        Assert.AreEqual("Operation timed out after 1000 milliseconds with " + ending, result.ErrorMessage);
    }

    [TestMethod]
    [DataRow(Ok + Huge + "A: 1\r\n", "* shutting down connection #0")]
    [DataRow(Ok + Huge, "* Connection #0 to host 127.0.0.1:27443 left intact")]
    [DataRow(Ok + "A: 1\r\n", "* Connection #0 to host 127.0.0.1:27443 left intact")]
    public async Task ExecuteAsync_HeadCutByTheClose_KeepsNoConnectionOnceAnOverflowingLengthWasRead(string reply, string closing)
    {
        RecordingTransferEvents events = new();

        await RunAsync(new ScriptedConnection(Encoding.Latin1.GetBytes(reply), 65536), events, TimeProvider.System, false)
            .AsTask().WaitAsync(TimeSpan.FromSeconds(30));

        Assert.AreEqual(closing, events.Events[^1]);
    }

    [TestMethod]
    public void OfCutHead_InvalidContentLength_GivesNoSize() =>
        Assert.IsNull(HttpContentLength.OfCutHead(200, [new HttpResponseHeader("Content-Length", "x")], ignoresContentLength: false));

    private static ValueTask<TransferResult> RunAsync(IConnection connection, RecordingTransferEvents events, TimeProvider time, bool ignoresContentLength) =>
        new HttpProtocolHandler(QueueConnector.For(connection), new SilentAuthenticator())
            .ExecuteAsync(new TransferContext
            {
                Url = CurlUrl.Parse("http://127.0.0.1:27443/"),
                Output = new MemoryStream(),
                Events = events,
                TimeProvider = time,
                MaxTime = ReferenceEquals(time, TimeProvider.System) ? null : TimeSpan.FromSeconds(1),
                Http = new HttpRequestOptions { Version = HttpVersionPreference.Http11, IgnoreContentLength = ignoresContentLength },
            });
}
