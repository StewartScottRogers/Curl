using System.Net;
using System.Net.Sockets;
using System.Text;
using Curl.Http2;
using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Pins BL-7569: with <c>--http2-prior-knowledge</c> (and behind a 101) at a server that speaks only HTTP/1.1, what
/// the server said before it closed is read and gives curl's exit 16, and the read made before the first write ends
/// when the connection closes, when the transfer is cancelled and when the server says nothing.
/// </summary>
[TestClass]
public sealed class Http2PriorKnowledgeEarlyAnswerTests
{
    private const string BadRequest = "HTTP/1.1 400 Bad Request\r\n\r\n";

    private const string Request = "GET /x HTTP/1.1\r\nHost: h\r\n\r\n";

    private const string Settings = "\0\0\0\u0004\0\0\0\0\0";

    private const string Headers = "\0\0\u0001\u0001\u0004\0\0\0\u0001\u0088";

    private const string HalfOfData = "\0\0\u000a\0\0\0\0\0\u0001hello";

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    public async Task ExecuteAsync_AnsweredOnConnectAndReset_ReadsTheAnswerBeforeItWritesAndFailsWithExit16()
    {
        // The first write makes the server reset the connection, which drops what was not read.
        PriorKnowledgeConnection connection = new() { Answer = BadRequest, WriteLosesUnreadBytes = true };

        (TransferResult result, string[] lines) = await ExecuteAsync(connection, HttpVersionPreference.Http2PriorKnowledge);

        AssertNotHttp2(result, lines);
    }

    [TestMethod]
    public async Task ExecuteAsync_AnsweredOnThePrefaceAndRefusingTheWrite_ReadsTheAnswerAndFailsWithExit16()
    {
        PriorKnowledgeConnection connection = new() { Answer = BadRequest, IsAnswerSentOnTheFirstWrite = true, RefusesWrites = true };

        (TransferResult result, string[] lines) = await ExecuteAsync(connection, HttpVersionPreference.Http2PriorKnowledge);

        AssertNotHttp2(result, lines);
    }

    [TestMethod]
    [DataRow(false, DisplayName = "closed")]
    [DataRow(true, DisplayName = "reset")]
    public async Task ExecuteAsync_RefusingTheWriteWithNothingSaid_FailsWithExit55(bool isReset)
    {
        PriorKnowledgeConnection connection = new() { IsAnswerSentOnTheFirstWrite = true, RefusesWrites = true, IsResetWhenDrained = isReset };

        (TransferResult result, _) = await ExecuteAsync(connection, HttpVersionPreference.Http2PriorKnowledge);

        Diagnostics.Assert("exit code", CurlExitCode.SendError, result.ExitCode);
        Assert.AreEqual(CurlExitCode.SendError, result.ExitCode);
    }

    [TestMethod]
    public async Task ExecuteAsync_ClosedOnConnectWithNothingSaid_ReadsAgainAfterTheWriteAndFailsWithExit56()
    {
        // The end of the stream comes first; the write to the closed server turns it into a reset.
        PriorKnowledgeConnection connection = new() { IsResetAfterAWrite = true };

        (TransferResult result, _) = await ExecuteAsync(connection, HttpVersionPreference.Http2PriorKnowledge);

        Diagnostics.Assert("exit code", CurlExitCode.RecvError, result.ExitCode);
        Assert.AreEqual(CurlExitCode.RecvError, result.ExitCode);
    }

    [TestMethod]
    public async Task ExecuteAsync_UpgradedThenAnsweredAndRefusingThePreface_FailsWithExit16()
    {
        const string SwitchThenRefuse = "HTTP/1.1 101 Switching Protocols\r\nConnection: Upgrade\r\nUpgrade: h2c\r\n\r\n" + BadRequest;
        PriorKnowledgeConnection connection = new() { Answer = SwitchThenRefuse, IsAnswerSentOnTheFirstWrite = true, RefusesWrites = true, WritesTaken = 1 };

        (TransferResult result, _) = await ExecuteAsync(connection, HttpVersionPreference.Http2);

        Diagnostics.Assert("exit code", CurlExitCode.Http2, result.ExitCode);
        Assert.AreEqual(CurlExitCode.Http2, result.ExitCode);
    }

    [TestMethod]
    public async Task ExecuteAsync_ResetWithNothingSaid_WritesCurlsLinesAndLeavesTheConnectionIntact()
    {
        // Measured, BL-7582: a server that closes on connect, whose closing the write turns into a reset.
        IOException failure = ResetByPeer();
        PriorKnowledgeConnection connection = new() { IsResetAfterAWrite = true, Failure = failure };

        (TransferResult result, string[] lines) = await ExecuteAsync(connection, HttpVersionPreference.Http2PriorKnowledge);

        string reset = CurlSocketErrorText.ReceiveFailure(failure)!;
        Diagnostics.Act("lines", string.Join(" | ", lines));
        Diagnostics.Assert("exit code", CurlExitCode.RecvError, result.ExitCode);
        Assert.AreEqual(CurlExitCode.RecvError, result.ExitCode);
        Assert.AreEqual(reset, result.ErrorMessage);
        CollectionAssert.AreEqual(
            (string[])
            [
                "* " + reset,
                "* " + HttpTransferMessages.Http2SocketReceiveFailed,
                "* " + HttpTransferMessages.SendFailureAfter(reset),
                "* Connection #0 to host h:80 left intact",
            ],
            lines.SkipWhile(line => line != "* " + reset).ToArray(),
            string.Join(" | ", lines));
    }

    [TestMethod]
    [DataRow("", DisplayName = "nothing")]
    [DataRow(Settings, DisplayName = "SETTINGS")]
    [DataRow(Settings + Headers, DisplayName = "HEADERS")]
    [DataRow(Settings + Headers + HalfOfData, DisplayName = "half of DATA")]
    public async Task ExecuteAsync_ResetAfterWhatTheServerSent_WritesCurlsLinesAndKeepsTheErrorNumber(string sent)
    {
        // Measured, BL-7593: curl 8.24.0 writes the same lines however much the server said before the reset.
        IOException failure = ResetByPeer();
        PriorKnowledgeConnection connection = new() { Answer = sent, IsResetWhenDrained = true, Failure = failure };

        (TransferResult result, string[] lines) = await ExecuteAsync(connection, HttpVersionPreference.Http2PriorKnowledge);

        string reset = CurlSocketErrorText.ReceiveFailure(failure)!;
        long errorNumber = ((SocketException)failure.InnerException!).NativeErrorCode;
        Diagnostics.Act("lines", string.Join(" | ", lines));
        Diagnostics.Assert("error number", errorNumber, result.Report!.OsErrno);
        Assert.AreEqual(CurlExitCode.RecvError, result.ExitCode);
        Assert.AreEqual(errorNumber, result.Report!.OsErrno);
        CollectionAssert.AreEqual(
            (string[])
            [
                "* " + reset,
                "* " + HttpTransferMessages.Http2SocketReceiveFailed,
                "* " + HttpTransferMessages.SendFailureAfter(reset),
                "* Connection #0 to host h:80 left intact",
            ],
            lines.SkipWhile(line => line != "* " + reset).ToArray(),
            string.Join(" | ", lines));
    }

    [TestMethod]
    public async Task ExecuteAsync_ResetPartWayThroughData_WritesWhatArrivedThenFailsWithExit56()
    {
        // Measured, BL-7593: curl 8.24.0 writes the five bytes of a ten byte DATA frame before it reports the reset.
        PriorKnowledgeConnection connection = new() { Answer = Settings + Headers + HalfOfData, IsResetWhenDrained = true, Failure = ResetByPeer() };
        MemoryStream output = new();

        (TransferResult result, _) = await ExecuteAsync(connection, HttpVersionPreference.Http2PriorKnowledge, output);

        Diagnostics.Assert("body", "hello", Encoding.ASCII.GetString(output.ToArray()));
        Assert.AreEqual("hello", Encoding.ASCII.GetString(output.ToArray()));
        Assert.AreEqual(CurlExitCode.RecvError, result.ExitCode);
    }

    [TestMethod]
    [DataRow(false, DisplayName = "reset")]
    [DataRow(true, DisplayName = "closed without close_notify")]
    public async Task ExecuteAsync_OverTlsFailedPartWayThroughData_WritesWhatArrivedThenTheReadsFailure(bool isClose)
    {
        // Measured, BL-7595: curl 8.24.0 over https, with half a DATA frame and then a reset or a close without close_notify.
        IOException failure = isClose ? EndWithoutCloseNotify() : ResetByPeer();
        PriorKnowledgeConnection connection = new() { Answer = Settings + Headers + HalfOfData, IsResetWhenDrained = true, Failure = failure, IsSecure = true };
        MemoryStream output = new();

        (TransferResult result, string[] lines) = await ExecuteAsync(connection, HttpVersionPreference.Http2PriorKnowledge, output);

        string message = HttpTransferMessages.ReceiveFailure(failure);
        string[] expected = isClose
            ? ["* " + HttpTransferMessages.Http2SocketReceiveFailed, "* Connection #0 to host h:80 left intact"]
            : ["* " + HttpTransferMessages.Http2SocketReceiveFailed, "* " + HttpTransferMessages.SendFailureAfter(message), "* Connection #0 to host h:80 left intact"];
        string[] actual = lines.SkipWhile(line => line != expected[0]).ToArray();
        Diagnostics.Act("lines", string.Join(" | ", lines));
        Diagnostics.Assert("body", "hello", Encoding.ASCII.GetString(output.ToArray()));
        Assert.AreEqual("hello", Encoding.ASCII.GetString(output.ToArray()));
        Assert.AreEqual(CurlExitCode.RecvError, result.ExitCode);
        Assert.AreEqual(message, result.ErrorMessage);
        CollectionAssert.AreEqual(expected, actual, string.Join(" | ", lines));
    }

    [TestMethod]
    public async Task ExecuteAsync_OverTlsEndedAndRefusingAWrite_WritesTheBackendsLineLast()
    {
        // Measured, BL-7597: curl 8.24.0's OpenSSL build writes SSL_write's line after the failed receive.
        const string Refused = "OpenSSL SSL_write: SSL_ERROR_SYSCALL, errno 0";
        MissingCloseNotifyException failure = new("end") { IsEndWithoutCloseNotify = true, RefusedSendVerboseLines = [Refused] };
        PriorKnowledgeConnection connection = new() { Answer = Settings + Headers, IsResetWhenDrained = true, Failure = failure, IsSecure = true };

        (TransferResult result, string[] lines) = await ExecuteAsync(connection, HttpVersionPreference.Http2PriorKnowledge);

        Diagnostics.Act("lines", string.Join(" | ", lines));
        Assert.AreEqual(CurlExitCode.RecvError, result.ExitCode);
        CollectionAssert.AreEqual(
            (string[])["* " + HttpTransferMessages.Http2SocketReceiveFailed, "* " + Refused, "* Connection #0 to host h:80 left intact"],
            lines.SkipWhile(line => line != "* " + HttpTransferMessages.Http2SocketReceiveFailed).ToArray(),
            string.Join(" | ", lines));
    }

    [TestMethod]
    public async Task ExecuteAsync_OverTlsReset_WritesTheRefusedRecordsHeaderBeforeSendFailureAndSendsNoGoAway()
    {
        // Measured, BL-7604: curl 8.24.0's OpenSSL build shows the header of the record it tries to send before Send failure,
        // and nothing after the transfer's end, where a GOAWAY sent to the dead peer would show its own.
        const string Refused = "OpenSSL SSL_write: Broken pipe";
        TlsMessageEvent header = new() { ProtocolVersion = 0x0304, ContentType = TlsContentType.RecordHeader, Sent = true, Bytes = new byte[] { 23, 3, 3, 0, 30 } };
        TlsReceiveResetException failure = new(ResetByPeer(), ["OpenSSL SSL_read: reset"]) { RefusedSendVerboseLines = [Refused], RefusedSendRecordHeader = header };
        PriorKnowledgeConnection connection = new() { Answer = Settings + Headers, IsResetWhenDrained = true, Failure = failure, IsSecure = true };

        (_, string[] lines) = await ExecuteAsync(connection, HttpVersionPreference.Http2PriorKnowledge);

        Diagnostics.Act("lines", string.Join(" | ", lines));
        CollectionAssert.AreEqual(
            (string[])
            [
                "* OpenSSL SSL_read: reset",
                "* " + HttpTransferMessages.Http2SocketReceiveFailed,
                "} 170303001E",
                "* " + HttpTransferMessages.SendFailureAfter(HttpTransferMessages.ReceiveFailure(failure)),
                "* " + Refused,
                "* Connection #0 to host h:80 left intact",
            ],
            lines.SkipWhile(line => line != "* OpenSSL SSL_read: reset").ToArray(),
            string.Join(" | ", lines));
        Assert.IsFalse(connection.Writes.Any(write => write.Length > 3 && write[3] == 7), "no GOAWAY");
    }

    [TestMethod]
    public async Task ExecuteAsync_OverTlsFailedByAnAlert_IsNotSaidToBeAFailedHttp2Receive()
    {
        PriorKnowledgeConnection connection = new() { Answer = Settings + Headers, IsResetWhenDrained = true, Failure = new MissingCloseNotifyException("alert"), IsSecure = true };

        (TransferResult result, string[] lines) = await ExecuteAsync(connection, HttpVersionPreference.Http2PriorKnowledge);

        Diagnostics.Act("lines", string.Join(" | ", lines));
        Assert.AreEqual(CurlExitCode.RecvError, result.ExitCode);
        CollectionAssert.DoesNotContain(lines, "* " + HttpTransferMessages.Http2SocketReceiveFailed);
    }

    [TestMethod]
    [DataRow("Recv failure: Connection reset by peer", "Send failure: Broken pipe", DisplayName = "off Windows")]
    [DataRow("Recv failure: Connection was reset", "Send failure: Connection was reset", DisplayName = "Windows")]
    public void SendFailureAfter_AResetRead_NamesTheRefusedWrite(string receiveFailure, string expected)
    {
        string actual = HttpTransferMessages.SendFailureAfter(receiveFailure);

        Diagnostics.Assert("line", expected, actual);
        Assert.AreEqual(expected, actual);
    }

    private static MissingCloseNotifyException EndWithoutCloseNotify() =>
        new("schannel: server closed abruptly (missing close_notify)") { IsEndWithoutCloseNotify = true };

    [TestMethod]
    public async Task WriteAsync_ServerSaysNothing_SendsThePrefaceWithTheHeadersInOneWriteWhileTheReadIsPending()
    {
        PriorKnowledgeConnection connection = new() { IsSilent = true };
        Http2Session session = new(connection);
        Http2StreamConnection stream = (Http2StreamConnection)session.CreateStream("http", 0, ignoresBody: false);

        await stream.WriteAsync(Encoding.ASCII.GetBytes(Request), CancellationToken.None);

        Diagnostics.Act("written", string.Join(" | ", connection.Writes.Select(Convert.ToHexString)));
        Diagnostics.Assert("first write holds", "preface and HEADERS 1", Convert.ToHexString(connection.Writes[0]));
        Assert.Contains("010500000001", Convert.ToHexString(connection.Writes[0]), StringComparison.Ordinal);
        CollectionAssert.AreEqual("PRI * HTTP/2.0"u8.ToArray(), connection.Writes[0][..14]);
        Diagnostics.Assert("read pending", true, connection.IsReadPending);
        Assert.IsTrue(connection.IsReadPending);
    }

    [TestMethod]
    public async Task ReadAsync_ServerSaysNothingAndTheTransferIsCancelled_EndsAndTheReadEndsWithTheConnection()
    {
        PriorKnowledgeConnection connection = new() { IsSilent = true };
        Http2Session session = new(connection);
        Http2StreamConnection stream = (Http2StreamConnection)session.CreateStream("http", 0, ignoresBody: false);
        await stream.WriteAsync(Encoding.ASCII.GetBytes(Request), CancellationToken.None);
        using CancellationTokenSource cancellation = new();
        Task<int> read = stream.ReadAsync(new byte[16], cancellation.Token).AsTask();

        await cancellation.CancelAsync();

        await Assert.ThrowsAsync<OperationCanceledException>(() => read);
        await connection.DisposeAsync();
        Diagnostics.Assert("read pending", false, connection.IsReadPending);
        Assert.IsFalse(connection.IsReadPending);
    }

    [TestMethod]
    public async Task ReadAsync_ServerClosesWhileTheReadAheadIsPending_EndsWithAFailure()
    {
        PriorKnowledgeConnection connection = new() { IsSilent = true };
        Http2Session session = new(connection);
        Http2StreamConnection stream = (Http2StreamConnection)session.CreateStream("http", 0, ignoresBody: false);
        await stream.WriteAsync(Encoding.ASCII.GetBytes(Request), CancellationToken.None);
        Task<int> read = stream.ReadAsync(new byte[16], CancellationToken.None).AsTask();

        connection.Close();

        HttpTransferException failure = await Assert.ThrowsExactlyAsync<HttpTransferException>(() => read);
        Diagnostics.Act("exit code", failure.ExitCode);
        Assert.IsFalse(connection.IsReadPending);
    }

    [TestMethod]
    public async Task StartReading_WhileAReadIsPendingOrBytesAreBuffered_ReadsNoMore()
    {
        PriorKnowledgeConnection silent = new() { IsSilent = true };
        ReadAheadConnectionStream pending = new(silent);
        PriorKnowledgeConnection answered = new() { Answer = "ab" };
        ReadAheadConnectionStream buffered = new(answered);

        pending.StartReading();
        pending.StartReading();
        int readsWhilePending = silent.Reads;
        silent.Close();
        bool hasBytesAfterClose = await pending.HasReceivedBytesAsync(CancellationToken.None);
        buffered.StartReading();
        buffered.StartReading();
        bool hasBytes = await buffered.HasReceivedBytesAsync(CancellationToken.None);

        Diagnostics.Assert("reads", "1 and 1", $"{readsWhilePending} and {answered.Reads}");
        Assert.IsFalse(hasBytesAfterClose);
        Assert.IsTrue(hasBytes);
        Assert.AreEqual(1, readsWhilePending);
        Assert.AreEqual(1, answered.Reads);
    }

    [TestMethod]
    public async Task SendHeldWrites_WithNothingHeld_WritesNothing()
    {
        PriorKnowledgeConnection connection = new();
        ReadAheadConnectionStream stream = new(connection);

        stream.HoldWrites();
        stream.SendHeldWrites();
        await stream.LastWrite;

        Diagnostics.Assert("writes", 0, connection.Writes.Count);
        Assert.IsEmpty(connection.Writes);
    }

    private static IOException ResetByPeer() => new("The connection was reset.", new SocketException((int)SocketError.ConnectionReset));

    private void AssertNotHttp2(TransferResult result, string[] lines)
    {
        Diagnostics.Act("lines", string.Join(" | ", lines));
        Diagnostics.Assert("exit code", CurlExitCode.Http2, result.ExitCode);
        Assert.AreEqual(CurlExitCode.Http2, result.ExitCode);
        int refused = Array.IndexOf(lines, "* " + HttpTransferMessages.Http2SettingsExpected);
        Assert.IsGreaterThanOrEqualTo(0, refused, string.Join(" | ", lines));
        Assert.AreEqual("* " + HttpTransferMessages.Http2ShutsDownConnection(Http2ErrorCode.ProtocolError), lines[refused + 1]);
        Assert.AreEqual("* closing connection #0", lines[refused + 2]);
    }

    private static async Task<(TransferResult Result, string[] Lines)> ExecuteAsync(PriorKnowledgeConnection connection, HttpVersionPreference version, MemoryStream? output = null)
    {
        RecordingTransferEvents events = new();
        TransferContext context = new()
        {
            Url = CurlUrl.Parse("http://h/x"),
            Output = output ?? new MemoryStream(),
            Events = events,
            Http = new HttpRequestOptions { Version = version },
            TimeProvider = new FakeTimeProvider(DateTimeOffset.UnixEpoch),
        };

        TransferResult result = await new HttpProtocolHandler(QueueConnector.For(connection), new SilentAuthenticator()).ExecuteAsync(context);
        return (result, [.. events.Events.Select(line => line.TrimEnd('\r', '\n'))]);
    }

    /// <summary>A plain socket to a server that does not speak HTTP/2; it takes no real time.</summary>
    private sealed class PriorKnowledgeConnection : IConnection
    {
        private readonly TaskCompletionSource closed = new();

        private readonly TaskCompletionSource written = new();

        private byte[]? unread;

        private bool isSent;

        public string Answer { get; init; } = string.Empty;

        /// <summary>Gets what a refused write and a reset read throw.</summary>
        public IOException Failure { get; init; } = new("Connection reset.");

        /// <summary>Gets a value indicating whether the answer comes only after the first write, not on connect.</summary>
        public bool IsAnswerSentOnTheFirstWrite { get; init; }

        /// <summary>Gets a value indicating whether a read waits, after the answer, until the connection closes.</summary>
        public bool IsSilent { get; init; }

        public bool IsResetWhenDrained { get; init; }

        /// <summary>Gets a value indicating whether reads end the stream until a write, and are reset after it.</summary>
        public bool IsResetAfterAWrite { get; init; }

        public bool WriteLosesUnreadBytes { get; init; }

        public bool RefusesWrites { get; init; }

        /// <summary>Gets the number of writes taken before <see cref="RefusesWrites" /> applies.</summary>
        public int WritesTaken { get; init; }

        public List<byte[]> Writes { get; } = [];

        public int Reads { get; private set; }

        public bool IsReadPending { get; private set; }

        public bool IsSecure { get; init; }

        public nint? SocketHandle => 1;

        public EndPoint? RemoteEndPoint => null;

        public async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken)
        {
            Reads++;
            if (IsAnswerSentOnTheFirstWrite)
            {
                await written.Task;
            }

            if (!isSent && Answer.Length > 0)
            {
                unread = Encoding.Latin1.GetBytes(Answer);
                isSent = true;
            }

            if (unread is { Length: > 0 })
            {
                // A 101 comes alone when what follows it is read separately; both in one read suits either.
                int count = Math.Min(buffer.Length, unread.Length);
                unread.AsMemory(0, count).CopyTo(buffer);
                unread = unread[count..];
                return count;
            }

            if (IsSilent)
            {
                IsReadPending = true;
                await closed.Task;
                IsReadPending = false;
                return 0;
            }

            return IsResetWhenDrained || (IsResetAfterAWrite && Writes.Count > 0) ? throw Failure : 0;
        }

        public ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken)
        {
            Writes.Add(buffer.ToArray());
            written.TrySetResult();
            if (WriteLosesUnreadBytes && !isSent)
            {
                isSent = true;
                unread = null;
            }

            return RefusesWrites && Writes.Count > WritesTaken ? throw Failure : ValueTask.CompletedTask;
        }

        public ValueTask FlushAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public void Close() => closed.TrySetResult();

        public ValueTask DisposeAsync()
        {
            Close();
            return ValueTask.CompletedTask;
        }
    }
}
