using System.Net;
using System.Net.Sockets;
using System.Text;
using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Pins <see cref="HttpProtocolHandler" /> to curl 8.24.0's exit codes and <c>-v</c> lines for an HTTP/1.1 upload whose
/// connection the server ends, right after the request head or later (measured, BL-7384 Notes).
/// </summary>
[TestClass]
public sealed class HttpUploadEndedByServerTests
{
    private const string Interim = "HTTP/1.1 100 Continue\r\n\r\n";

    private const string EmptyReply = "Empty reply from server";

    private static readonly byte[] Content = new byte[200_000];

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    [DataRow("", true, DisplayName = "The write is held up")]
    [DataRow("", false, DisplayName = "The write fails at once")]
    [DataRow(Interim, true, DisplayName = "After 100 Continue")]
    public async Task ExecuteAsync_ClosedUnansweredDuringTheUpload_TellsHowMuchWasSentBeforeTheEmptyReply(string answer, bool holdsWrites)
    {
        (TransferResult result, List<string> info, _) = await UploadAsync(new EndingConnection(answer) { HoldsWrites = holdsWrites }, expects: false);

        string[] expected = [$"abort upload after having sent {result.Report!.UploadSize} bytes", EmptyReply];
        AssertEnd(CurlExitCode.GotNothing, expected, result, info);
        Assert.IsGreaterThan(0, result.Report.UploadSize);
    }

    [TestMethod]
    public async Task ExecuteAsync_ClosedDuringTheWaitForContinue_TellsThatNothingWasSentBeforeTheEmptyReply()
    {
        (TransferResult result, List<string> info, _) = await UploadAsync(new EndingConnection(string.Empty), expects: true);

        AssertEnd(CurlExitCode.GotNothing, ["abort upload", EmptyReply], result, info);
        Assert.AreEqual(0, result.Report!.UploadSize);
    }

    [TestMethod]
    [DataRow("200 OK", false, DisplayName = "200")]
    [DataRow("413 Too Large", true, DisplayName = "413")]
    public async Task ExecuteAsync_ClosedInsideTheResponseBody_TellsOnceHowMuchWasSent(string status, bool stopsSending)
    {
        EndingConnection connection = new($"HTTP/1.1 {status}\r\nContent-Length: 4\r\n\r\n") { HoldsWrites = true };

        (TransferResult result, List<string> info, _) = await UploadAsync(connection, expects: false);

        string abort = $"abort upload after having sent {result.Report!.UploadSize} bytes";
        const string Missing = "end of response with 4 bytes missing";
        AssertEnd(CurlExitCode.PartialFile, stopsSending ? ["HTTP error before end of send, stop sending", abort, Missing] : [abort, Missing], result, info);
    }

    [TestMethod]
    public async Task ExecuteAsync_ResetRightAfterAnOpen200_DeliversItAndReportsTheSendFailure()
    {
        EndingConnection connection = new("HTTP/1.1 200 OK\r\nContent-Length: 4\r\n\r\nfin\n");

        (TransferResult result, List<string> info, string body) = await UploadAsync(connection, expects: false);

        AssertEnd(CurlExitCode.SendError, [result.ErrorMessage!], result, info);
        Assert.StartsWith("Send failure: ", result.ErrorMessage);
        Assert.AreEqual("fin\n", body);
    }

    [TestMethod]
    public async Task ExecuteAsync_BodyShorterThanDeclared_ReportsTheReadFailureToo()
    {
        EndingConnection connection = new(string.Empty) { TakesWrites = true };

        (TransferResult result, List<string> info, _) = await UploadAsync(connection, expects: false, new StreamBody(new MemoryStream(Content), Content.Length + 1, "a/b"));

        AssertEnd(CurlExitCode.ReadError, [result.ErrorMessage!], result, info);
        Assert.Contains($"only {Content.Length}/{Content.Length + 1} of needed bytes read", result.ErrorMessage!);
    }

    [TestMethod]
    [DataRow(false, true, DisplayName = "A file")]
    [DataRow(true, true, DisplayName = "A file opened for asynchronous use")]
    [DataRow(false, false, DisplayName = "A file that cannot be sought")]
    public async Task ExecuteAsync_BodyFromAFile_IsSentWhole(bool isAsync, bool canSeek)
    {
        DirectoryInfo directory = Directory.CreateTempSubdirectory("curl-http-upload-");
        try
        {
            string path = Path.Combine(directory.FullName, "body");
            await File.WriteAllBytesAsync(path, Content, TestContext.CancellationToken);
            EndingConnection connection = new("HTTP/1.1 200 OK\r\nContent-Length: 4\r\n\r\nfin\n") { TakesWrites = true };
            await using UploadFileStream file = new(path, isAsync, canSeek);

            (TransferResult result, _, _) = await UploadAsync(connection, expects: false, new StreamBody(file, Content.Length, "a/b"));

            Diagnostics.Assert("exit code, sent", $"Ok, {Content.Length}", $"{result.ExitCode}, {result.Report!.UploadSize}");
            Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
            Assert.AreEqual(Content.Length, result.Report.UploadSize);
            if (!isAsync && canSeek)
            {
                Assert.AreEqual(HttpRequestBodyWriter.UploadBufferSize, connection.FirstWriteLength, "The first piece goes out with the head.");
            }
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [TestMethod]
    public async Task ExecuteAsync_ReadAfterTheFailedWriteMeetsOnlyTheReset_EndsWithTheSendFailure()
    {
        EndingConnection connection = new(string.Empty) { ReadFailure = new RequestMetResetException(new IOException("alert")) };

        (TransferResult result, _, _) = await UploadAsync(connection, expects: false);

        Diagnostics.Assert("exit code", CurlExitCode.SendError, result.ExitCode);
        Assert.AreEqual(CurlExitCode.SendError, result.ExitCode);
        Assert.StartsWith("Send failure: ", result.ErrorMessage);
    }

    [TestMethod]
    public async Task ExecuteAsync_ResponseWaitingBehindTheFailedWrite_DeliversIt()
    {
        EndingConnection connection = new("HTTP/1.1 413 Too Large\r\nContent-Length: 3\r\n\r\nno\n") { ReadFailure = new RequestMetResetException(new IOException("alert")) };

        (TransferResult result, _, string body) = await UploadAsync(connection, expects: false);

        Diagnostics.Assert("exit code, body", "Ok, no", $"{result.ExitCode}, {body}");
        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual("no\n", body);
    }

    private void AssertEnd(CurlExitCode exitCode, string[] lines, TransferResult result, List<string> info)
    {
        string[] actual = [.. info.Where(line => lines.Contains(line) || line.StartsWith("abort upload", StringComparison.Ordinal))];
        Diagnostics.Assert("exit code, info lines", $"{exitCode}: {string.Join(" | ", lines)}", $"{result.ExitCode}: {string.Join(" | ", info)}");
        Assert.AreEqual(exitCode, result.ExitCode);
        CollectionAssert.AreEqual(lines, actual);
    }

    private async Task<(TransferResult Result, List<string> Info, string Body)> UploadAsync(EndingConnection connection, bool expects, HttpRequestBody? body = null)
    {
        RecordingTransferEvents events = new();
        MemoryStream output = new();
        TransferContext context = new()
        {
            Url = CurlUrl.Parse("http://127.0.0.1:18260/p"),
            Output = output,
            Events = events,
            CancellationToken = TestContext.CancellationToken,
            Http = new HttpRequestOptions { Body = body ?? new BytesBody(Content, "a/b"), Headers = [expects ? "Expect: 100-continue" : "Expect:"] },
            TimeProvider = new FakeTimeProvider(DateTimeOffset.UnixEpoch),
        };

        TransferResult result = await new HttpProtocolHandler(QueueConnector.For(connection), new SilentAuthenticator())
            .ExecuteAsync(context).AsTask().WaitAsync(TimeSpan.FromSeconds(30), TestContext.CancellationToken);
        return (result, [.. events.Info], Encoding.Latin1.GetString(output.ToArray()));
    }

    /// <summary>
    /// A server that takes the request head, with the first piece of the body, gives its answer and closes. Every later write
    /// fails with a reset unless <see cref="HoldsWrites" /> or <see cref="TakesWrites" /> says otherwise.
    /// </summary>
    private sealed class EndingConnection(string answer) : IConnection
    {
        private int given;

        public bool HoldsWrites { get; init; }

        public bool TakesWrites { get; init; }

        /// <summary>What a read fails with once the answer is given, instead of meeting the connection's end.</summary>
        public IOException? ReadFailure { get; init; }

        public int FirstWriteLength { get; private set; }

        public bool IsSecure => false;

        public EndPoint? RemoteEndPoint => null;

        public ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken)
        {
            int length = Math.Min(buffer.Length, answer.Length - given);
            Encoding.Latin1.GetBytes(answer.AsSpan(given, length), buffer.Span);
            given += length;
            if (length == 0 && ReadFailure is not null)
            {
                return ValueTask.FromException<int>(ReadFailure);
            }

            return ValueTask.FromResult(length);
        }

        public async ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken)
        {
            if (FirstWriteLength == 0)
            {
                FirstWriteLength = buffer.Length;
                return;
            }

            if (HoldsWrites)
            {
                await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken).ConfigureAwait(false);
            }

            if (!TakesWrites)
            {
                throw new IOException("Reset.", new SocketException((int)SocketError.ConnectionReset));
            }
        }

        public ValueTask FlushAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    /// <summary>A file read as the body that can say it cannot be sought, as a pipe cannot.</summary>
    private sealed class UploadFileStream(string path, bool isAsync, bool canSeek)
        : FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, isAsync)
    {
        public override bool CanSeek => canSeek;
    }
}
