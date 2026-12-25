using System.Text;
using Curl.Http2;
using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Pins fitness finding STD-522: a GOAWAY that leaves some of a connection's HTTP/2 streams unprocessed fails only those,
/// whose requests go again on a new connection, while the streams it covers finish, as with curl 8.24.0 under <c>-Z</c>.
/// </summary>
[TestClass]
public sealed class FitnessStd522Tests
{
    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    [DataRow(0, Http2ErrorCode.NoError)]
    [DataRow(2, Http2ErrorCode.NoError)]
    [DataRow(0, Http2ErrorCode.InternalError)]
    [DataRow(2, Http2ErrorCode.InternalError)]
    public async Task ReadAsync_GoAwayRefusingOneOfThreeStreams_FinishesTheOtherTwo(int firstReader, Http2ErrorCode code)
    {
        HpackEncoder server = new();
        ScriptedConnection connection = new(
            Served(
                Head(server, 1),
                Http2FrameFactory.CreateData(1, "one-"u8.ToArray(), isEndStream: false),
                Head(server, 3),
                Http2FrameFactory.CreateGoAway(3, code, ReadOnlyMemory<byte>.Empty),
                Http2FrameFactory.CreateData(3, "three"u8.ToArray(), isEndStream: true),
                Http2FrameFactory.CreateData(1, "end"u8.ToArray(), isEndStream: true)),
            65536);
        Http2Session session = new(connection);
        Http2StreamConnection[] streams = [await StartAsync(session), await StartAsync(session), await StartAsync(session)];
        Diagnostics.Arrange("server, first stream to read", $"bodies of 1 and 3 begun, GOAWAY last 3 {code}, the rest of both; stream {streams[firstReader].StreamId}");

        string[] outcomes = new string[3];
        foreach (int index in new[] { firstReader, 0, 1, 2 }.Distinct())
        {
            outcomes[index] = await OutcomeAsync(streams[index]);
        }

        Diagnostics.Act("outcomes of streams 1, 3 and 5", string.Join(" | ", outcomes));
        const string Head200 = "HTTP/2 200 \r\n\r\n";
        Assert.AreEqual(Head200 + "one-end", outcomes[0]);
        Assert.AreEqual(Head200 + "three", outcomes[1]);
        Assert.AreEqual(code == Http2ErrorCode.NoError ? "RecvError refused" : "Http2Stream", outcomes[2]);
    }

    [TestMethod]
    [DataRow("body")]
    [DataRow("end of request")]
    [DataRow("receive window")]
    public async Task WriteAsync_AfterAnotherStreamReadTheGoAwayThatRefusesThisOne_FailsAsRefused(string write)
    {
        Http2Session session = new(new ScriptedConnection(OneResponseAroundAGoAway(), 65536));
        Http2StreamConnection download = await StartAsync(session);
        Http2StreamConnection upload = await StartAsync(session, bodyLength: null);
        await download.ReadToEndAsync(CancellationToken.None);
        Diagnostics.Arrange("stream 3's write after stream 1 read GOAWAY last 1", write);

        HttpTransferException failure = await Assert.ThrowsExactlyAsync<HttpTransferException>(() => write switch
        {
            "body" => upload.WriteAsync("hello"u8.ToArray(), CancellationToken.None).AsTask(),
            "end of request" => upload.EndRequestAsync(CancellationToken.None).AsTask(),
            _ => upload.ReadToEndAsync(CancellationToken.None).AsTask(),
        });

        Diagnostics.Act("exit code, refused", $"{failure.ExitCode}, {failure.IsStreamRefused}");
        Assert.AreEqual(CurlExitCode.RecvError, failure.ExitCode);
        Assert.IsTrue(failure.IsStreamRefused);
    }

    [TestMethod]
    public async Task ExecuteAsync_SharedConnectionTookAGoAwayBeforeTheRequestStarted_SendsItOnANewConnection()
    {
        SessionHoldingConnection shared = new(new ScriptedConnection(OneResponseAroundAGoAway(), 65536));
        Http2Session session = new(shared);
        _ = shared.TryHoldSession(session);
        await (await StartAsync(session)).ReadToEndAsync(CancellationToken.None);
        ScriptedConnection fresh = new(Served(Head(new HpackEncoder(), 1), Http2FrameFactory.CreateData(1, "fresh"u8.ToArray(), isEndStream: true)), 65536);
        QueueConnector connector = QueueConnector.For(shared, fresh);
        MemoryStream output = new();
        TransferContext context = new()
        {
            Url = CurlUrl.Parse("http://127.0.0.1:23182/late"),
            Output = output,
            Events = new RecordingTransferEvents(),
            Http = new HttpRequestOptions { Version = HttpVersionPreference.Http2PriorKnowledge },
        };
        Diagnostics.Arrange("first connection, second", "its session has a GOAWAY, serves fresh");

        TransferResult result = await new HttpProtocolHandler(connector, new SilentAuthenticator()).ExecuteAsync(context);

        Diagnostics.Act("exit code, connects, body", $"{result.ExitCode}, {connector.Targets.Count}, {Encoding.ASCII.GetString(output.ToArray())}");
        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(2, connector.Targets.Count);
        Assert.AreEqual("fresh", Encoding.ASCII.GetString(output.ToArray()));
    }

    [TestMethod]
    public async Task ReadAsync_GoAwayWhoseLastStreamIsBelowAPushedOne_FinishesThePush()
    {
        HpackEncoder server = new();
        byte[] promise = server.Encode([new(":method", "GET"), new(":scheme", "http"), new(":authority", "h"), new(":path", "/pushed")]);
        ScriptedConnection connection = new(
            Served(
                new Http2Frame(Http2FrameType.PushPromise, Http2FrameFlags.EndHeaders, 1, (byte[])[0, 0, 0, 2, .. promise]),
                Head(server, 1),
                Head(server, 2),
                Http2FrameFactory.CreateGoAway(1, Http2ErrorCode.NoError, ReadOnlyMemory<byte>.Empty),
                Http2FrameFactory.CreateData(2, "pushed"u8.ToArray(), isEndStream: true),
                Http2FrameFactory.CreateData(1, "asked"u8.ToArray(), isEndStream: true)),
            65536);
        Http2Session session = new(connection, isPushEnabled: true);
        AcceptingPushSink sink = new();
        Http2StreamConnection asked = await StartAsync(session);
        asked.PushSink = sink;
        Http2StreamConnection refused = await StartAsync(session);
        Diagnostics.Arrange("server", "PUSH_PROMISE 2 on stream 1, GOAWAY last 1, bodies of 2 and 1");

        string askedOutcome = await OutcomeAsync(asked);
        string refusedOutcome = await OutcomeAsync(refused);
        using StreamReader pushed = new(sink.Response!.Content, Encoding.ASCII);
        string pushedResponse = await pushed.ReadToEndAsync();

        Diagnostics.Act("streams 1, 3 and 2", string.Join(" | ", askedOutcome, refusedOutcome, pushedResponse));
        Assert.EndsWith("asked", askedOutcome);
        Assert.AreEqual("RecvError refused", refusedOutcome);
        Assert.EndsWith("pushed", pushedResponse);
    }

    /// <summary>Takes every push and keeps the last one's response.</summary>
    private sealed class AcceptingPushSink : IHttp2PushSink
    {
        public IHttpPushedResponse? Response { get; private set; }

        public bool TryAcceptPush(IReadOnlyList<string> headers, IHttpPushedResponse response)
        {
            Response = response;
            return true;
        }
    }

    private static async Task<Http2StreamConnection> StartAsync(Http2Session session, long? bodyLength = 0)
    {
        Http2StreamConnection stream = (Http2StreamConnection)session.CreateStream("http", bodyLength, ignoresBody: false);
        await stream.WriteAsync("GET / HTTP/1.1\r\nHost: h\r\n\r\n"u8.ToArray(), CancellationToken.None);
        return stream;
    }

    /// <summary>Reads a stream to its end and gives what it read, or its failure's exit code and whether it was refused.</summary>
    private static async Task<string> OutcomeAsync(Http2StreamConnection stream)
    {
        MemoryStream response = new();
        byte[] buffer = new byte[256];
        try
        {
            int read;
            while ((read = await stream.ReadAsync(buffer, CancellationToken.None)) > 0)
            {
                response.Write(buffer, 0, read);
            }
        }
        catch (HttpTransferException failure)
        {
            return failure.IsStreamRefused ? $"{failure.ExitCode} refused" : failure.ExitCode.ToString();
        }

        return Encoding.ASCII.GetString(response.ToArray());
    }

    /// <summary>Gives stream 1's head, a GOAWAY NO_ERROR whose last stream is 1, then stream 1's body.</summary>
    private static byte[] OneResponseAroundAGoAway() => Served(
        Head(new HpackEncoder(), 1),
        Http2FrameFactory.CreateGoAway(1, Http2ErrorCode.NoError, ReadOnlyMemory<byte>.Empty),
        Http2FrameFactory.CreateData(1, "x"u8.ToArray(), isEndStream: true));

    private static Http2Frame Head(HpackEncoder server, int streamId) =>
        Http2FrameFactory.CreateHeaders(streamId, server.Encode([new(":status", "200")]), isEndStream: false, isEndHeaders: true);

    private static byte[] Served(params Http2Frame[] frames) =>
    [
        .. Http2FrameCodec.Serialize(Http2FrameFactory.CreateSettings([])),
        .. Http2FrameCodec.Serialize(Http2FrameFactory.CreateSettingsAcknowledgement()),
        .. frames.SelectMany(Http2FrameCodec.Serialize),
    ];
}
