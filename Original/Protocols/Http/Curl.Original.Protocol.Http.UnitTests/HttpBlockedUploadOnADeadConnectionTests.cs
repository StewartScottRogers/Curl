using System.Text;
using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Pins an upload from a piped standard input whose server ends the connection without an answer while the pipe has nothing to
/// give (BL-7527, ADR-2021). Under <c>-T -</c> curl 8.24.0 is blocked in its read, so its next write fails, exit 55, and is not
/// tried again; under <c>-T .</c> it sees the end at once.
/// </summary>
[TestClass]
public sealed class HttpBlockedUploadOnADeadConnectionTests
{
    private static readonly TimeSpan NeverArrives = TimeSpan.FromSeconds(30);

    private readonly PushedBytesConnection server = new();

    [TestMethod]
    [DataRow("two", false, false, DisplayName = "another piece on a new connection")]
    [DataRow("", false, false, DisplayName = "the end of the pipe on a new connection")]
    [DataRow("two", true, false, DisplayName = "another piece on a reused connection")]
    [DataRow("", true, false, DisplayName = "the end of the pipe on a reused connection")]
    [DataRow("two", true, true, DisplayName = "another piece after a reset")]
    public async Task ExecuteAsync_ServerGoneWhileTheReadBlocks_WaitsForThePipeAndFailsInTheWrite(string next, bool reused, bool resets)
    {
        Pipe pipe = new(blocks: true);
        pipe.Give("one");
        (Task<TransferResult> transfer, QueueConnector connector) = Start(pipe, reused);
        await pipe.WaitsAsync(2).WaitAsync(NeverArrives);
        EndTheConnection(resets);
        pipe.Give(next);

        TransferResult result = await transfer.WaitAsync(NeverArrives);

        Assert.AreEqual(CurlExitCode.SendError, result.ExitCode, result.ErrorMessage);
        Assert.HasCount(1, connector.Targets);
        Assert.AreEqual("3\r\none\r\n".Length, result.Report!.UploadSize);
    }

    [TestMethod]
    public async Task ExecuteAsync_ServerGoneWhileASourceThatDoesNotBlockWaits_EndsWithoutThePipe()
    {
        Pipe pipe = new(blocks: false);
        pipe.Give("one");
        (Task<TransferResult> transfer, _) = Start(pipe, reused: false);
        await pipe.WaitsAsync(2).WaitAsync(NeverArrives);
        EndTheConnection(resets: false);

        TransferResult result = await transfer.WaitAsync(NeverArrives);

        Assert.AreEqual(CurlExitCode.GotNothing, result.ExitCode, result.ErrorMessage);
    }

    [TestMethod]
    public async Task ExecuteAsync_ServerAnswersWhileTheReadBlocks_EndsWithoutThePipe()
    {
        Pipe pipe = new(blocks: true);
        pipe.Give("one");
        (Task<TransferResult> transfer, _) = Start(pipe, reused: false);
        await pipe.WaitsAsync(2).WaitAsync(NeverArrives);
        server.Push("HTTP/1.1 413 Too Large\r\nConnection: close\r\nContent-Length: 0\r\n\r\n"u8.ToArray());
        server.Close();

        TransferResult result = await transfer.WaitAsync(NeverArrives);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        Assert.AreEqual(413, result.Report!.ResponseCode);
    }

    [TestMethod]
    public async Task ExecuteAsync_SourceThatBlocks_SendsTheHeadWithTheFirstPiece()
    {
        Pipe pipe = new(blocks: true);
        (Task<TransferResult> transfer, _) = Start(pipe, reused: false);
        await pipe.WaitsAsync(1).WaitAsync(NeverArrives);
        Assert.IsEmpty(server.Written);
        pipe.Give("one");
        pipe.Give(string.Empty);
        server.Push("HTTP/1.1 200 OK\r\nContent-Length: 0\r\n\r\n"u8.ToArray());

        TransferResult result = await transfer.WaitAsync(NeverArrives);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        Assert.EndsWith("\r\n\r\n3\r\none\r\n0\r\n\r\n", Encoding.ASCII.GetString(server.Written));
    }

    [TestMethod]
    public async Task WriteAsync_ConnectionEndedBeforeThePieceCame_FailsInTheWriteOfThatPieceWithoutReadingOn()
    {
        Pipe pipe = new(blocks: true);
        pipe.Give("one");
        HttpEarlyResponseConnection watch = new(server);
        HttpRequestBodyWriter writer = new(server) { EarlyResponseRead = watch };
        Task writing = writer.WriteAsync(new StreamBody(pipe, null, "a/b"), isChunked: true, CancellationToken.None).AsTask();
        await pipe.WaitsAsync(2).WaitAsync(NeverArrives);
        EndTheConnection(resets: false);
        Assert.IsNull(await watch.ReadStatusCodeAsync(CancellationToken.None).WaitAsync(NeverArrives));
        pipe.Give("two");

        HttpTransferException failure = await Assert.ThrowsExactlyAsync<HttpTransferException>(() => writing.WaitAsync(NeverArrives));

        Assert.AreEqual(CurlExitCode.SendError, failure.ExitCode);
        Assert.AreEqual(2, pipe.ReadCount);
    }

    [TestMethod]
    [DataRow(true, "Timeout was reached", "operation aborted by callback", DisplayName = "curl gives up the read, off Windows")]
    [DataRow(false, "Operation timed out after 3000 milliseconds with 0 bytes received", "Operation timed out after 3000 milliseconds with 0 bytes received", DisplayName = "curl does not")]
    public async Task ExecuteAsync_MaxTimePassesWhileThePipeIsSilent_SaysWhatEndedIt(bool readGivesUp, string message, string infoLine)
    {
        FakeTimeProvider time = new(DateTimeOffset.UnixEpoch);
        RecordingTransferEvents events = new();
        Pipe pipe = new(blocks: true) { WaitsInReadThatMaxTimeAborts = readGivesUp };
        pipe.Give("one");
        (Task<TransferResult> transfer, _) = Start(pipe, reused: false, time, events);
        await pipe.WaitsAsync(2).WaitAsync(NeverArrives);
        time.Advance(TimeSpan.FromSeconds(3));

        TransferResult result = await transfer.WaitAsync(NeverArrives);

        Assert.AreEqual(CurlExitCode.OperationTimedOut, result.ExitCode);
        Assert.AreEqual(message, result.ErrorMessage);
        CollectionAssert.Contains(events.Info, infoLine);
    }

    private void EndTheConnection(bool resets)
    {
        server.WriteFailure = new IOException("Connection reset by peer");
        if (resets)
        {
            server.Fail(new IOException("Connection reset by peer"));
        }
        else
        {
            server.Close();
            // Every later read sees the end too.
            server.Close();
        }
    }

    private (Task<TransferResult> Transfer, QueueConnector Connector) Start(Pipe pipe, bool reused, FakeTimeProvider? time = null, RecordingTransferEvents? events = null)
    {
        QueueConnector connector = new(
            ConnectResult.Connected(server, null, isReused: reused, connectionNumber: 0),
            ConnectResult.Connected(new ScriptedConnection("HTTP/1.1 200 OK\r\nContent-Length: 0\r\n\r\n"u8.ToArray(), 65536), null, connectionNumber: 1));
        TransferContext context = new()
        {
            Url = CurlUrl.Parse("http://example.com/a"),
            Output = new MemoryStream(),
            Upload = pipe,
            TimeProvider = time ?? TimeProvider.System,
            MaxTime = time is null ? null : TimeSpan.FromSeconds(3),
            Events = events ?? new RecordingTransferEvents(),
            Http = new HttpRequestOptions { Headers = ["Expect:"] },
        };
        return (new HttpProtocolHandler(connector, new SilentAuthenticator()).ExecuteAsync(context).AsTask(), connector);
    }

    /// <summary>Standard input from a pipe: each read waits for the next piece the test gives, and an empty one is its end.</summary>
    private sealed class Pipe(bool blocks) : MemoryStream, IRewindableUpload
    {
        private readonly PushedBytesConnection pieces = new();

        public override bool CanSeek => false;

        public bool CanRewind => false;

        public bool HasBeenRead => ReadCount > 0;

        public int ReadCount => pieces.ReadCount;

        public bool BlocksWhileRead => blocks;

        public bool WaitsInReadThatMaxTimeAborts { get; init; }

        public void Give(string piece) => pieces.Push(Encoding.ASCII.GetBytes(piece));

        public Task WaitsAsync(int reads) => pieces.ReadsAskedAsync(reads);

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) => pieces.ReadAsync(buffer, cancellationToken);
    }
}
