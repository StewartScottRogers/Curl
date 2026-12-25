using System.Net;
using System.Net.Sockets;
using System.Text;
using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Pins <see cref="HttpProtocolHandler" /> to curl 8.24.0 for an HTTP/1.1 upload the server holds up by not reading
/// while it answers or closes: the response is read and delivered while the body waits, also after a
/// <c>100 Continue</c> (measured, BL-7363 Notes).
/// </summary>
[TestClass]
public sealed class HttpUploadDuringResponseTests
{
    private const string Interim = "HTTP/1.1 100 Continue\r\n\r\n";

    private const string Closing200 = "HTTP/1.1 200 OK\r\nConnection: close\r\nContent-Length: 4\r\n\r\nfin\n";

    private const string Open200 = "HTTP/1.1 200 OK\r\nContent-Length: 4\r\n\r\nfin\n";

    private const string Refusal = "HTTP/1.1 413 Too Large\r\nContent-Length: 4\r\n\r\nbig\n";

    private const string StopSending = "we are done reading and this is set to close, stop send";

    private static readonly byte[] Content = new byte[1_500_000];

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    [DataRow(true, Refusal, CurlExitCode.Ok, "big\n", DisplayName = "413 after 100 Continue")]
    [DataRow(true, Closing200, CurlExitCode.Ok, "fin\n", DisplayName = "Closing 200 after 100 Continue")]
    [DataRow(true, "", CurlExitCode.GotNothing, "", DisplayName = "Close after 100 Continue")]
    [DataRow(false, Closing200, CurlExitCode.Ok, "fin\n", DisplayName = "Closing 200 without Expect")]
    [DataRow(false, "HTTP/1.1 200 OK\r\n\r\nfin\n", CurlExitCode.Ok, "fin\n", DisplayName = "200 whose body the close ends")]
    [DataRow(false, "not a status line\r\n", CurlExitCode.UnsupportedProtocol, "", DisplayName = "No status line")]
    public async Task ExecuteAsync_AnsweredWhileTheUploadIsHeldUp_EndsAsCurlDoes(bool expects, string answer, CurlExitCode exitCode, string body)
    {
        foreach (int chunkSize in (int[])[1, 65536])
        {
            HeldUploadConnection connection = new(chunkSize, expects ? [Interim, answer] : [answer]);
            MemoryStream output = new();
            Task<TransferResult> transfer = await StartHeldUpAsync(connection, Context(expects, output, new RecordingTransferEvents()));

            connection.DeliverAnswer();
            TransferResult result = await FinishedAsync(transfer);

            Diagnostics.Assert($"exit code, body at chunk size {chunkSize}", $"{exitCode}, {body}", $"{result.ExitCode}, {Encoding.Latin1.GetString(output.ToArray())}");
            Assert.AreEqual(exitCode, result.ExitCode);
            Assert.AreEqual(body, Encoding.Latin1.GetString(output.ToArray()));
            Assert.IsFalse(connection.HasWriteUnderWay, "The upload has ended with the transfer.");
        }
    }

    [TestMethod]
    [OSCondition(OperatingSystems.Windows)]
    [DataRow(true)]
    [DataRow(false)]
    public Task ExecuteAsync_ResetUnansweredWhileTheUploadIsHeldUpOnWindows_FailsToReceive(bool expects) =>
        AssertResetUnansweredEndsWithAsync(expects, CurlExitCode.RecvError, "Recv failure: Connection was reset");

    [TestMethod]
    [OSCondition(ConditionMode.Exclude, OperatingSystems.Windows)]
    [DataRow(true)]
    [DataRow(false)]
    public Task ExecuteAsync_ResetUnansweredWhileTheUploadIsHeldUpOffWindows_IsAnEmptyReply(bool expects) =>
        AssertResetUnansweredEndsWithAsync(expects, CurlExitCode.GotNothing, "Empty reply from server");

    [TestMethod]
    public async Task ExecuteAsync_BodySourceWaitsAfterA200DuringTheUpload_DeliversTheResponseMeanwhile()
    {
        HeldUploadConnection connection = new(65536, [Open200]);
        MemoryStream output = new();
        PausingStream source = new(Content);
        TransferContext context = Context(false, output, new RecordingTransferEvents(), body: new StreamBody(source, Content.Length, "a/b"));
        Task<TransferResult> transfer = await StartHeldUpAsync(connection, context);

        connection.DeliverAnswer();
        await connection.EveryPartRead.WaitAsync(TimeSpan.FromSeconds(30), TestContext.CancellationToken);
        connection.FinishWrites();
        await source.Paused.WaitAsync(TimeSpan.FromSeconds(30), TestContext.CancellationToken);
        Assert.IsFalse(transfer.IsCompleted, "The rest of the body is still to come.");
        source.Resume();
        TransferResult result = await FinishedAsync(transfer);

        Diagnostics.Assert("exit code, sent", $"Ok, {Content.Length}", $"{result.ExitCode}, {result.Report!.UploadSize}");
        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(Content.Length, result.Report.UploadSize);
        Assert.AreEqual("fin\n", Encoding.Latin1.GetString(output.ToArray()));
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task ExecuteAsync_Closing200WhileTheUploadIsHeldUp_ReportsTheUploadGivenUp(bool expects)
    {
        HeldUploadConnection connection = new(65536, expects ? [Interim, Closing200] : [Closing200]);
        RecordingTransferEvents events = new();
        Task<TransferResult> transfer = await StartHeldUpAsync(connection, Context(expects, new MemoryStream(), events));

        connection.DeliverAnswer();
        TransferResult result = await FinishedAsync(transfer);

        string abort = $"abort upload after having sent {result.Report!.UploadSize} bytes";
        Diagnostics.Assert("info lines", $"{StopSending} | {abort}", string.Join(" | ", events.Info));
        int stop = events.Info.IndexOf(StopSending);
        Assert.IsGreaterThanOrEqualTo(0, stop);
        Assert.AreEqual(abort, events.Info[stop + 1]);
        Assert.IsLessThan(Content.Length, result.Report.UploadSize);
        Assert.IsGreaterThan(0, result.Report.UploadSize);
        Assert.IsFalse(events.Info.Any(line => line.StartsWith("upload completely", StringComparison.Ordinal)));
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task ExecuteAsync_Open200WhileTheUploadIsHeldUp_DeliversItAndThenSendsTheWholeBody(bool expects)
    {
        HeldUploadConnection connection = new(65536, expects ? [Interim, Open200] : [Open200]);
        MemoryStream output = new();
        RecordingTransferEvents events = new();
        Task<TransferResult> transfer = await StartHeldUpAsync(connection, Context(expects, output, events));

        connection.DeliverAnswer();
        await connection.EveryPartRead.WaitAsync(TimeSpan.FromSeconds(30), TestContext.CancellationToken);
        Assert.IsFalse(transfer.IsCompleted, "The body is still to be sent.");
        connection.FinishWrites();
        TransferResult result = await FinishedAsync(transfer);

        Diagnostics.Assert("exit code, sent", $"Ok, {Content.Length}", $"{result.ExitCode}, {result.Report!.UploadSize}");
        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual("fin\n", Encoding.Latin1.GetString(output.ToArray()));
        Assert.AreEqual(Content.Length, result.Report.UploadSize);
        Assert.HasCount(1, events.Info.Where(line => line == $"upload completely sent off: {Content.Length} bytes").ToArray());
    }

    [TestMethod]
    [DataRow(Open200, CurlExitCode.SendError)]
    [DataRow(Closing200, CurlExitCode.Ok)]
    public async Task ExecuteAsync_ResetAfterA200WhileTheUploadIsHeldUp_FailsOnlyWhenTheConnectionStaysOpen(string answer, CurlExitCode exitCode)
    {
        HeldUploadConnection connection = new(65536, [answer]);
        MemoryStream output = new();
        Task<TransferResult> transfer = await StartHeldUpAsync(connection, Context(false, output, new RecordingTransferEvents()));

        connection.DeliverAnswer();
        await connection.EveryPartRead.WaitAsync(TimeSpan.FromSeconds(30), TestContext.CancellationToken);
        connection.FailWrites();
        TransferResult result = await FinishedAsync(transfer);

        Diagnostics.Assert("exit code", exitCode, result.ExitCode);
        Assert.AreEqual(exitCode, result.ExitCode);
        Assert.AreEqual("fin\n", Encoding.Latin1.GetString(output.ToArray()));
    }

    [TestMethod]
    public async Task ExecuteAsync_CancelledWhileTheRestOfTheBodyIsHeldUpAfterA200_EndsTheUploadToo()
    {
        HeldUploadConnection connection = new(65536, [Open200]);
        using CancellationTokenSource cancellation = new();
        Task<TransferResult> transfer = await StartHeldUpAsync(connection, Context(false, new MemoryStream(), new RecordingTransferEvents(), cancellation.Token));
        connection.DeliverAnswer();
        await connection.EveryPartRead.WaitAsync(TimeSpan.FromSeconds(30), TestContext.CancellationToken);

        await cancellation.CancelAsync();

        await Assert.ThrowsAsync<OperationCanceledException>(() => FinishedAsync(transfer));
        Diagnostics.Assert("write under way", false, connection.HasWriteUnderWay);
        Assert.IsFalse(connection.HasWriteUnderWay);
    }

    private async Task AssertResetUnansweredEndsWithAsync(bool expects, CurlExitCode exitCode, string message)
    {
        HeldUploadConnection connection = new(65536, expects ? [Interim, ""] : [""]) { ReadsEndInReset = true };
        Task<TransferResult> transfer = await StartHeldUpAsync(connection, Context(expects, new MemoryStream(), new RecordingTransferEvents()));

        connection.FailWrites();
        connection.DeliverAnswer();
        TransferResult result = await FinishedAsync(transfer);

        Diagnostics.Assert("exit code, message", $"{exitCode}, {message}", $"{result.ExitCode}, {result.ErrorMessage}");
        Assert.AreEqual(exitCode, result.ExitCode);
        Assert.AreEqual(message, result.ErrorMessage);
    }

    /// <summary>Starts a transfer and gives it once the server holds up its upload.</summary>
    private async Task<Task<TransferResult>> StartHeldUpAsync(HeldUploadConnection connection, TransferContext context)
    {
        Task<TransferResult> transfer = new HttpProtocolHandler(QueueConnector.For(connection), new SilentAuthenticator()).ExecuteAsync(context).AsTask();
        await connection.WriteHeldUp.WaitAsync(TimeSpan.FromSeconds(30), TestContext.CancellationToken);
        return transfer;
    }

    private Task<TransferResult> FinishedAsync(Task<TransferResult> transfer) =>
        transfer.WaitAsync(TimeSpan.FromSeconds(30), TestContext.CancellationToken);

    private static TransferContext Context(bool expects, Stream output, ITransferEvents events, CancellationToken cancellationToken = default, HttpRequestBody? body = null) => new()
    {
        Url = CurlUrl.Parse("http://127.0.0.1:18260/p"),
        Output = output,
        Events = events,
        CancellationToken = cancellationToken,
        Http = new HttpRequestOptions { Body = body ?? new BytesBody(Content, "a/b"), Headers = expects ? [] : ["Expect:"] },
        TimeProvider = new FakeTimeProvider(DateTimeOffset.UnixEpoch),
    };

    /// <summary>
    /// A server that takes the head and the body's first pieces, stops reading, and gives the first part of its answer at
    /// once when there are two, and the last when the test says so; then it closes. A read made while another is under way fails.
    /// </summary>
    private sealed class HeldUploadConnection(int chunkSize, string[] parts) : IConnection
    {
        private const int TakenBytes = 200_000;

        private readonly TaskCompletionSource answerDelivered = new(TaskCreationOptions.RunContinuationsAsynchronously);

        private readonly TaskCompletionSource writesEnd = new(TaskCreationOptions.RunContinuationsAsynchronously);

        private readonly TaskCompletionSource everyPartRead = new(TaskCreationOptions.RunContinuationsAsynchronously);

        private readonly TaskCompletionSource writeHeldUp = new(TaskCreationOptions.RunContinuationsAsynchronously);

        private int part;

        private int offset;

        private int readsUnderWay;

        private int writesUnderWay;

        private long written;

        public bool IsSecure => false;

        public EndPoint? RemoteEndPoint => null;

        /// <summary>Gets a value indicating whether the first read past the parts meets a reset, as the socket reports it once.</summary>
        public bool ReadsEndInReset { get; init; }

        public Task EveryPartRead => everyPartRead.Task;

        public Task WriteHeldUp => writeHeldUp.Task;

        public bool HasWriteUnderWay => Volatile.Read(ref writesUnderWay) > 0;

        public void DeliverAnswer() => answerDelivered.SetResult();

        public void FinishWrites() => writesEnd.SetResult();

        public void FailWrites() => writesEnd.SetException(Reset());

        public async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken)
        {
            Assert.AreEqual(1, Interlocked.Increment(ref readsUnderWay), "One read of the connection at a time.");
            try
            {
                if (part >= parts.Length - 1)
                {
                    await answerDelivered.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
                }

                if (part == parts.Length)
                {
                    return 0;
                }

                if (ReadsEndInReset && parts[part].Length == 0)
                {
                    part++;
                    throw Reset();
                }

                int length = Math.Min(Math.Min(chunkSize, buffer.Length), parts[part].Length - offset);
                Encoding.Latin1.GetBytes(parts[part].AsSpan(offset, length), buffer.Span);
                offset += length;
                if (offset == parts[part].Length)
                {
                    part++;
                    offset = 0;
                }

                if (part == parts.Length)
                {
                    everyPartRead.TrySetResult();
                }

                return length;
            }
            finally
            {
                Interlocked.Decrement(ref readsUnderWay);
            }
        }

        public async ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref writesUnderWay);
            try
            {
                written += buffer.Length;
                if (written > TakenBytes)
                {
                    Task held = writesEnd.Task.WaitAsync(cancellationToken);
                    writeHeldUp.TrySetResult();
                    await held.ConfigureAwait(false);
                }
            }
            finally
            {
                Interlocked.Decrement(ref writesUnderWay);
            }
        }

        public ValueTask FlushAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;

        private static IOException Reset() => new("Reset.", new SocketException((int)SocketError.ConnectionReset));
    }

    /// <summary>A body that gives a megabyte at once and holds back the rest until the test lets it go on.</summary>
    private sealed class PausingStream(byte[] content) : MemoryStream(content)
    {
        private const int GivenAtOnce = 1_000_000;

        private readonly TaskCompletionSource paused = new(TaskCreationOptions.RunContinuationsAsynchronously);

        private readonly TaskCompletionSource resumed = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public override bool CanSeek => false;

        public Task Paused => paused.Task;

        public void Resume() => resumed.SetResult();

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (Position >= GivenAtOnce)
            {
                paused.TrySetResult();
                await resumed.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
            }

            return Read(buffer.Span);
        }
    }
}
