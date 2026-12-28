using System.Text;
using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Pins that a cut reply head keeps a last header line curl would have refused had a byte followed it (BL-7404), as
/// curl 8.24.0 keeps it (measured with its official Windows build through <c>Record-CurlExchange.ps1</c>).
/// </summary>
[TestClass]
public sealed class HttpCutHeadKeptLastLineTests
{
    private const string Status200 = "HTTP/1.1 200 OK\r\n";

    private const string TwoLocations = "Location: /a\r\nLocation: /b\r\n";

    [TestMethod]
    [DataRow(Status200 + TwoLocations, 2, 0)]
    [DataRow(Status200 + "A: 1\rB\r\n", 1, 0)]
    [DataRow(Status200 + "A: \0\r\n", 1, 0)]
    [DataRow(Status200 + "A: 1\r\n x\rB\r\n", 1, 2)]
    public async Task ExecuteAsync_HeadCutAfterARefusableLine_KeepsIt(string reply, int headers, int shortenedByFolding)
    {
        MemoryStream headerOutput = new();

        TransferResult result = await RunAsync(new ScriptedConnection(Encoding.Latin1.GetBytes(reply), 65536), headerOutput, new RecordingTransferEvents(), null).AsTask().WaitAsync(TimeSpan.FromSeconds(30));

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(reply.Length - shortenedByFolding, result.Report!.HeaderSize);
        Assert.AreEqual(headers, result.Report.ResponseHeadersStored);
    }

    [TestMethod]
    [DataRow(Status200 + TwoLocations + "A: 1\r\n", "Multiple Location headers")]
    [DataRow(Status200 + "A: 1\rB\r\n\r\n", "Carriage return found in header")]
    [DataRow(Status200 + "bad\0\r\n\r\n", "NUL byte in header")]
    public async Task ExecuteAsync_RefusableLineFollowedByAByte_IsRefused(string reply, string message)
    {
        TransferResult result = await RunAsync(new ScriptedConnection(Encoding.Latin1.GetBytes(reply), 65536), new MemoryStream(), new RecordingTransferEvents(), null);

        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
        Assert.AreEqual(message, result.ErrorMessage);
    }

    [TestMethod]
    public async Task ExecuteAsync_MaxTimePassesAfterARefusableLine_KeepsItAndShowsItAfterTheTimeoutMessage()
    {
        FakeTimeProvider time = new(DateTimeOffset.UnixEpoch);
        StalledConnection connection = new(Encoding.Latin1.GetBytes(Status200 + TwoLocations), 65536);
        RecordingTransferEvents events = new();
        MemoryStream headerOutput = new();
        Task<TransferResult> transfer = RunAsync(connection, headerOutput, events, time).AsTask();
        await connection.Stalled.WaitAsync(TimeSpan.FromSeconds(30));
        time.Advance(TimeSpan.FromMilliseconds(1000));

        TransferResult result = await transfer.WaitAsync(TimeSpan.FromSeconds(30));

        Assert.AreEqual(CurlExitCode.OperationTimedOut, result.ExitCode);
        Assert.AreEqual(Status200 + TwoLocations, Encoding.Latin1.GetString(headerOutput.ToArray()));
        Assert.AreEqual(2, result.Report!.ResponseHeadersStored);
        string[] expected = ["* Operation timed out after 1000 milliseconds with 0 bytes received", "< Location: /b\r\n"];
        CollectionAssert.AreEqual(expected, events.Events.SkipWhile(line => line != expected[0]).Take(2).ToArray());
    }

    private static ValueTask<TransferResult> RunAsync(IConnection connection, Stream headerOutput, RecordingTransferEvents events, FakeTimeProvider? time) =>
        new HttpProtocolHandler(QueueConnector.For(connection), new SilentAuthenticator())
            .ExecuteAsync(new TransferContext
            {
                Url = CurlUrl.Parse("http://127.0.0.1:27404/"),
                Output = new MemoryStream(),
                HeaderOutput = headerOutput,
                Events = events,
                TimeProvider = time ?? TimeProvider.System,
                MaxTime = time is null ? null : TimeSpan.FromSeconds(1),
                Http = new HttpRequestOptions { Version = HttpVersionPreference.Http11 },
            });
}
