using System.Text;
using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Pins what an HTTP/1.1 reply head <c>-m</c> cuts shows of a line still held (BL-7401), as curl 8.24.0 shows it
/// (measured with its official Windows build through <c>Record-CurlExchange.ps1</c>).
/// </summary>
[TestClass]
public sealed class HttpReplyHeadCutByTimeoutTests
{
    private const string Status101 = "HTTP/1.1 101 X\r\n";

    private const string Status200 = "HTTP/1.1 200 OK\r\n";

    private const string Interim = "HTTP/1.1 103 E\r\n";

    private const string TimedOut = "* Operation timed out after 1000 milliseconds with 0 bytes received";

    private const string Invalid = "|* Invalid response header";

    [TestMethod]
    [DataRow(Status200 + "bad\r\n", Status200, "", "< bad\r\n" + Invalid, 0)]
    [DataRow(Status101 + "A: 1\r\nbad\r\n", Status101 + "A: 1\r\n", "< A: 1\r\n", "< bad\r\n" + Invalid, 1)]
    [DataRow(Status200 + "A: 1\r\nbad\r\n", Status200 + "A: 1\r\n", "< A: 1\r\n", "< bad\r\n" + Invalid, 1)]
    [DataRow(Interim + "bad\r\n", Interim, "", "< bad\r\n" + Invalid, 0)]
    [DataRow(Status200 + "bad", Status200, "", "< bad", 0)]
    [DataRow(Status200 + "bad\r\n ", Status200, "", "< bad", 0)]
    [DataRow(Status200 + "A: 1\r\n ", Status200 + "A: 1\r\n", "< A: 1\r\n", "", 1)]
    public async Task ExecuteAsync_HeadHeldOpenPastMaxTime_ShowsTheHeldLineAfterTheTimeoutMessage(string reply, string written, string shownBefore, string shownAfter, int headers)
    {
        FakeTimeProvider time = new(DateTimeOffset.UnixEpoch);
        StalledConnection connection = new(Encoding.Latin1.GetBytes(reply), 65536);
        RecordingTransferEvents events = new();
        MemoryStream headerOutput = new();
        Task<TransferResult> transfer = new HttpProtocolHandler(QueueConnector.For(connection), new SilentAuthenticator())
            .ExecuteAsync(new TransferContext
            {
                Url = CurlUrl.Parse("http://127.0.0.1:27401/"),
                Output = new MemoryStream(),
                HeaderOutput = headerOutput,
                Events = events,
                TimeProvider = time,
                MaxTime = TimeSpan.FromSeconds(1),
                Http = new HttpRequestOptions { Version = HttpVersionPreference.Http11 },
            }).AsTask();
        await connection.Stalled.WaitAsync(TimeSpan.FromSeconds(30));
        time.Advance(TimeSpan.FromMilliseconds(1000));

        TransferResult result = await transfer.WaitAsync(TimeSpan.FromSeconds(30));

        string statusLine = "< " + reply[..(reply.IndexOf('\n') + 1)];
        string[] expected = [statusLine, .. shownBefore.Split('|', StringSplitOptions.RemoveEmptyEntries), TimedOut, .. shownAfter.Split('|', StringSplitOptions.RemoveEmptyEntries)];
        string[] shown = [.. events.Events.Where(line => line.StartsWith("< ", StringComparison.Ordinal) || line == TimedOut || line == Invalid[1..])];
        Assert.AreEqual(CurlExitCode.OperationTimedOut, result.ExitCode);
        Assert.AreEqual(written, Encoding.Latin1.GetString(headerOutput.ToArray()));
        Assert.AreEqual(headers, result.Report!.ResponseHeadersStored);
        Assert.AreEqual(headers, result.Report.HeaderCount);
        Assert.AreEqual(written.Length, result.Report.HeaderSize);
        CollectionAssert.AreEqual(expected, shown);
    }
}
