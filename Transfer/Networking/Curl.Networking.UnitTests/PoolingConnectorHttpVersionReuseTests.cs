using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Networking;

/// <summary>
/// Pins that a <see cref="PoolingConnector" /> takes an <c>http</c> or <c>https</c> connection
/// another connector over the same <see cref="ConnectionCache" /> left only when the version it
/// speaks is one of its <see cref="PoolingConnector.ReusableHttpVersions" />, as curl 8.22.0
/// does across <c>-:</c>/<c>--next</c> option groups (ADR-1491, BL-6115).
/// </summary>
[TestClass]
public sealed class PoolingConnectorHttpVersionReuseTests
{
    private readonly ManualTimeProvider _time = new();
    private readonly FakeConnector _inner = new();

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    [DataRow(ReusableHttpVersions.Any, ReusableHttpVersions.Http1, null, true)]
    [DataRow(ReusableHttpVersions.Http1, ReusableHttpVersions.Any, null, true)]
    [DataRow(ReusableHttpVersions.Any, ReusableHttpVersions.Http2, null, false)]
    [DataRow(ReusableHttpVersions.Http2, ReusableHttpVersions.Any, null, true)]
    [DataRow(ReusableHttpVersions.Http2, ReusableHttpVersions.Http1, null, false)]
    [DataRow(ReusableHttpVersions.Any, ReusableHttpVersions.Http1, "http/1.1", true)]
    [DataRow(ReusableHttpVersions.Any, ReusableHttpVersions.Http1, "h2", false)]
    [DataRow(ReusableHttpVersions.Any, ReusableHttpVersions.Http2, "h2", true)]
    public async Task ConnectAsync_ForAConnectionAnotherConnectorLeft_ReusesItOnlyWhenItsVersionIsAllowed(
        ReusableHttpVersions earlier,
        ReusableHttpVersions later,
        string? applicationProtocol,
        bool reuses)
    {
        var cache = new ConnectionCache(_time);
        _inner.ApplicationProtocol = applicationProtocol;
        await ReturnToCacheAsync(Pool(cache, earlier), Target("http"), session: null);

        ConnectResult result = await Pool(cache, later).ConnectAsync(Target("http"), CancellationToken.None);

        Diagnostics.Assert("reused", reuses, result.IsReused);
        Assert.AreEqual(reuses, result.IsReused);
    }

    [TestMethod]
    [DataRow(null, false)]
    [DataRow("http/1.1", false)]
    [DataRow("h2", true)]
    public async Task ConnectAsync_ForAnIdleConnectionWithInputPending_ReusesItOnlyWhenItMultiplexes(string? applicationProtocol, bool reuses)
    {
        // curl 8.24.0 Curl_cpool_conn_seems_healthy: input pending is unhealthy unless the connection multiplexes.
        var cache = new ConnectionCache(_time);
        _inner.ApplicationProtocol = applicationProtocol;
        await ReturnToCacheAsync(Pool(cache, ReusableHttpVersions.Any), Target("http"), session: null);
        _inner.Opened[0].HasInputPending = true;

        ConnectResult result = await Pool(cache, ReusableHttpVersions.Any).ConnectAsync(Target("http"), CancellationToken.None);

        Diagnostics.Assert("reused", reuses, result.IsReused);
        Assert.AreEqual(reuses, result.IsReused);
    }

    [TestMethod]
    [DataRow("http", null, ReusableHttpVersions.Http1, true)]
    [DataRow("http", 100, ReusableHttpVersions.Http1, false)]
    [DataRow("https", 0, ReusableHttpVersions.Http1, false)]
    [DataRow("http", 100, ReusableHttpVersions.Any, true)]
    [DataRow("ftp", null, ReusableHttpVersions.Http2, true)]
    public async Task ConnectAsync_ForAConnectionHoldingASession_JudgesAnHttpOneByWhetherItMultiplexes(
        string scheme,
        int? concurrentTransferLimit,
        ReusableHttpVersions later,
        bool reuses)
    {
        var cache = new ConnectionCache(_time);
        await ReturnToCacheAsync(Pool(cache, ReusableHttpVersions.Any), Target(scheme), new LimitedSession(concurrentTransferLimit));

        ConnectResult result = await Pool(cache, later).ConnectAsync(Target(scheme), CancellationToken.None);

        Diagnostics.Assert("reused", reuses, result.IsReused);
        Assert.AreEqual(reuses, result.IsReused);
    }

    [TestMethod]
    [DataRow(ReusableHttpVersions.Any, true)]
    [DataRow(ReusableHttpVersions.Http1, false)]
    public async Task ConnectAsync_ForAMultiplexedConnectionInUse_SharesItOnlyWhenHttp2IsAllowed(
        ReusableHttpVersions later,
        bool shares)
    {
        var cache = new ConnectionCache(_time);
        _inner.ApplicationProtocol = "h2";
        ConnectResult first = await Pool(cache, ReusableHttpVersions.Any).ConnectAsync(Target("https"), CancellationToken.None);
        first.Connection!.TryHoldSession(new LimitedSession(100));

        ConnectResult second = await Pool(cache, later).ConnectAsync(Target("https"), CancellationToken.None);

        Diagnostics.Assert("shared", shares, second.IsReused);
        Assert.AreEqual(shares, second.IsReused);
    }

    // curl 8.18.0 (nghttp2 build), measured with Record-CurlExchange.ps1 against a loopback proxy:
    // `-x http://127.0.0.1:P --http2-prior-knowledge http://a/ --next -x ... --http1.1 http://a/` with
    // -w '%{num_connects} %{conn_id}' prints [1 0] then [0 0]; -v says `Ignoring HTTP/2 prior knowledge
    // due to proxy`, sends HTTP/1.1, then `Reusing existing http: connection with proxy 127.0.0.1`.
    // A second --http2-prior-knowledge transfer instead prints [1 1]: it does not take that connection.
    [TestMethod]
    [DataRow(true, false, ReusableHttpVersions.Http1, true)]
    [DataRow(false, true, ReusableHttpVersions.Http1, true)]
    [DataRow(true, false, ReusableHttpVersions.Http2, false)]
    public async Task ConnectAsync_ForAProxyConnectionAPriorKnowledgeConnectorOpened_JudgesItAsHttpOne(
        bool isForwardProxy,
        bool isTunnelled,
        ReusableHttpVersions later,
        bool reuses)
    {
        var cache = new ConnectionCache(_time);
        ConnectTarget target = Target("http") with
        {
            IsForwardProxy = isForwardProxy,
            Proxy = isTunnelled ? new ProxyEndpoint(ProxyKind.Http, "proxy.example", 3128, null) : null,
        };
        await ReturnToCacheAsync(Pool(cache, ReusableHttpVersions.Http2), target, session: null);

        ConnectResult result = await Pool(cache, later).ConnectAsync(target, CancellationToken.None);

        Diagnostics.Assert("reused", reuses, result.IsReused);
        Assert.AreEqual(reuses, result.IsReused);
    }

    [TestMethod]
    [DataRow("https", null)]
    [DataRow("https", "http/1.1")]
    [DataRow("http", "http/1.1")]
    public async Task ConnectAsync_ForAPriorKnowledgeConnectionThatDidNotAgreeH2_CarriesItForAnHttpOneConnector(
        string scheme,
        string? applicationProtocol)
    {
        var cache = new ConnectionCache(_time);
        _inner.ApplicationProtocol = applicationProtocol;
        await ReturnToCacheAsync(Pool(cache, ReusableHttpVersions.Http2), Target(scheme), session: null);

        ConnectResult result = await Pool(cache, ReusableHttpVersions.Http1).ConnectAsync(Target(scheme), CancellationToken.None);

        Diagnostics.Assert("reused", true, result.IsReused);
        Assert.IsTrue(result.IsReused);
    }

    [TestMethod]
    public void Over_KeepsTheReusableHttpVersions()
    {
        PoolingConnector pool = Pool(new ConnectionCache(_time), ReusableHttpVersions.Http1);

        PoolingConnector over = pool.Over(new FakeConnector());

        Diagnostics.Assert("versions", ReusableHttpVersions.Http1, over.ReusableHttpVersions);
        Assert.AreEqual(ReusableHttpVersions.Http1, over.ReusableHttpVersions);
    }

    private static async Task ReturnToCacheAsync(PoolingConnector connector, ConnectTarget target, IConnectionSession? session)
    {
        ConnectResult result = await connector.ConnectAsync(target, CancellationToken.None);
        if (session is not null)
        {
            result.Connection!.TryHoldSession(session);
        }

        result.Connection!.MarkReusable();
        await result.Connection.DisposeAsync();
    }

    private static ConnectTarget Target(string scheme) =>
        new("origin.example", 80, scheme == "https") { PoolScheme = scheme };

    private PoolingConnector Pool(ConnectionCache cache, ReusableHttpVersions versions) =>
        new(_inner, cache, configuration: null) { ReusableHttpVersions = versions };

    private sealed class LimitedSession(int? limit) : IConnectionSession
    {
        public int? ConcurrentTransferLimit => limit;

        public ValueTask ShutDownAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;
    }
}
