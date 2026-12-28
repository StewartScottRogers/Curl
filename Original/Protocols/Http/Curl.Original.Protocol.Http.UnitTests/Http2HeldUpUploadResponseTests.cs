using System.Net.Sockets;
using System.Text;
using Curl.Http2;
using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Pins BL-7428: a response that arrives while an HTTP/2 upload waits for window is delivered then, not once the upload has
/// ended, as curl 8.24.0 writes it, and the upload goes on beside it. The body is longer than the window.
/// </summary>
[TestClass]
public sealed class Http2HeldUpUploadResponseTests
{
    private const int BodyLength = 200_000;

    private const int Window = 65_535;

    private static readonly TimeSpan NeverArrives = TimeSpan.FromSeconds(30);

    private static readonly TimeSpan MaximumTime = TimeSpan.FromSeconds(20);

    private readonly PushedBytesConnection peer = new();

    private readonly HpackEncoder server = new();

    private readonly FakeTimeProvider time = new(DateTimeOffset.UnixEpoch);

    private readonly ExpectedTextStream output = new();

    public Http2HeldUpUploadResponseTests() => peer.Push(Http2FrameCodec.Serialize(Http2FrameFactory.CreateSettings([])));

    [TestMethod]
    [DataRow("200", true, DisplayName = "a 200 that ends the stream")]
    [DataRow("200", false, DisplayName = "a 200 that leaves the stream open")]
    [DataRow("413", false, DisplayName = "a 413 that leaves the stream open")]
    public async Task ExecuteAsync_AnAnswerWhileTheWindowNeverOpens_WritesItAtOnceAndTimesOutWith28(string status, bool endsStream)
    {
        Answer(status, endsStream);

        Task<TransferResult> transfer = StartAsync();
        await output.HoldsAsync("ok\n").WaitAsync(NeverArrives);
        time.Advance(MaximumTime);
        TransferResult result = await transfer.WaitAsync(NeverArrives);

        Assert.AreEqual(CurlExitCode.OperationTimedOut, result.ExitCode, result.ErrorMessage);
        Assert.AreEqual("ok\n", output.Text);
        Assert.IsLessThanOrEqualTo(2L * 65_536, result.Report!.UploadSize);
    }

    [TestMethod]
    public async Task ExecuteAsync_A413ThatEndsTheStreamLaterStopsTheUploadAndSucceeds()
    {
        Answer("413", endsStream: false);

        Task<TransferResult> transfer = StartAsync();
        await output.HoldsAsync("ok\n").WaitAsync(NeverArrives);
        peer.Push(Http2FrameCodec.Serialize(Http2FrameFactory.CreateData(1, ReadOnlyMemory<byte>.Empty, isEndStream: true)));
        TransferResult result = await transfer.WaitAsync(NeverArrives);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        // What was read by the time the status arrived, as for a 413 that ends the stream: not the read after it.
        Assert.IsLessThanOrEqualTo(2L * 65_536, result.Report!.UploadSize);
    }

    [TestMethod]
    public async Task ExecuteAsync_TheWindowOpensAfterA200WasWritten_SendsTheWholeBody()
    {
        Answer("200", endsStream: true);

        Task<TransferResult> transfer = StartAsync();
        await output.HoldsAsync("ok\n").WaitAsync(NeverArrives);
        OpenWindow();
        TransferResult result = await transfer.WaitAsync(NeverArrives);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        Assert.AreEqual((long)BodyLength, result.Report!.UploadSize);
    }

    [TestMethod]
    [DataRow("error", CurlExitCode.Http2Stream, DisplayName = "a reset with an error")]
    [DataRow("close", CurlExitCode.PartialFile, DisplayName = "the connection's close")]
    [DataRow("reset", CurlExitCode.RecvError, DisplayName = "the connection's reset")]
    public async Task ExecuteAsync_TheUploadFailsAfterTheWholeAnswerWasWritten_FailsAfterIt(string end, CurlExitCode expected)
    {
        Answer("200", endsStream: true);

        Task<TransferResult> transfer = StartAsync();
        await output.HoldsAsync("ok\n").WaitAsync(NeverArrives);
        End(end);
        TransferResult result = await transfer.WaitAsync(NeverArrives);

        Assert.AreEqual(expected, result.ExitCode, result.ErrorMessage);
    }

    // curl 8.24.0 on Linux, against a server that answers and then resets the connection: exit 18, Send failure: Broken pipe
    // (BL-7457). A write gets SocketError.Shutdown for that pipe; any other failed write stays exit 55.
    [TestMethod]
    [DataRow(SocketError.Shutdown, CurlExitCode.PartialFile, DisplayName = "a broken pipe")]
    [DataRow(SocketError.ConnectionAborted, CurlExitCode.SendError, DisplayName = "an aborted connection")]
    public async Task ExecuteAsync_AWriteFailsAfterTheWholeAnswerWasWritten_FailsWithTheSendsWords(SocketError error, CurlExitCode expected)
    {
        IOException failure = new("write", new SocketException((int)error));
        Answer("200", endsStream: true);

        Task<TransferResult> transfer = StartAsync();
        await output.HoldsAsync("ok\n").WaitAsync(NeverArrives);
        peer.WriteFailure = failure;
        OpenWindow();
        TransferResult result = await transfer.WaitAsync(NeverArrives);

        Assert.AreEqual(expected, result.ExitCode, result.ErrorMessage);
        Assert.AreEqual(CurlSocketErrorText.SendFailure(failure), result.ErrorMessage);
        Assert.AreEqual("ok\n", output.Text);
    }

    // nginx answers 405 and closes while the body is still going out: curl 8.24.0 on Windows writes the answer and exits 0,
    // whichever write fails first (BL-7469, STD-625). The frame type is the fourth byte: 0 DATA, 1 HEADERS.
    [TestMethod]
    [DataRow(true, DisplayName = "the body's writes fail")]
    [DataRow(false, DisplayName = "every write after the HEADERS fails, the SETTINGS acknowledgement too")]
    public async Task ExecuteAsync_WritesFailOnceTheServerAnsweredAndClosed_WritesTheAnswerAndSucceeds(bool onlyData)
    {
        bool headersSent = false;
        peer.WriteFailure = new IOException("write", new SocketException((int)SocketError.ConnectionAborted));
        peer.FailsWrite = bytes =>
        {
            bool fails = headersSent && (!onlyData || (bytes.Length > 9 && bytes.Span[3] == 0));
            headersSent |= bytes.Length > 9 && bytes.Span[3] == 1;
            return fails;
        };
        Answer("405", endsStream: true);

        TransferResult result = await StartAsync().WaitAsync(NeverArrives);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        Assert.AreEqual("ok\n", output.Text);
    }

    [TestMethod]
    public async Task ExecuteAsync_TheSourceFailsAfterA200WasWritten_FailsWith26()
    {
        Answer("200", endsStream: false);
        BrokenSource source = new();

        Task<TransferResult> transfer = StartAsync(new StreamBody(source, BodyLength, "application/octet-stream"));
        await output.HoldsAsync("ok\n").WaitAsync(NeverArrives);
        OpenWindow();
        TransferResult result = await transfer.WaitAsync(NeverArrives);

        Assert.AreEqual(CurlExitCode.ReadError, result.ExitCode, result.ErrorMessage);
    }

    [TestMethod]
    public async Task ExecuteAsync_ASourceThatMakesTheUploadWaitAfterA200WasWritten_SendsTheWholeBody()
    {
        Answer("200", endsStream: true);

        Task<TransferResult> transfer = StartAsync(new StreamBody(new YieldingSource(), BodyLength, "application/octet-stream"));
        await output.HoldsAsync("ok\n").WaitAsync(NeverArrives);
        OpenWindow();
        TransferResult result = await transfer.WaitAsync(NeverArrives);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        Assert.AreEqual((long)BodyLength, result.Report!.UploadSize);
    }

    private void Answer(string status, bool endsStream)
    {
        peer.Push(Http2FrameCodec.Serialize(Http2FrameFactory.CreateHeaders(1, server.Encode([new(":status", status)]), isEndStream: false, isEndHeaders: true)));
        peer.Push(Http2FrameCodec.Serialize(Http2FrameFactory.CreateData(1, "ok\n"u8.ToArray(), endsStream)));
    }

    private void End(string end)
    {
        if (end == "error")
        {
            peer.Push(Http2FrameCodec.Serialize(Http2FrameFactory.CreateRstStream(1, Http2ErrorCode.InternalError)));
        }
        else if (end == "close")
        {
            peer.Close();
        }
        else
        {
            peer.Fail(new IOException("reset", new SocketException((int)SocketError.ConnectionReset)));
        }
    }

    private void OpenWindow()
    {
        peer.Push(Http2FrameCodec.Serialize(Http2FrameFactory.CreateWindowUpdate(0, BodyLength)));
        peer.Push(Http2FrameCodec.Serialize(Http2FrameFactory.CreateWindowUpdate(1, BodyLength)));
    }

    private Task<TransferResult> StartAsync(HttpRequestBody? body = null)
    {
        TransferContext context = new()
        {
            Url = CurlUrl.Parse("http://example.com/up"),
            Output = output,
            Events = new RecordingTransferEvents(),
            TimeProvider = time,
            MaxTime = MaximumTime,
            Http = new HttpRequestOptions
            {
                Version = HttpVersionPreference.Http2PriorKnowledge,
                Headers = ["Expect:"],
                Body = body ?? new BytesBody(new byte[BodyLength], "application/octet-stream"),
            },
        };

        return new HttpProtocolHandler(QueueConnector.For([peer]), new SilentAuthenticator()).ExecuteAsync(context).AsTask();
    }

    /// <summary>A source of <see cref="BodyLength" /> zero bytes no read of which ends at once.</summary>
    private sealed class YieldingSource : MemoryStream
    {
        public YieldingSource()
            : base(new byte[BodyLength])
        {
        }

        public override bool CanSeek => false;

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            await Task.Yield();
            return Read(buffer.Span);
        }
    }

    /// <summary>A source that gives one window's worth of bytes and then fails.</summary>
    private sealed class BrokenSource : MemoryStream
    {
        private int reads;

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
            reads++ < 2 ? ValueTask.FromResult(buffer.Length) : ValueTask.FromException<int>(new IOException("broken"));

        public override bool CanSeek => false;
    }
}
