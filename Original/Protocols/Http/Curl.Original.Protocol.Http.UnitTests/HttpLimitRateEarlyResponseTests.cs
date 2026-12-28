using System.Net.Sockets;
using System.Text;
using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Pins that an HTTP/1.x upload reads the response while <c>--limit-rate</c>, or the body's own source, holds it back, and
/// stops or goes on as curl 8.24.0 does (measured, BL-7435 Notes). The body is 30 bytes at 10 bytes a second, and the server
/// answers after the first 10.
/// </summary>
[TestClass]
public sealed class HttpLimitRateEarlyResponseTests
{
    private const string Refusal = "HTTP/1.1 413 X\r\nContent-Length: 0\r\n\r\n";

    private const string Success = "HTTP/1.1 200 OK\r\nContent-Length: 0\r\n\r\n";

    private static readonly byte[] Body = "012345678901234567890123456789"u8.ToArray();

    private readonly PushedBytesConnection server = new();

    private readonly FakeTimeProvider clock = new(DateTimeOffset.UnixEpoch);

    private readonly HttpEarlyResponseConnection watch;

    public HttpLimitRateEarlyResponseTests() => watch = new HttpEarlyResponseConnection(server);

    [TestMethod]
    [DataRow(false, 10, DisplayName = "plain")]
    [DataRow(true, 15, DisplayName = "chunked: a\\r\\n, ten bytes, \\r\\n")]
    public async Task WriteAsync_RefusedWhileTheRateHoldsTheBody_StopsWithoutWaitingForTheClock(bool isChunked, int sent)
    {
        HttpRequestBodyWriter writer = CreateWriter();
        Task writing = await StartToTheFirstDelayAsync(writer, isChunked);

        server.Push(Encoding.ASCII.GetBytes(Refusal));
        await writing.WaitAsync(TimeSpan.FromSeconds(30));

        Assert.IsTrue(writer.CutShort);
        Assert.AreEqual(sent, writer.BytesSent);
        Assert.HasCount(sent, server.Written);
    }

    [TestMethod]
    public async Task WriteAsync_ServerClosesWhileTheRateHoldsTheBody_Stops()
    {
        HttpRequestBodyWriter writer = CreateWriter();
        Task writing = await StartToTheFirstDelayAsync(writer);

        server.Close();
        await writing.WaitAsync(TimeSpan.FromSeconds(30));

        Assert.IsTrue(writer.IsEndedByServer);
        Assert.HasCount(10, server.Written);
    }

    [TestMethod]
    [DataRow(true, DisplayName = "on Windows")]
    [DataRow(false, DisplayName = "off Windows")]
    public async Task WriteAsync_ServerResetsWhileTheRateHoldsTheBody_LeavesTheResetToTheResponsesReader(bool isWindows)
    {
        HttpEarlyResponseConnection watched = new(server) { IsWindows = isWindows };
        HttpRequestBodyWriter writer = new(server) { EarlyResponseRead = watched, SendBytesPerSecond = 10, TimeProvider = clock };
        Task writing = await StartToTheFirstDelayAsync(writer);

        server.Fail(new IOException("reset", new SocketException((int)SocketError.ConnectionReset)));
        await writing.WaitAsync(TimeSpan.FromSeconds(30));

        Assert.IsTrue(writer.CutShort);
        Assert.IsFalse(writer.IsEndedByServer);
        await Assert.ThrowsExactlyAsync<IOException>(() => watched.ReadAsync(new byte[1], CancellationToken.None).AsTask());
    }

    [TestMethod]
    [DataRow(Success, false, DisplayName = "a 200")]
    [DataRow(Refusal, true, DisplayName = "a 413 with CURLOPT_KEEP_SENDING_ON_ERROR")]
    public async Task WriteAsync_AnswerThatLetsTheBodyGoOn_IsHandedOverDuringTheDelay(string answer, bool keepsSendingOnError)
    {
        HttpRequestBodyWriter writer = CreateWriter(keepsSendingOnError);
        Task writing = await StartToTheFirstDelayAsync(writer);

        server.Push(Encoding.ASCII.GetBytes(answer));
        await watch.Turns.HandedOver.WaitAsync(TimeSpan.FromSeconds(30));
        int sentAtTheAnswer = server.Written.Length;
        clock.Advance(TimeSpan.FromSeconds(1));
        await clock.TimerCreatedAsync(TimeSpan.FromSeconds(1), 2);
        clock.Advance(TimeSpan.FromSeconds(1));
        await writing.WaitAsync(TimeSpan.FromSeconds(30));

        Assert.AreEqual(10, sentAtTheAnswer);
        Assert.IsFalse(writer.CutShort);
        CollectionAssert.AreEqual(Body, server.Written);
    }

    [TestMethod]
    public async Task WriteAsync_CancelledDuringTheDelay_IsCancelled()
    {
        using CancellationTokenSource cancellation = new();
        Task writing = await StartToTheFirstDelayAsync(CreateWriter(), cancellationToken: cancellation.Token);

        await cancellation.CancelAsync();

        await Assert.ThrowsAsync<OperationCanceledException>(() => writing.WaitAsync(TimeSpan.FromSeconds(30)));
    }

    [TestMethod]
    public async Task WriteAsync_SuccessWhileTheSourceIsAwaited_IsHandedOverBeforeTheReadEnds()
    {
        HttpRequestBodyWriter writer = CreateWriter();
        using HeldSource source = new();

        Task writing = writer.WriteAsync(new StreamBody(source, 3, "a/b"), false, CancellationToken.None).AsTask();
        server.Push(Encoding.ASCII.GetBytes(Success));
        await watch.Turns.HandedOver.WaitAsync(TimeSpan.FromSeconds(30));
        bool endedAtTheAnswer = writing.IsCompleted;
        source.Give(3);
        await writing.WaitAsync(TimeSpan.FromSeconds(30));

        Assert.IsFalse(endedAtTheAnswer);
        Assert.HasCount(3, server.Written);
    }

    [TestMethod]
    public async Task WriteAsync_RefusedWhileTheSourceIsAwaitedAfterTheContinueWait_Stops()
    {
        using HttpContinueWaitConnection waited = new(server);
        HttpRequestBodyWriter writer = new(server) { EarlyResponseWatch = waited, EarlyResponseRead = watch };
        using HeldSource source = new();

        Task writing = writer.WriteAsync(new StreamBody(source, 3, "a/b"), false, CancellationToken.None).AsTask();
        server.Push(Encoding.ASCII.GetBytes(Refusal));
        await writing.WaitAsync(TimeSpan.FromSeconds(30));

        Assert.IsTrue(writer.CutShort);
        Assert.IsEmpty(server.Written);
    }

    [TestMethod]
    [DataRow("413 X", DisplayName = "a 413")]
    [DataRow("401 X", DisplayName = "a 401, with nothing known of what is left")]
    public async Task SendUnlessStoppedAsync_RefusedBeforeTheWrite_SendsNothing(string status)
    {
        server.Push(Encoding.ASCII.GetBytes($"HTTP/1.1 {status}\r\nContent-Length: 0\r\n\r\n"));
        await watch.ReadStatusCodeAsync(CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(30));

        bool isSent = await watch.SendUnlessStoppedAsync(Body, keepsSendingOnError: false, CancellationToken.None);

        Assert.IsFalse(isSent);
        Assert.IsEmpty(server.Written);
    }

    [TestMethod]
    public async Task WriteAsync_ServerClosesWhileTheSourceIsAwaited_Stops()
    {
        HttpRequestBodyWriter writer = CreateWriter();
        using HeldSource source = new();
        Task writing = writer.WriteAsync(new StreamBody(source, 3, "a/b"), false, CancellationToken.None).AsTask();

        server.Close();
        await writing.WaitAsync(TimeSpan.FromSeconds(30));

        Assert.IsTrue(writer.CutShort);
        Assert.IsEmpty(server.Written);
    }

    [TestMethod]
    public async Task WriteAsync_ChunkedSourceIsAwaitedAfterTheContinueWait_SendsWhatItGaveBefore()
    {
        using HttpContinueWaitConnection waited = new(server);
        HttpRequestBodyWriter writer = new(server) { EarlyResponseWatch = waited, EarlyResponseRead = watch };
        using HeldSource source = new() { ReadyBytes = 3 };

        Task writing = writer.WriteAsync(new StreamBody(source, null, "a/b"), true, CancellationToken.None).AsTask();
        await server.ReadsAskedAsync(1).WaitAsync(TimeSpan.FromSeconds(30));
        int sentWhileTheSourceIsAwaited = server.Written.Length;
        source.Give(0);
        await writing.WaitAsync(TimeSpan.FromSeconds(30));

        Assert.AreEqual("3\r\n...\r\n".Length, sentWhileTheSourceIsAwaited);
        Assert.HasCount("3\r\n...\r\n0\r\n\r\n".Length, server.Written);
    }

    [TestMethod]
    public async Task WriteAsync_CancelledWhileASourceThatCannotCancelIsAwaited_DoesNotWaitForTheSource()
    {
        using CancellationTokenSource cancellation = new();
        using HeldSource source = new() { IgnoresCancellation = true };
        Task writing = CreateWriter().WriteAsync(new StreamBody(source, 3, "a/b"), false, cancellation.Token).AsTask();
        server.Push(Encoding.ASCII.GetBytes(Success));
        await watch.Turns.HandedOver.WaitAsync(TimeSpan.FromSeconds(30));

        await cancellation.CancelAsync();

        await Assert.ThrowsAsync<OperationCanceledException>(() => writing.WaitAsync(TimeSpan.FromSeconds(30)));
        Assert.IsEmpty(server.Written);
    }

    [TestMethod]
    public async Task WriteRestAfterResponseAsync_SourceGoesOnAfterTheRefusal_SendsEveryLaterRead()
    {
        HttpRequestBodyWriter writer = CreateWriter(keepsSendingOnError: true);
        using HeldSource source = new();

        Task writing = writer.WriteAsync(new StreamBody(source, 6, "a/b"), false, CancellationToken.None).AsTask();
        server.Push(Encoding.ASCII.GetBytes(Refusal));
        await writing.WaitAsync(TimeSpan.FromSeconds(30));
        source.Give(3);
        await writer.WriteRestAfterResponseAsync(CancellationToken.None).AsTask().WaitAsync(TimeSpan.FromSeconds(30));

        Assert.IsFalse(writer.CutShort);
        Assert.HasCount(6, server.Written);
    }

    private HttpRequestBodyWriter CreateWriter(bool keepsSendingOnError = false) =>
        new(server) { EarlyResponseRead = watch, SendBytesPerSecond = 10, TimeProvider = clock, KeepsSendingOnError = keepsSendingOnError };

    private async Task<Task> StartToTheFirstDelayAsync(HttpRequestBodyWriter writer, bool isChunked = false, CancellationToken cancellationToken = default)
    {
        Task writing = writer.WriteAsync(new BytesBody(Body, "a/b"), isChunked, cancellationToken).AsTask();
        await clock.FirstTimerCreated.WaitAsync(TimeSpan.FromSeconds(30), CancellationToken.None);
        return writing;
    }

    /// <summary>A body source whose reads, after one that gives <see cref="ReadyBytes" />, wait until <see cref="Give" /> and then each give that many bytes.</summary>
    private sealed class HeldSource : Stream
    {
        private readonly TaskCompletionSource<int> read = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length => throw new NotSupportedException();

        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }

        public int ReadyBytes { get; set; }

        public bool IgnoresCancellation { get; init; }

        public void Give(int count) => read.SetResult(count);

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            int ready = ReadyBytes;
            ReadyBytes = 0;
            return ready > 0 ? ready : await read.Task.WaitAsync(IgnoresCancellation ? CancellationToken.None : cancellationToken);
        }

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override void Flush() => throw new NotSupportedException();

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
