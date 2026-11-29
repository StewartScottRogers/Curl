using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Pins what <see cref="HttpProtocolHandler" /> does with <c>--http2-prior-knowledge</c> on each
/// route, as curl 8.18.0 with nghttp2 does (measured, BL-6152 Notes): a forwarding HTTP or HTTPS
/// proxy is spoken HTTP/1.1, after <c>Ignoring HTTP/2 prior knowledge due to proxy</c>; an
/// <c>http://</c> origin reached directly or through a tunnel is spoken HTTP/2 from the first byte.
/// </summary>
[TestClass]
public sealed class HttpProtocolHandlerPriorKnowledgeProxyTests
{
    private const string Ignoring = "Ignoring HTTP/2 prior knowledge due to proxy";

    private const string OkResponse = "HTTP/1.1 200 OK\r\nContent-Length: 2\r\n\r\nhi";

    private const string Http2Preface = "PRI * HTTP/2.0\r\n\r\nSM\r\n\r\n";

    private const string ForwardedRequest = "GET http://a/ HTTP/1.1\r\nHost: a\r\nUser-Agent: curl/8.18.0\r\nAccept: */*\r\n"
        + "Proxy-Connection: Keep-Alive\r\n\r\n";

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    [DataRow(ProxyKind.Http)]
    [DataRow(ProxyKind.Https)]
    public async Task ExecuteAsync_PriorKnowledgeThroughAForwardingProxy_SpeaksHttp11AndLeavesNoHttp2Session(ProxyKind kind)
    {
        TurnTakingConnection transport = new(int.MaxValue, OkResponse);
        SessionHoldingConnection connection = new(transport);
        MemoryStream output = new();
        RecordingTransferEvents events = new();
        Diagnostics.Arrange("proxy kind", kind);

        TransferResult result = await ExecuteAsync(connection, output, events, PriorKnowledge(new ProxyEndpoint(kind, "127.0.0.1", 18652, null)));

        Diagnostics.Act("exit code and request", $"{result.ExitCode}, {transport.Written}");
        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(ForwardedRequest, transport.Written);
        Assert.AreEqual("hi"u8.Length, output.Length);
        Assert.IsNotInstanceOfType<Http2Session>(connection.Session);
        Assert.AreEqual(1, connection.ReturnedReusableCount);
    }

    [TestMethod]
    public async Task ExecuteAsync_PriorKnowledgeThroughAForwardingProxy_SaysItIsIgnoredBeforeNamingTheVersion()
    {
        RecordingTransferEvents events = new();

        await ExecuteAsync(new TurnTakingConnection(int.MaxValue, OkResponse), new MemoryStream(), events, PriorKnowledge(HttpProxy));

        Diagnostics.Act("info lines", string.Join(" | ", events.Info));
        int ignoring = events.Info.IndexOf(Ignoring);
        Assert.IsGreaterThanOrEqualTo(0, ignoring);
        Assert.AreEqual("using HTTP/1.x", events.Info[ignoring + 1]);
        Assert.AreEqual(1, events.Info.Count(line => line == Ignoring));
    }

    [TestMethod]
    public async Task ExecuteAsync_PriorKnowledgeOnAReusedForwardingProxyConnection_WritesNeitherLine()
    {
        RecordingTransferEvents events = new();
        ConnectResult reused = ConnectResult.Connected(new TurnTakingConnection(int.MaxValue, OkResponse), null, isReused: true);

        TransferResult result = await new HttpProtocolHandler(new QueueConnector(reused), new SilentAuthenticator())
            .ExecuteAsync(Context(new MemoryStream(), events, PriorKnowledge(HttpProxy)));

        Diagnostics.Act("info lines", string.Join(" | ", events.Info));
        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.DoesNotContain(Ignoring, events.Info);
        Assert.DoesNotContain("using HTTP/1.x", events.Info);
    }

    [TestMethod]
    public async Task ExecuteAsync_ForwardingProxyWithoutPriorKnowledge_DoesNotSayPriorKnowledgeIsIgnored()
    {
        RecordingTransferEvents events = new();

        await ExecuteAsync(
            new TurnTakingConnection(int.MaxValue, OkResponse),
            new MemoryStream(),
            events,
            new HttpRequestOptions { ForwardProxy = HttpProxy });

        Diagnostics.Act("info lines", string.Join(" | ", events.Info));
        Assert.Contains("using HTTP/1.x", events.Info);
        Assert.DoesNotContain(Ignoring, events.Info);
    }

    [TestMethod]
    [DataRow(false, DisplayName = "directly to the origin")]
    [DataRow(true, DisplayName = "through a -p tunnel")]
    public async Task ExecuteAsync_PriorKnowledgeToAnHttpOrigin_SpeaksHttp2FromTheFirstByte(bool tunnelled)
    {
        TurnTakingConnection connection = new(int.MaxValue, OkResponse);
        RecordingTransferEvents events = new();
        HttpRequestOptions options = tunnelled ? PriorKnowledge(HttpProxy) with { ProxyTunnel = true } : PriorKnowledge(null);
        Diagnostics.Arrange("tunnelled", tunnelled);

        TransferResult result = await ExecuteAsync(connection, new MemoryStream(), events, options);

        // The scripted peer answers HTTP/1.1 where HTTP/2 wants SETTINGS: exit 16, as measured through a tunnel.
        Diagnostics.Act("exit code and info lines", $"{result.ExitCode}: {string.Join(" | ", events.Info)}");
        Assert.AreEqual(CurlExitCode.Http2, result.ExitCode);
        StringAssert.StartsWith(connection.Written, Http2Preface, StringComparison.Ordinal);
        Assert.Contains("using HTTP/2", events.Info);
        Assert.DoesNotContain(Ignoring, events.Info);
    }

    private static ProxyEndpoint HttpProxy => new(ProxyKind.Http, "127.0.0.1", 18652, null);

    private static HttpRequestOptions PriorKnowledge(ProxyEndpoint? proxy) =>
        new() { Version = HttpVersionPreference.Http2PriorKnowledge, ForwardProxy = proxy, UserAgent = "curl/8.18.0" };

    private static Task<TransferResult> ExecuteAsync(IConnection connection, Stream output, ITransferEvents events, HttpRequestOptions options) =>
        new HttpProtocolHandler(QueueConnector.For(connection), new SilentAuthenticator())
            .ExecuteAsync(Context(output, events, options))
            .AsTask();

    private static TransferContext Context(Stream output, ITransferEvents events, HttpRequestOptions options) => new()
    {
        Url = CurlUrl.Parse("http://a/"),
        Output = output,
        Events = events,
        Http = options,
    };
}
