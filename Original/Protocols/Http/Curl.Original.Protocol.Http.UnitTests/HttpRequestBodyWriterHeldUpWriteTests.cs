using System.Net;
using System.Net.Sockets;
using System.Text;
using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Pins <see cref="HttpRequestBodyWriter" /> to curl 8.24.0 for a body sent without waiting for
/// <c>100 Continue</c> whose write the server holds up by not reading: a status of 300 or above, a TLS
/// failure or the connection's end stops the upload, and nothing else does (BL-7361).
/// </summary>
[TestClass]
public sealed class HttpRequestBodyWriterHeldUpWriteTests
{
    private const string Refusal = "HTTP/1.1 413 Too Large\r\nContent-Length: 4\r\n\r\nbig\n";

    private static readonly byte[] Head = "PUT / HTTP/1.1\r\n\r\n"u8.ToArray();

    private static readonly byte[] Content = new byte[200_000];

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    [DataRow(Refusal, DisplayName = "413")]
    [DataRow("HTTP/1.1 302 Found\r\n\r\n", DisplayName = "302")]
    [DataRow("HTTP/1.1 100 Continue\r\n\r\n" + Refusal, DisplayName = "413 after 100 Continue")]
    [DataRow("HTTP/1.1 103 Early Hints\nLink: </a>\n\n" + Refusal, DisplayName = "413 after 103, bare line feeds")]
    [DataRow("", DisplayName = "End of the connection")]
    [DataRow("HTTP/1.1 41", DisplayName = "End inside the status line")]
    [DataRow("HTTP/1.1 100 Continue\r\n\r\n", DisplayName = "End after 100 Continue")]
    [DataRow("HTTP/1.1 100 Continue\r\nA: b", DisplayName = "End inside a 100 Continue")]
    public async Task WriteAsync_AnsweredWhileTheWriteIsHeldUp_StopsTheUploadAndKeepsTheResponse(string response)
    {
        foreach (bool isStream in (bool[])[true, false])
        {
            HeldAfterHeadConnection inner = new(response);
            (HttpRequestBodyWriter writer, HttpEarlyResponseConnection watch) = WriterOn(inner);
            Task written = writer.WriteAsync(BodyOf(isStream), false, CancellationToken.None).AsTask();
            Assert.IsFalse(written.IsCompleted, "The write is held up until the server answers.");

            inner.DeliverResponse();
            await written.WaitAsync(TimeSpan.FromSeconds(30), TestContext.CancellationToken);
            string replayed = await ReadAllAsync(watch);

            Diagnostics.Assert("cut short, sent, response", $"True, {65536 - Head.Length}, {response}", $"{writer.CutShort}, {writer.BytesSent}, {replayed}");
            Assert.IsTrue(writer.CutShort);
            Assert.AreEqual(65536 - Head.Length, writer.BytesSent, "Only the piece that went out with the head was sent.");
            Assert.AreEqual(response, replayed);
        }
    }

    [TestMethod]
    [DataRow("HTTP/1.1 200 OK\r\n\r\n", DisplayName = "200")]
    [DataRow("HTTP/1.1 101 Switching Protocols\r\n\r\n", DisplayName = "101")]
    [DataRow("not a status line\r\n", DisplayName = "Not a status line")]
    public async Task WriteAsync_AnsweredWithNothingThatStopsIt_SendsTheWholeBody(string response)
    {
        HeldAfterHeadConnection inner = new(response);
        (HttpRequestBodyWriter writer, HttpEarlyResponseConnection watch) = WriterOn(inner);
        Task written = writer.WriteAsync(new BytesBody(Content, "a/b"), false, CancellationToken.None).AsTask();

        inner.DeliverResponse();
        Assert.IsFalse(written.IsCompleted, "The response does not end the upload.");
        inner.FinishWrites();
        await written.WaitAsync(TimeSpan.FromSeconds(30), TestContext.CancellationToken);
        string replayed = await ReadAllAsync(watch);

        Diagnostics.Assert("cut short, sent, response", $"False, {Content.Length}, {response}", $"{writer.CutShort}, {writer.BytesSent}, {replayed}");
        Assert.IsFalse(writer.CutShort);
        Assert.AreEqual(Content.Length, writer.BytesSent);
        Assert.AreEqual(response, replayed);
    }

    [TestMethod]
    public async Task WriteAsync_HeldUpAndTlsFails_StopsTheUploadAndTheResponseReadReportsIt()
    {
        MissingCloseNotifyException alert = new("tlsv1 alert internal error");
        HeldAfterHeadConnection inner = new(string.Empty) { ReadFailure = alert };
        (HttpRequestBodyWriter writer, HttpEarlyResponseConnection watch) = WriterOn(inner);
        Task written = writer.WriteAsync(new BytesBody(Content, "a/b"), false, CancellationToken.None).AsTask();

        inner.DeliverResponse();
        await written.WaitAsync(TimeSpan.FromSeconds(30), TestContext.CancellationToken);

        Assert.IsTrue(writer.CutShort);
        MissingCloseNotifyException thrown = await Assert.ThrowsExactlyAsync<MissingCloseNotifyException>(async () => await watch.ReadAsync(new byte[1], CancellationToken.None));
        Diagnostics.Assert("read failure", alert.Message, thrown.Message);
        Assert.AreSame(alert, thrown);
    }

    [TestMethod]
    [DataRow(false, false, DisplayName = "The read fails first, off Windows")]
    [DataRow(true, false, DisplayName = "The write fails first, off Windows")]
    [DataRow(false, true, DisplayName = "The read fails first, on Windows")]
    [DataRow(true, true, DisplayName = "The write fails first, on Windows")]
    public async Task WriteAsync_HeldUpAndReset_StopsTheUploadAndTheResponseReadTellsOfIt(bool writeFailsFirst, bool isWindows)
    {
        // Measured with curl 8.24.0: exit 52 off Windows, as at the connection's end, and exit 56 on Windows (BL-7363).
        IOException reset = Reset();
        HeldAfterHeadConnection inner = new(string.Empty) { ReadFailure = reset };
        (HttpRequestBodyWriter writer, HttpEarlyResponseConnection watch) = WriterOn(inner, isWindows: isWindows);
        Task written = writer.WriteAsync(new BytesBody(Content, "a/b"), false, CancellationToken.None).AsTask();

        if (writeFailsFirst)
        {
            inner.FailWrites(Reset());
        }

        inner.DeliverResponse();
        await written.WaitAsync(TimeSpan.FromSeconds(30), TestContext.CancellationToken);

        Diagnostics.Assert("cut short", true, writer.CutShort);
        Assert.IsTrue(writer.CutShort);
        if (isWindows)
        {
            Assert.AreSame(reset, await Assert.ThrowsExactlyAsync<IOException>(async () => await watch.ReadAsync(new byte[1], CancellationToken.None)));
        }
        else
        {
            inner.EndReads();
            Assert.AreEqual(0, await watch.ReadAsync(new byte[1], CancellationToken.None));
        }
    }

    [TestMethod]
    [DataRow(false, false, false, DisplayName = "At once, off Windows")]
    [DataRow(false, true, false, DisplayName = "At once, on Windows")]
    [DataRow(false, false, true, DisplayName = "At once over TLS, off Windows")]
    [DataRow(false, true, true, DisplayName = "At once over TLS, on Windows")]
    [DataRow(true, false, true, DisplayName = "Held up over TLS, off Windows")]
    [DataRow(true, true, true, DisplayName = "Held up over TLS, on Windows")]
    public async Task WriteAsync_ResetUnanswered_StopsTheUploadAndTheResponseReadTellsOfIt(bool isHeldUp, bool isWindows, bool isSecure)
    {
        // Measured with curl 8.24.0: exit 56 over TLS off Windows and for a plain connection on Windows, 52 for a plain connection
        // off Windows (BL-7384 Notes), and exit 55 over TLS from the Schannel build (BL-7643 Notes).
        IOException reset = Reset();
        HeldAfterHeadConnection inner = new(string.Empty) { ReadFailure = reset, IsSecure = isSecure };
        (HttpRequestBodyWriter writer, HttpEarlyResponseConnection watch) = WriterOn(inner, isWindows: isWindows);
        if (!isHeldUp)
        {
            inner.FailWrites(Reset());
        }

        Task written = writer.WriteAsync(new BytesBody(Content, "a/b"), false, CancellationToken.None).AsTask();
        inner.DeliverResponse();
        if (isWindows && isSecure)
        {
            HttpTransferException failure = await Assert.ThrowsExactlyAsync<HttpTransferException>(async () => await written.WaitAsync(TimeSpan.FromSeconds(30), TestContext.CancellationToken));
            Diagnostics.Assert("exit code", CurlExitCode.SendError, failure.ExitCode);
            Assert.AreEqual(CurlExitCode.SendError, failure.ExitCode);
            Assert.AreEqual("Send failure: Connection was reset", failure.Message);
            return;
        }

        await written.WaitAsync(TimeSpan.FromSeconds(30), TestContext.CancellationToken);

        Diagnostics.Assert("cut short", true, writer.CutShort);
        Assert.IsTrue(writer.CutShort);
        if (isWindows || isSecure)
        {
            Assert.AreSame(reset, await Assert.ThrowsExactlyAsync<IOException>(async () => await watch.ReadAsync(new byte[1], CancellationToken.None)));
        }
        else
        {
            inner.EndReads();
            Assert.AreEqual(0, await watch.ReadAsync(new byte[1], CancellationToken.None));
        }
    }

    [TestMethod]
    public async Task SendUnlessStoppedAsync_ResetMetOverTlsOnWindowsBeforeThePieceCame_FailsTheSend()
    {
        HeldAfterHeadConnection inner = new(string.Empty) { ReadFailure = Reset(), IsSecure = true };
        HttpEarlyResponseConnection watch = new(inner) { IsWindows = true };
        inner.DeliverResponse();
        await Assert.ThrowsExactlyAsync<IOException>(async () => await watch.ReadStatusCodeAsync(CancellationToken.None));

        HttpTransferException failure = await Assert.ThrowsExactlyAsync<HttpTransferException>(
            async () => await watch.SendUnlessStoppedAsync(Content, keepsSendingOnError: false, CancellationToken.None));

        Diagnostics.Assert("exit code", CurlExitCode.SendError, failure.ExitCode);
        Assert.AreEqual(CurlExitCode.SendError, failure.ExitCode);
    }

    [TestMethod]
    public async Task SendUnlessStoppedAsync_ResetWordedAsTheReadByTlsOnWindows_FailsTheSendWithTheSocketError()
    {
        MissingCloseNotifyException aborted = new("Recv failure: Connection was aborted") { ReadFailure = Reset() };
        PushedBytesConnection pushed = new() { IsSecure = true };
        HttpEarlyResponseConnection watch = new(pushed) { IsWindows = true };
        pushed.Fail(aborted);
        await Assert.ThrowsExactlyAsync<MissingCloseNotifyException>(async () => await watch.ReadStatusCodeAsync(CancellationToken.None));

        HttpTransferException failure = await Assert.ThrowsExactlyAsync<HttpTransferException>(
            async () => await watch.SendUnlessStoppedAsync(Content, keepsSendingOnError: false, CancellationToken.None));

        Diagnostics.Assert("message", "Send failure: Connection was reset", failure.Message);
        Assert.AreEqual(CurlExitCode.SendError, failure.ExitCode);
        Assert.AreEqual("Send failure: Connection was reset", failure.Message);
    }

    [TestMethod]
    [DataRow("HTTP/1.1 41", "socket error", DisplayName = "Part of a response had arrived")]
    [DataRow("", "no socket error", DisplayName = "The read failed with no socket error")]
    [DataRow("", "worded, no socket error", DisplayName = "The TLS connection worded an end with no failed read")]
    [DataRow("", "close", DisplayName = "The connection ended without a failure")]
    public async Task SendUnlessStoppedAsync_ReadEndedOverTlsOnWindowsOtherwise_LeavesItToTheResponseReader(string received, string end)
    {
        PushedBytesConnection pushed = new() { IsSecure = true };
        HttpEarlyResponseConnection watch = new(pushed) { IsWindows = true };
        if (received.Length > 0)
        {
            pushed.Push(Encoding.Latin1.GetBytes(received));
        }

        if (end == "close")
        {
            pushed.Close();
        }
        else
        {
            pushed.Fail(end switch
            {
                "socket error" => Reset(),
                "no socket error" => new IOException("Bad record."),
                _ => new MissingCloseNotifyException("schannel: server closed abruptly (missing close_notify)"),
            });
        }

        await Task.WhenAny(watch.ReadStatusCodeAsync(CancellationToken.None));

        bool isSent = await watch.SendUnlessStoppedAsync(Content, keepsSendingOnError: false, CancellationToken.None);

        Diagnostics.Assert("sent", false, isSent);
        Assert.IsFalse(isSent);
    }

    [TestMethod]
    public async Task WriteAsync_HeldUpWriteFailsBeforeA200IsRead_FailsWithTheResponseLeftToRead()
    {
        const string Accepted = "HTTP/1.1 200 OK\r\n\r\n";
        HeldAfterHeadConnection inner = new(Accepted);
        (HttpRequestBodyWriter writer, HttpEarlyResponseConnection watch) = WriterOn(inner);
        Task written = writer.WriteAsync(new BytesBody(Content, "a/b"), false, CancellationToken.None).AsTask();

        inner.FailWrites(Reset());
        inner.DeliverResponse();

        HttpTransferException failure = await Assert.ThrowsExactlyAsync<HttpTransferException>(async () => await written.WaitAsync(TimeSpan.FromSeconds(30), TestContext.CancellationToken));
        Diagnostics.Assert("exit code, response to be read", $"{CurlExitCode.SendError}, True", $"{failure.ExitCode}, {watch.Turns.HandedOver.IsCompleted}");
        Assert.AreEqual(CurlExitCode.SendError, failure.ExitCode);
        Assert.IsTrue(watch.Turns.HandedOver.IsCompleted);
        byte[] buffer = new byte[100];
        Assert.AreEqual(Accepted, Encoding.Latin1.GetString(buffer, 0, await watch.ReadAsync(buffer, CancellationToken.None)));
    }

    [TestMethod]
    [DataRow(false, DisplayName = "The write was held up first")]
    [DataRow(true, DisplayName = "The write fails at once")]
    public async Task WriteAsync_ServerRefusesAndResets_StopsTheUploadInsteadOfFailing(bool failsAtOnce)
    {
        HeldAfterHeadConnection inner = new(Refusal);
        (HttpRequestBodyWriter writer, HttpEarlyResponseConnection watch) = WriterOn(inner);
        if (failsAtOnce)
        {
            inner.FailWrites(Reset());
            inner.DeliverResponse();
        }

        Task written = writer.WriteAsync(new BytesBody(Content, "a/b"), false, CancellationToken.None).AsTask();
        if (!failsAtOnce)
        {
            inner.FailWrites(Reset());
            inner.DeliverResponse();
        }

        await written.WaitAsync(TimeSpan.FromSeconds(30), TestContext.CancellationToken);
        string replayed = await ReadAllAsync(watch);

        Diagnostics.Assert("cut short, response", $"True, {Refusal}", $"{writer.CutShort}, {replayed}");
        Assert.IsTrue(writer.CutShort);
        Assert.AreEqual(Refusal, replayed);
    }

    [TestMethod]
    [DataRow(Refusal, DisplayName = "A final response follows")]
    [DataRow("HTTP/1.1 102 Processing\r\n\r\n", DisplayName = "Another interim reply follows")]
    [DataRow("HTTP/1.1 102 Processing\r\nA: b", DisplayName = "Part of an interim reply follows")]
    public async Task ReadAsync_InterimReplyArrivedWhileTheWriteWasHeldUp_IsGivenBeforeTheNextResponseArrives(string next)
    {
        const string Interim = "HTTP/1.1 100 Continue\r\n\r\n";
        TwoPartConnection inner = new(Interim, next);
        (HttpRequestBodyWriter writer, HttpEarlyResponseConnection watch) = WriterOn(inner);
        Task written = writer.WriteAsync(new BytesBody(Content, "a/b"), false, CancellationToken.None).AsTask();
        inner.FinishWrites();
        await written.WaitAsync(TimeSpan.FromSeconds(30), TestContext.CancellationToken);
        byte[] buffer = new byte[100];

        int length = await watch.ReadAsync(buffer, CancellationToken.None).AsTask().WaitAsync(TimeSpan.FromSeconds(30), TestContext.CancellationToken);
        Task<string> rest = ReadAllAsync(watch);
        Assert.IsFalse(rest.IsCompleted, "The next response has not arrived.");
        inner.DeliverSecondPart();

        string first = Encoding.Latin1.GetString(buffer, 0, length);
        Diagnostics.Assert("first read", Interim, first);
        Assert.AreEqual(Interim, first);
        Assert.AreEqual(next, await rest.WaitAsync(TimeSpan.FromSeconds(30), TestContext.CancellationToken));
    }

    [TestMethod]
    public async Task WriteAsync_KeepsSendingOnError_SendsTheWholeBodyPastA413()
    {
        HeldAfterHeadConnection inner = new(Refusal);
        (HttpRequestBodyWriter writer, _) = WriterOn(inner, keepsSendingOnError: true);
        Task written = writer.WriteAsync(new BytesBody(Content, "a/b"), false, CancellationToken.None).AsTask();

        inner.DeliverResponse();
        Assert.IsFalse(written.IsCompleted, "The error does not end the upload.");
        inner.FinishWrites();
        await written.WaitAsync(TimeSpan.FromSeconds(30), TestContext.CancellationToken);

        Diagnostics.Assert("cut short, sent", $"False, {Content.Length}", $"{writer.CutShort}, {writer.BytesSent}");
        Assert.IsFalse(writer.CutShort);
        Assert.AreEqual(Content.Length, writer.BytesSent);
    }

    [TestMethod]
    public async Task WriteAsync_ChunkedStreamHeldUpAndRefused_CountsOnlyWhatWentOutAndKeepsTheRest()
    {
        // -T -: each piece waits for the next read, so the second one is held up as the third is read.
        HeldAfterHeadConnection inner = new(Refusal);
        (HttpRequestBodyWriter writer, _) = WriterOn(inner);
        byte[] numbered = [.. Enumerable.Range(0, 200_000).Select(i => (byte)(i % 251))];
        StreamBody body = new(new UnseekableStream(numbered), null, "a/b");
        Task written = writer.WriteAsync(body, true, CancellationToken.None).AsTask();
        Assert.IsFalse(written.IsCompleted, "The second piece is held up.");

        inner.DeliverResponse();
        await written.WaitAsync(TimeSpan.FromSeconds(30), TestContext.CancellationToken);
        MemoryStream left = new();
        await ((StreamBody)writer.Rewound(body)).Content.CopyToAsync(left, TestContext.CancellationToken);

        int firstPiece = HttpRequestBodyWriter.UploadBufferSize - Head.Length - HttpRequestBodyWriter.ChunkFramingReserve;
        Diagnostics.Assert("written, left", $"{firstPiece}, {numbered.Length - firstPiece}", $"{writer.BytesWritten}, {left.Length}");
        Assert.IsTrue(writer.CutShort);
        Assert.AreEqual(firstPiece, writer.BytesWritten);
        CollectionAssert.AreEqual(numbered[firstPiece..], left.ToArray());
    }

    [TestMethod]
    public async Task WriteAsync_ChunkedStreamsLastPieceHeldUpAndRefused_LeavesItUnsent()
    {
        HeldAfterHeadConnection inner = new(Refusal);
        (HttpRequestBodyWriter writer, _) = WriterOn(inner);
        int firstPiece = HttpRequestBodyWriter.UploadBufferSize - Head.Length - HttpRequestBodyWriter.ChunkFramingReserve;
        StreamBody body = new(new UnseekableStream(new byte[firstPiece + 10]), null, "a/b");
        Task written = writer.WriteAsync(body, true, CancellationToken.None).AsTask();

        inner.DeliverResponse();
        await written.WaitAsync(TimeSpan.FromSeconds(30), TestContext.CancellationToken);

        Diagnostics.Assert("cut short, written", $"True, {firstPiece}", $"{writer.CutShort}, {writer.BytesWritten}");
        Assert.IsTrue(writer.CutShort);
        Assert.AreEqual(firstPiece, writer.BytesWritten);
    }

    [TestMethod]
    public async Task WriteAsync_CancelledWhileHeldUp_IsCancelledAndNotCutShort()
    {
        HeldAfterHeadConnection inner = new(Refusal);
        (HttpRequestBodyWriter writer, _) = WriterOn(inner);
        using CancellationTokenSource timeout = new();
        Task written = writer.WriteAsync(new BytesBody(Content, "a/b"), false, timeout.Token).AsTask();

        await timeout.CancelAsync();

        await Assert.ThrowsAsync<OperationCanceledException>(async () => await written.WaitAsync(TimeSpan.FromSeconds(30), TestContext.CancellationToken));
        Diagnostics.Assert("cut short", false, writer.CutShort);
        Assert.IsFalse(writer.CutShort);
    }

    [TestMethod]
    public async Task WriteAsync_BodySourceGivesItsBytesBeforeTheServerAnswers_SendsTheWholeBody()
    {
        HeldAfterHeadConnection inner = new(Refusal);
        inner.FinishWrites();
        (HttpRequestBodyWriter writer, _) = WriterOn(inner);
        WaitingStream source = new(Content);

        Task written = writer.WriteAsync(new StreamBody(source, Content.Length, "a/b"), false, CancellationToken.None).AsTask();
        Assert.IsFalse(written.IsCompleted, "The source has given nothing yet.");
        source.GiveBytes();
        await written.WaitAsync(TimeSpan.FromSeconds(30), TestContext.CancellationToken);

        Diagnostics.Assert("cut short, sent", $"False, {Content.Length}", $"{writer.CutShort}, {writer.BytesSent}");
        Assert.IsFalse(writer.CutShort);
        Assert.AreEqual(Content.Length, writer.BytesSent);
    }

    private static HttpRequestBody BodyOf(bool isStream) =>
        isStream ? new StreamBody(new MemoryStream(Content), Content.Length, "a/b") : new BytesBody(Content, "a/b");

    private static (HttpRequestBodyWriter Writer, HttpEarlyResponseConnection Watch) WriterOn(IConnection inner, bool keepsSendingOnError = false, bool isWindows = false)
    {
        HttpEarlyResponseConnection watch = new(inner) { IsWindows = isWindows };
        HttpRequestBodyWriter writer = new(inner) { HeldHead = Head, SharedHeadLength = Head.Length, EarlyResponseRead = watch, KeepsSendingOnError = keepsSendingOnError };
        return (writer, watch);
    }

    private static async Task<string> ReadAllAsync(IConnection connection)
    {
        byte[] buffer = new byte[7];
        StringBuilder read = new();
        int length;
        while ((length = await connection.ReadAsync(buffer, CancellationToken.None)) > 0)
        {
            read.Append(Encoding.Latin1.GetString(buffer, 0, length));
        }

        return read.ToString();
    }

    private static IOException Reset() => new("Reset.", new SocketException((int)SocketError.ConnectionReset));

    /// <summary>
    /// A connection that takes its first write at once and holds up the others, gives the first part of the response at once
    /// and the second when the test says so. It fails a read made while another is under way.
    /// </summary>
    private sealed class TwoPartConnection(string firstPart, string secondPart) : IConnection
    {
        private readonly TaskCompletionSource secondDelivered = new();

        private readonly TaskCompletionSource writesFinished = new();

        private int reads;

        private int writes;

        private int readsUnderWay;

        public bool IsSecure => false;

        public EndPoint? RemoteEndPoint => null;

        public void DeliverSecondPart() => secondDelivered.SetResult();

        public void FinishWrites() => writesFinished.SetResult();

        public async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken)
        {
            Assert.AreEqual(1, Interlocked.Increment(ref readsUnderWay), "One read of the connection at a time.");
            string part = Interlocked.Increment(ref reads) switch { 1 => firstPart, 2 => secondPart, _ => string.Empty };
            if (part == secondPart)
            {
                await secondDelivered.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
            }

            Interlocked.Decrement(ref readsUnderWay);
            return Encoding.Latin1.GetBytes(part, buffer.Span);
        }

        public async ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken)
        {
            if (Interlocked.Increment(ref writes) > 1)
            {
                await writesFinished.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
            }
        }

        public ValueTask FlushAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    /// <summary>A body stream whose reads wait until the test has it give its bytes.</summary>
    private sealed class WaitingStream(byte[] content) : MemoryStream(content)
    {
        private readonly TaskCompletionSource given = new();

        public void GiveBytes() => given.SetResult();

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            await given.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
            return Read(buffer.Span);
        }
    }

    /// <summary>A body stream that cannot seek, as a pipe cannot.</summary>
    private sealed class UnseekableStream(byte[] content) : MemoryStream(content)
    {
        public override bool CanSeek => false;
    }

    /// <summary>
    /// A <see cref="HeldWriteConnection" /> whose first write, the head with the first piece, goes out at once, as one that
    /// fits the socket's buffer does, and whose later writes can be made to fail.
    /// </summary>
    private sealed class HeldAfterHeadConnection(string response) : IConnection
    {
        private readonly TaskCompletionSource writesFailed = new();

        private readonly HeldWriteConnection held = new(Encoding.Latin1.GetBytes(response));

        private bool headWritten;

        public Exception? ReadFailure { get; set; }

        public bool IsSecure { get; init; }

        public EndPoint? RemoteEndPoint => null;

        public void DeliverResponse() => held.DeliverResponse();

        public void FinishWrites() => held.FinishWrites();

        public void FailWrites(IOException failure) => writesFailed.SetException(failure);

        public void EndReads() => ReadFailure = null;

        public async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken)
        {
            int read = await held.ReadAsync(buffer, cancellationToken).ConfigureAwait(false);
            return ReadFailure is null ? read : throw ReadFailure;
        }

        public async ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken)
        {
            if (!headWritten)
            {
                headWritten = true;
                return;
            }

            Task write = held.WriteAsync(buffer, cancellationToken).AsTask();
            await (await Task.WhenAny(writesFailed.Task, write).ConfigureAwait(false)).ConfigureAwait(false);
        }

        public ValueTask FlushAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
