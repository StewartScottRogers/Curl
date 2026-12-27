using System.Net;
using System.Net.Sockets;
using System.Text;
using Curl.Http2;
using Curl.Http3;
using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Pins that an HTTP/2 or HTTP/3 upload reads the response while <c>--limit-rate</c>, or the body's own source, holds it
/// back, and stops or goes on as curl 8.24.0 does (measured, BL-7441 Notes). The body is 30 bytes at 10 bytes a second, and
/// the server answers after the first 10.
/// </summary>
[TestClass]
public sealed class HttpLimitRateStreamResponseTests
{
    private const int BodyLength = 30;

    private const string StopSending = "* HTTP error before end of send, stop sending";

    private static readonly TimeSpan NeverArrives = TimeSpan.FromSeconds(30);

    private static readonly TimeSpan OneSecond = TimeSpan.FromSeconds(1);

    private readonly PushedBytesConnection server = new();

    private readonly HpackEncoder encoder = new();

    private readonly RecordingTransferEvents events = new();

    private readonly FakeTimeProvider clock = new(DateTimeOffset.UnixEpoch);

    private readonly ExpectedTextStream output = new();

    [TestMethod]
    [DataRow(false, true, DisplayName = "HTTP/2, a 413 that ends the stream")]
    [DataRow(false, false, DisplayName = "HTTP/2, a 413 that leaves the stream open until later")]
    [DataRow(true, true, DisplayName = "HTTP/3, a 413 that ends the stream")]
    public async Task ExecuteAsync_RefusedWhileTheRateHoldsTheBody_StopsWithoutWaitingForTheClock(bool isHttp3, bool endsStream)
    {
        Task<TransferResult> transfer = Start(isHttp3);
        await clock.TimerCreatedAsync(OneSecond).WaitAsync(NeverArrives);

        Answer(isHttp3, "413", endsStream);
        await output.HoldsAsync("ok\n").WaitAsync(NeverArrives);
        if (!endsStream)
        {
            server.Push(Http2FrameCodec.Serialize(Http2FrameFactory.CreateData(1, ReadOnlyMemory<byte>.Empty, isEndStream: true)));
        }

        TransferResult result = await transfer.WaitAsync(NeverArrives);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        Assert.AreEqual(10L, result.Report!.UploadSize);
        CollectionAssert.Contains(events.Events, StopSending);
        CollectionAssert.Contains(events.Events, "* abort upload after having sent 10 bytes");
    }

    [TestMethod]
    [DataRow(false, DisplayName = "HTTP/2")]
    [DataRow(true, DisplayName = "HTTP/3")]
    public async Task ExecuteAsync_A200WhileTheRateHoldsTheBody_IsWrittenAtOnceAndTheBodyGoesOn(bool isHttp3)
    {
        Task<TransferResult> transfer = Start(isHttp3);
        await clock.TimerCreatedAsync(OneSecond).WaitAsync(NeverArrives);

        Answer(isHttp3, "200", endsStream: true);
        await output.HoldsAsync("ok\n").WaitAsync(NeverArrives);
        bool endedAtTheAnswer = transfer.IsCompleted;
        clock.Advance(OneSecond);
        await clock.TimerCreatedAsync(OneSecond, 2).WaitAsync(NeverArrives);
        clock.Advance(OneSecond);
        TransferResult result = await transfer.WaitAsync(NeverArrives);

        Assert.IsFalse(endedAtTheAnswer);
        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        Assert.AreEqual((long)BodyLength, result.Report!.UploadSize);
        CollectionAssert.DoesNotContain(events.Events, StopSending);
    }

    [TestMethod]
    [DataRow(false, DisplayName = "HTTP/2")]
    [DataRow(true, DisplayName = "HTTP/3")]
    public async Task ExecuteAsync_NoAnswerWhileTheRateHoldsTheBody_SendsItAll(bool isHttp3)
    {
        Task<TransferResult> transfer = Start(isHttp3);
        await clock.TimerCreatedAsync(OneSecond).WaitAsync(NeverArrives);
        clock.Advance(OneSecond);
        await clock.TimerCreatedAsync(OneSecond, 2).WaitAsync(NeverArrives);
        clock.Advance(OneSecond);

        Answer(isHttp3, "200", endsStream: true);
        TransferResult result = await transfer.WaitAsync(NeverArrives);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        Assert.AreEqual((long)BodyLength, result.Report!.UploadSize);
    }

    [TestMethod]
    [DataRow(false, DisplayName = "HTTP/2")]
    [DataRow(true, DisplayName = "HTTP/3")]
    public async Task ExecuteAsync_RefusedWhileTheSourceIsAwaited_StopsWithoutWaitingForTheSource(bool isHttp3)
    {
        using HeldSource source = new();
        Task<TransferResult> transfer = Start(isHttp3, new StreamBody(source, BodyLength, "a/b"));
        await source.SecondReadAsked.WaitAsync(NeverArrives);

        Answer(isHttp3, "413", endsStream: true);
        TransferResult result = await transfer.WaitAsync(NeverArrives);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        Assert.AreEqual(10L, result.Report!.UploadSize);
        CollectionAssert.Contains(events.Events, StopSending);
    }

    [TestMethod]
    [DataRow(false, DisplayName = "HTTP/2")]
    [DataRow(true, DisplayName = "HTTP/3")]
    public async Task ExecuteAsync_A200WhileTheSourceIsAwaited_IsWrittenAtOnceAndTheBodyGoesOn(bool isHttp3)
    {
        using HeldSource source = new();
        Task<TransferResult> transfer = Start(isHttp3, new StreamBody(source, BodyLength, "a/b"));
        await source.SecondReadAsked.WaitAsync(NeverArrives);

        Answer(isHttp3, "200", endsStream: true);
        await output.HoldsAsync("ok\n").WaitAsync(NeverArrives);
        bool endedAtTheAnswer = transfer.IsCompleted;
        source.GiveTheRest();
        TransferResult result = await transfer.WaitAsync(NeverArrives);

        Assert.IsFalse(endedAtTheAnswer);
        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        Assert.AreEqual((long)BodyLength, result.Report!.UploadSize);
    }

    [TestMethod]
    [DataRow(false, DisplayName = "HTTP/2")]
    [DataRow(true, DisplayName = "HTTP/3")]
    public async Task ExecuteAsync_ConnectionLostWhileTheRateHoldsTheBody_FailsWithoutWaitingForTheClock(bool isHttp3)
    {
        Task<TransferResult> transfer = Start(isHttp3);
        await clock.TimerCreatedAsync(OneSecond).WaitAsync(NeverArrives);

        server.Fail(isHttp3
            ? new MultiplexedConnectionFailedException(CurlExitCode.RecvError, "lost")
            : new IOException("reset", new SocketException((int)SocketError.ConnectionReset)));
        TransferResult result = await transfer.WaitAsync(NeverArrives);

        Assert.AreEqual(CurlExitCode.RecvError, result.ExitCode, result.ErrorMessage);
    }

    [TestMethod]
    public async Task ExecuteAsync_Http2ConnectionClosedAfterA200WhileTheRateHoldsTheBody_FailsWith18()
    {
        Task<TransferResult> transfer = Start(isHttp3: false);
        await clock.TimerCreatedAsync(OneSecond).WaitAsync(NeverArrives);

        Answer(isHttp3: false, "200", endsStream: true);
        await output.HoldsAsync("ok\n").WaitAsync(NeverArrives);
        server.Close();
        TransferResult result = await transfer.WaitAsync(NeverArrives);

        Assert.AreEqual(CurlExitCode.PartialFile, result.ExitCode, result.ErrorMessage);
    }

    [TestMethod]
    [DataRow(false, DisplayName = "HTTP/2")]
    [DataRow(true, DisplayName = "HTTP/3")]
    public async Task ExecuteAsync_TheMaximumTimePassesWhileTheRateHoldsTheBody_FailsWith28(bool isHttp3)
    {
        Task<TransferResult> transfer = Start(isHttp3, maximumTime: TimeSpan.FromMilliseconds(500));
        await clock.TimerCreatedAsync(OneSecond).WaitAsync(NeverArrives);

        clock.Advance(TimeSpan.FromMilliseconds(500));
        TransferResult result = await transfer.WaitAsync(NeverArrives);

        Assert.AreEqual(CurlExitCode.OperationTimedOut, result.ExitCode, result.ErrorMessage);
    }

    /// <summary>Measured, BL-7441 Notes: the abort is reported although fewer than 2000 bytes were left.</summary>
    [TestMethod]
    public async Task ExecuteAsync_ChallengedWhileTheRateHoldsTheBody_ReportsTheAbortAndSendsTheAnswer()
    {
        server.Push(Http2FrameCodec.Serialize(Http2FrameFactory.CreateSettings([])));
        await using SessionHoldingConnection connection = new(server);
        TransferContext context = ContextFor(isHttp3: false, body: null, maximumTime: null, hasCredentials: true);
        Task<TransferResult> transfer = new HttpProtocolHandler(QueueConnector.For(connection, connection), new ScriptedAuthenticator(null, "Digest x"), null, HttpAuthSchemes.Any)
            .ExecuteAsync(context).AsTask();
        await clock.TimerCreatedAsync(OneSecond).WaitAsync(NeverArrives);

        PushHttp2Answer(1, [new(":status", "401"), new("www-authenticate", "Digest realm=\"r\"")], endsStream: true);
        await clock.TimerCreatedAsync(OneSecond, 2).WaitAsync(NeverArrives);
        PushHttp2Answer(3, [new(":status", "413")], endsStream: true);
        TransferResult result = await transfer.WaitAsync(NeverArrives);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        string[] lines = [.. events.Events.Select(line => line.TrimEnd('\r', '\n')).SkipWhile(line => !line.StartsWith("< www-authenticate", StringComparison.Ordinal)).Skip(1).Take(5)];
        CollectionAssert.AreEqual(
            new[] { "* Need to rewind upload for next request", "* Keep sending data to get tossed away", "* Ignoring the response-body", "< ", "* abort upload after having sent 10 bytes" },
            lines,
            string.Join(" | ", lines));
    }

    private void Answer(bool isHttp3, string status, bool endsStream)
    {
        if (!isHttp3)
        {
            PushHttp2Answer(1, [new(":status", status)], endsStream);
            return;
        }

        server.Push(new Http3HeadersFrame(new QpackEncoder(0, 0).EncodeFieldSection(0, [new HeaderField(":status", status)])).ToBytes());
        server.Push(new Http3DataFrame(Encoding.Latin1.GetBytes("ok\n")).ToBytes());
        server.Close();
    }

    private void PushHttp2Answer(int stream, HeaderField[] fields, bool endsStream)
    {
        server.Push(Http2FrameCodec.Serialize(Http2FrameFactory.CreateHeaders(stream, encoder.Encode(fields), isEndStream: false, isEndHeaders: true)));
        server.Push(Http2FrameCodec.Serialize(Http2FrameFactory.CreateData(stream, "ok\n"u8.ToArray(), endsStream)));
    }

    private Task<TransferResult> Start(bool isHttp3, HttpRequestBody? body = null, TimeSpan? maximumTime = null) =>
        new HttpProtocolHandler(ConnectorTo(isHttp3), new SilentAuthenticator()).ExecuteAsync(ContextFor(isHttp3, body, maximumTime)).AsTask();

    private TransferContext ContextFor(bool isHttp3, HttpRequestBody? body, TimeSpan? maximumTime, bool hasCredentials = false) =>
        new()
        {
            Url = CurlUrl.Parse(isHttp3 ? "https://example.com/" : "http://example.com/"),
            Output = output,
            Events = events,
            TimeProvider = clock,
            MaxTime = maximumTime,
            Credentials = hasCredentials ? new NetworkCredential("u", "p") : null,
            Http = new HttpRequestOptions
            {
                Version = isHttp3 ? HttpVersionPreference.Http3Only : HttpVersionPreference.Http2PriorKnowledge,
                Headers = ["Expect:"],
                AuthSchemes = hasCredentials ? HttpAuthSchemes.Any : HttpAuthSchemes.Basic,
                Body = body ?? new BytesBody(new byte[BodyLength], "a/b"),
                SendBytesPerSecond = body is null ? 10 : null,
            },
        };

    private IConnector ConnectorTo(bool isHttp3)
    {
        if (isHttp3)
        {
            return new Http3SessionConnector(new FakeMultiplexedConnection(new FakeMultiplexedStream(0, []) { Incoming = server }));
        }

        server.Push(Http2FrameCodec.Serialize(Http2FrameFactory.CreateSettings([])));
        return QueueConnector.For([server]);
    }

    /// <summary>A source that gives 10 bytes at once and the rest once <see cref="GiveTheRest" /> is called.</summary>
    private sealed class HeldSource : MemoryStream
    {
        private readonly TaskCompletionSource rest = new(TaskCreationOptions.RunContinuationsAsynchronously);

        private readonly TaskCompletionSource secondReadAsked = new(TaskCreationOptions.RunContinuationsAsynchronously);

        private int reads;

        public Task SecondReadAsked => secondReadAsked.Task;

        public override bool CanSeek => false;

        public void GiveTheRest() => rest.SetResult();

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            reads++;
            if (reads == 1)
            {
                return 10;
            }

            secondReadAsked.TrySetResult();
            await rest.Task.WaitAsync(cancellationToken);
            return Math.Min(buffer.Length, BodyLength - 10);
        }
    }
}
