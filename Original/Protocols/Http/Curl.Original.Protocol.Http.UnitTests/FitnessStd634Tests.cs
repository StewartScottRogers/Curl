using System.Text;
using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Pins STD-634 and STD-635 (BL-7499): a reused connection that ends before a whole status line came is given up for a
/// fresh one, and an upload already read from a standard input that cannot be rewound ends that retry with exit 65.
/// Measured with curl 8.24.0 on Windows and Linux.
/// </summary>
[TestClass]
public sealed class FitnessStd634Tests
{
    private const string Url = "http://127.0.0.1:18634/b";

    private const string Ok = "HTTP/1.1 200 OK\r\nContent-Length: 2\r\n\r\nok";

    private const string Retried = "Connection died, retrying a fresh connect (retry count: 1)";

    [TestMethod]
    [DataRow("HTTP/1.1 2", false, DisplayName = "part of a status line, then the end")]
    [DataRow("HTTP/1.1 2", true, DisplayName = "part of a status line, then a reset")]
    [DataRow("HTTP/1.1 200 OK\r", false, DisplayName = "a status line without its line feed")]
    public async Task ExecuteAsync_ReusedConnectionEndsInsideTheStatusLine_SendsTheRequestAgain(string received, bool resets)
    {
        QueueConnector connector = DeadThenFresh(received, resets);
        RecordingTransferEvents events = new();

        TransferResult result = await RunAsync(connector, events, upload: null);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        Assert.AreEqual(200, result.Report!.ResponseCode);
        Assert.HasCount(2, connector.Targets);
        CollectionAssert.Contains(events.Info, Retried);
    }

    [TestMethod]
    [DataRow("HTTP/1.1 200 OK\r\n", DisplayName = "a whole status line")]
    [DataRow("HTTP/1.1 100 Continue\r\n\r\n", DisplayName = "a whole 100 response")]
    [DataRow("HTTP/1.1 100 Continue\r\n\r\nHTTP/1.1 2", DisplayName = "part of a status line after a 100 response")]
    public async Task ExecuteAsync_ReusedConnectionEndsAfterAWholeLine_IsNotRetried(string received)
    {
        QueueConnector connector = DeadThenFresh(received, resets: false);

        RecordingTransferEvents events = new();

        await RunAsync(connector, events, upload: null);

        Assert.HasCount(1, connector.Targets);
        CollectionAssert.DoesNotContain(events.Info, Retried);
    }

    [TestMethod]
    [DataRow(false, DisplayName = "a pipe curl cannot rewind either")]
    [DataRow(true, DisplayName = "a pipe curl on Windows takes as rewound, and loses what it had sent")]
    public async Task ExecuteAsync_ReusedConnectionDiesAfterAPipedUploadWasRead_EndsWithExit65(bool curlTakesItAsRewound)
    {
        QueueConnector connector = DeadThenFresh(string.Empty, resets: false);
        RecordingTransferEvents events = new();

        TransferResult result = await RunAsync(connector, events, new PipedUpload(curlTakesItAsRewound));

        Assert.AreEqual(CurlExitCode.SendFailRewind, result.ExitCode);
        Assert.AreEqual(HttpTransferMessages.UploadSeekFailed, result.ErrorMessage);
        Assert.HasCount(1, connector.Targets);
        CollectionAssert.Contains(events.Info, Retried);
    }

    [TestMethod]
    public async Task ExecuteAsync_ReusedConnectionDiesBeforeThePipedUploadIsRead_SendsItWhole()
    {
        QueueConnector connector = DeadThenFresh(string.Empty, resets: false);
        PipedUpload upload = new(canRewind: false);

        TransferResult result = await RunAsync(connector, new RecordingTransferEvents(), upload, "Expect: 100-continue");

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        Assert.AreEqual(5, upload.Position);
        Assert.HasCount(2, connector.Targets);
    }

    private static QueueConnector DeadThenFresh(string received, bool resets) => new(
        ConnectResult.Connected(
            new ScriptedConnection(Encoding.Latin1.GetBytes(received), 65536, failureAfterResponse: resets ? new IOException("Connection reset.") : null),
            null,
            isReused: true,
            connectionNumber: 0),
        ConnectResult.Connected(new ScriptedConnection(Encoding.Latin1.GetBytes(Ok), 65536), null, connectionNumber: 1));

    private static ValueTask<TransferResult> RunAsync(QueueConnector connector, RecordingTransferEvents events, Stream? upload, string expect = "Expect:") =>
        new HttpProtocolHandler(connector, new ScriptedAuthenticator(null, null)).ExecuteAsync(
            new TransferContext
            {
                Url = CurlUrl.Parse(Url),
                Output = new MemoryStream(),
                Upload = upload,
                Http = new HttpRequestOptions { Headers = [expect] },
                Events = events,
            });

    /// <summary>Standard input read through a pipe: it cannot seek, and says whether curl would take it as rewound.</summary>
    private sealed class PipedUpload(bool canRewind) : MemoryStream("hello"u8.ToArray()), IRewindableUpload
    {
        public override bool CanSeek => false;

        public bool CanRewind => canRewind;
    }
}
