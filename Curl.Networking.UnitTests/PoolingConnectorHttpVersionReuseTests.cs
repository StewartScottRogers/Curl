using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Networking;

/// <summary>
/// Pins that a <see cref="PoolingConnector" /> takes an <c>http</c> or <c>https</c> connection
/// another connector over the same <see cref="ConnectionCache" /> left only when the version it
/// speaks is one of its <see cref="PoolingConnector.ReusableHttpVersions" />, as curl 8.22.0
/// does across <c>-:</c>/<c>--next</c> option groups (ADR-1483, BL-6115).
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
