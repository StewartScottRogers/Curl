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

    [TestMethod]
    public async Task ExecuteAsync_PriorKnowledgeProxyDigestRetry_GoesOutOnASecondConnectionAsMeasured()
    {
        TurnTakingConnection first = new(int.MaxValue, DigestChallenge, OkResponse);
        TurnTakingConnection second = new(int.MaxValue, OkResponse);
        QueueConnector connector = new(
            ConnectResult.Connected(first, null, connectionNumber: 0),
            ConnectResult.Connected(second, null, connectionNumber: 1));
        MemoryStream output = new();
        RecordingTransferEvents events = new();
        ScriptedAuthenticator authenticator = new(null, "Digest username=\"u\"");

        TransferResult result = await new HttpProtocolHandler(connector, authenticator)
            .ExecuteAsync(Context(output, events, PriorKnowledge(HttpProxy)));

        Diagnostics.Act("info lines", string.Join(" | ", events.Info));
        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual("hi", System.Text.Encoding.ASCII.GetString(output.ToArray()));
        Assert.HasCount(2, connector.Targets);
        Assert.AreEqual(ForwardedRequest, first.Written);
        Assert.Contains("Proxy-Authorization: Digest username=\"u\"\r\n", second.Written);
        int leftIntact = events.Info.IndexOf("Connection #0 to host 127.0.0.1:18652 left intact");
        Assert.IsGreaterThanOrEqualTo(0, leftIntact);
        Assert.AreEqual("Issue another request to this URL: 'http://a/'", events.Info[leftIntact + 1]);
        int ignoringAgain = events.Info.IndexOf(Ignoring, leftIntact);
        Assert.IsGreaterThan(leftIntact, ignoringAgain);
        Assert.AreEqual("using HTTP/1.x", events.Info[ignoringAgain + 1]);
        Assert.AreEqual(2, events.Info.Count(line => line == Ignoring));
    }

    [TestMethod]
    [DataRow(true, DisplayName = "--proxy-ntlm")]
    [DataRow(false, DisplayName = "--ntlm through a proxy")]
    public async Task ExecuteAsync_PriorKnowledgeNtlmThroughAForwardingProxy_SendsType1AgainOnTheNewConnection(bool toProxy)
    {
        string header = toProxy ? "Proxy-Authorization: " : "Authorization: ";
        string challenge = toProxy
            ? "HTTP/1.1 407 No\r\nProxy-Authenticate: " + NtlmType2Challenge + "\r\nContent-Length: 0\r\n\r\n"
            : "HTTP/1.1 401 No\r\nWWW-Authenticate: " + NtlmType2Challenge + "\r\nContent-Length: 0\r\n\r\n";
        TurnTakingConnection first = new(int.MaxValue, challenge);
        TurnTakingConnection second = new(int.MaxValue, OkResponse);
        QueueConnector connector = QueueConnector.For(first, second);
        OneSideNtlmAuthenticator authenticator = new(toProxy);
        Diagnostics.Arrange("to the proxy", toProxy);

        TransferResult result = await new HttpProtocolHandler(connector, authenticator)
            .ExecuteAsync(Context(new MemoryStream(), new RecordingTransferEvents(), PriorKnowledge(HttpProxy)));

        Diagnostics.Act("requests written", $"{first.Written} | {second.Written}");
        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.HasCount(2, connector.Targets);
        Assert.Contains(header + NtlmType1 + "\r\n", first.Written);
        Assert.AreEqual(first.Written, second.Written);
        Assert.AreEqual(0, authenticator.Continuations);
    }

    [TestMethod]
    public async Task ExecuteAsync_PriorKnowledgeNtlm401ThatClosesTheConnection_EndsTheTransfer()
    {
        QueueConnector connector = QueueConnector.For(new TurnTakingConnection(
            int.MaxValue,
            "HTTP/1.1 401 No\r\nWWW-Authenticate: " + NtlmType2Challenge + "\r\nConnection: close\r\nContent-Length: 0\r\n\r\n"));
        OneSideNtlmAuthenticator authenticator = new(answersProxy: false);

        TransferResult result = await new HttpProtocolHandler(connector, authenticator)
            .ExecuteAsync(Context(new MemoryStream(), new RecordingTransferEvents(), PriorKnowledge(HttpProxy)));

        Diagnostics.Act("exit code and connects", $"{result.ExitCode}, {connector.Targets.Count}");
        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.HasCount(1, connector.Targets);
        Assert.AreEqual(0, authenticator.Continuations);
    }

    [TestMethod]
    public async Task ExecuteAsync_ForwardingProxyDigestRetryWithoutPriorKnowledge_GoesOnTheSameConnection()
    {
        TurnTakingConnection connection = new(int.MaxValue, DigestChallenge, OkResponse);
        QueueConnector connector = QueueConnector.For(connection);

        TransferResult result = await new HttpProtocolHandler(connector, new ScriptedAuthenticator(null, "Digest username=\"u\""))
            .ExecuteAsync(Context(new MemoryStream(), new RecordingTransferEvents(), new HttpRequestOptions { ForwardProxy = HttpProxy }));

        Diagnostics.Act("requests written", connection.Written);
        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.HasCount(1, connector.Targets);
        Assert.Contains("Proxy-Authorization: Digest username=\"u\"\r\n", connection.Written);
    }

    private const string DigestChallenge = "HTTP/1.1 407 No\r\nProxy-Authenticate: Digest realm=\"r\", nonce=\"abc\", qop=\"auth\"\r\nContent-Length: 0\r\n\r\n";

    private const string NtlmType1 = "NTLM TlRMTVNTUAABAAAAl4II4gAAAAAAAAAAAAAAAAAAAAAKAPRlAAAADw==";

    private const string NtlmType2Challenge = "NTLM TlRMTVNTUAACAAAAAAAAADAAAAABAgAAASNFZ4mrze8AAAAAAAAAAAAAAAAwAAAA";

    /// <summary>Answers one side, the proxy or the origin, with NTLM's Type 1 first and counts the continuations asked for; the other with nothing.</summary>
    private sealed class OneSideNtlmAuthenticator(bool answersProxy) : IHttpAuthenticator
    {
        public int Continuations { get; private set; }

        public string? CreateAuthorization(HttpAuthRequest request, IReadOnlyList<string> challenges) =>
            request.IsProxy == answersProxy && challenges.Count == 0 ? NtlmType1 : null;

        public ValueTask<string?> ContinueAuthorizationAsync(HttpAuthRequest request, string sentAuthorization, bool sentBeforeAnyChallenge, IReadOnlyList<string> challenges, CancellationToken cancellationToken)
        {
            Continuations++;
            return ValueTask.FromResult<string?>(null);
        }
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
