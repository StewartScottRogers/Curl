using System.Net;
using System.Text;
using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Pins what becomes of the last bytes of an HTTP/1.1 upload when a 401 or 407 arrives with fewer than 2000 of them left, to
/// what curl 8.24.0 does on Windows and Linux (measured, BL-7438 Notes). The rate lets ten of the body's thirty bytes out each second, and
/// the server answers after the first ten.
/// </summary>
[TestClass]
public sealed class HttpLastBytesAuthRetryTests
{
    private const string Digest = "Digest realm=\"r\"";

    private const string RewindLine = "* Need to rewind upload for next request";

    private const string TossedAwayLine = "* Keep sending data to get tossed away";

    private const string Body = "012345678901234567890123456789";

    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(30);

    private static readonly TimeSpan OneDelay = TimeSpan.FromSeconds(1);

    private readonly PushedBytesConnection server = new();

    private readonly FakeTimeProvider clock = new(DateTimeOffset.UnixEpoch);

    private readonly RecordingTransferEvents events = new();

    private readonly FirstWriteSignal headerOutput = new();

    [TestMethod]
    [DataRow(false, false, DisplayName = "a 401 and a body of bytes")]
    [DataRow(false, true, DisplayName = "a 401 and a body that is read as it is sent")]
    [DataRow(true, false, DisplayName = "a 407")]
    public async Task ExecuteAsync_ChallengeThatIsAnswered_SendsTheRestAndReusesTheConnection(bool byProxy, bool isStream)
    {
        QueueConnector connector = QueueConnector.For(server);
        Task<TransferResult> transfer = Start(connector, ContextOf(StreamOrBytes(isStream), byProxy: byProxy));

        await AnswerDuringTheFirstDelayAsync(byProxy ? "407 X\r\nProxy" : "401 X\r\nWWW");
        for (int delay = 1; delay <= 4; delay++)
        {
            await clock.TimerCreatedAsync(OneDelay, delay).WaitAsync(Limit);
            clock.Advance(OneDelay);
        }

        server.Push("HTTP/1.1 200 OK\r\nContent-Length: 2\r\n\r\nok"u8.ToArray());
        TransferResult result = await transfer.WaitAsync(Limit);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        Assert.HasCount(1, connector.Targets);
        Assert.HasCount(3, Encoding.Latin1.GetString(server.Written).Split(Body), "both requests carry the whole body");
        CollectionAssert.AreEqual(
            new[] { RewindLine, TossedAwayLine, "* Ignoring the response-body", "* setting size while ignoring", "< ", "* upload completely sent off: 30 bytes" },
            LinesAfterTheHeaders(6));
    }

    [TestMethod]
    public async Task ExecuteAsync_AnsweredChallengeThatClosesTheConnection_SendsNoMore()
    {
        TurnTakingConnection answered = new(65536, "HTTP/1.1 200 OK\r\nContent-Length: 2\r\n\r\nok");
        QueueConnector connector = QueueConnector.For(server, answered);
        Task<TransferResult> transfer = Start(connector, ContextOf(StreamOrBytes(false)));

        await AnswerDuringTheFirstDelayAsync("401 X\r\nConnection: close\r\nWWW");
        for (int delay = 2; delay <= 3; delay++)
        {
            await clock.TimerCreatedAsync(OneDelay, delay).WaitAsync(Limit);
            clock.Advance(OneDelay);
        }

        TransferResult result = await transfer.WaitAsync(Limit);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        Assert.HasCount(2, connector.Targets);
        AssertOnlyTheFirstPieceWasSent();
        CollectionAssert.AreEqual(new[] { RewindLine, TossedAwayLine, "< " }, LinesAfterTheHeaders(3));
    }

    [TestMethod]
    public async Task ExecuteAsync_ChallengeThatIsNotAnswered_SendsNoMore()
    {
        Task<TransferResult> transfer = Start(QueueConnector.For(server), ContextOf(StreamOrBytes(false), hasCredentials: false));

        await AnswerDuringTheFirstDelayAsync("401 X\r\nWWW");
        TransferResult result = await transfer.WaitAsync(Limit);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        AssertOnlyTheFirstPieceWasSent();
        CollectionAssert.AreEqual(
            new[] { "* HTTP error before end of send, stop sending", "* abort upload after having sent 10 bytes", "< " },
            LinesAfterTheHeaders(3));
    }

    [TestMethod]
    public async Task ExecuteAsync_ChallengeThatIsNotAnsweredWhileErrorsKeepSending_SendsTheRest()
    {
        Task<TransferResult> transfer = Start(QueueConnector.For(server), ContextOf(StreamOrBytes(false), hasCredentials: false, keepsSendingOnError: true));

        await AnswerDuringTheFirstDelayAsync("401 X\r\nWWW");
        for (int delay = 1; delay <= 2; delay++)
        {
            await clock.TimerCreatedAsync(OneDelay, delay).WaitAsync(Limit);
            clock.Advance(OneDelay);
        }

        await transfer.WaitAsync(Limit);

        Assert.EndsWith("\r\n\r\n" + Body, Encoding.Latin1.GetString(server.Written));
    }

    private HttpRequestBody StreamOrBytes(bool isStream)
    {
        byte[] content = Encoding.Latin1.GetBytes(Body);
        return isStream ? new StreamBody(new TenBytesASecond(content, clock), content.Length, "a/b") : new BytesBody(content, "a/b");
    }

    private static Task<TransferResult> Start(QueueConnector connector, TransferContext context) =>
        new HttpProtocolHandler(connector, new ScriptedAuthenticator(null, context.Credentials is null && context.Http?.ForwardProxy is null ? null : "Basic dTpw"), null, HttpAuthSchemes.Any).ExecuteAsync(context).AsTask();

    /// <summary>Pushes the challenge while the rate holds the second piece, and waits until its head has been written.</summary>
    private async Task AnswerDuringTheFirstDelayAsync(string statusAndHeaderPrefix)
    {
        await clock.TimerCreatedAsync(OneDelay).WaitAsync(Limit);
        server.Push(Encoding.Latin1.GetBytes($"HTTP/1.1 {statusAndHeaderPrefix}-Authenticate: {Digest}\r\nContent-Length: 4\r\n\r\nnope"));
        await headerOutput.Written.WaitAsync(Limit);
    }

    private void AssertOnlyTheFirstPieceWasSent() => Assert.EndsWith("\r\n\r\n" + Body[..10], Encoding.Latin1.GetString(server.Written));

    /// <summary>Gives the first <paramref name="count" /> lines after the challenge's last header, without the body received.</summary>
    private string[] LinesAfterTheHeaders(int count) =>
        [.. events.Events.Select(line => line.TrimEnd('\r', '\n')).SkipWhile(line => line != "< Content-Length: 4").Skip(1).Where(line => line[0] is '*' or '<').Take(count)];

    private TransferContext ContextOf(HttpRequestBody body, bool byProxy = false, bool hasCredentials = true, bool keepsSendingOnError = false) => new()
    {
        Url = CurlUrl.Parse("http://127.0.0.1:29086/p"),
        Output = new MemoryStream(),
        HeaderOutput = headerOutput,
        Credentials = byProxy || !hasCredentials ? null : new NetworkCredential("u", "p"),
        Events = events,
        TimeProvider = clock,
        Http = new HttpRequestOptions
        {
            AuthSchemes = HttpAuthSchemes.Any,
            Body = body,
            ForwardProxy = byProxy ? new ProxyEndpoint(ProxyKind.Http, "127.0.0.1", 29087, new NetworkCredential("pu", "pp")) : null,
            Headers = ["Expect:"],
            KeepSendingOnError = keepsSendingOnError,
            SendBytesPerSecond = 10,
        },
    };

    /// <summary>A body whose first ten bytes are there at once and every ten after them a second later.</summary>
    private sealed class TenBytesASecond(byte[] content, FakeTimeProvider clock) : MemoryStream(content)
    {
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (Position > 0)
            {
                await Task.Delay(OneDelay, clock, cancellationToken);
            }

            return Read(buffer.Span[..Math.Min(10, buffer.Length)]);
        }
    }

    /// <summary>A header output that tells when it is first written to.</summary>
    private sealed class FirstWriteSignal : MemoryStream
    {
        private readonly TaskCompletionSource written = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task Written => written.Task;

        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
        {
            written.TrySetResult();
            return base.WriteAsync(buffer, cancellationToken);
        }
    }
}
