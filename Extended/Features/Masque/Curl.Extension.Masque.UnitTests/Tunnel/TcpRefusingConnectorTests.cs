using Curl.Protocol.Abstractions;

namespace Curl.Extension.Masque.Tunnel;

/// <summary>EXT-269 (BL-7161, ADR-1813): under <c>--masque</c> a transfer opens QUIC through the proxy or nothing at all.</summary>
[TestClass]
public sealed class TcpRefusingConnectorTests
{
    private static readonly ConnectTarget Direct = new("quic.example", 443, true) { PoolScheme = "https" };

    private static readonly ConnectTarget Proxied = Direct with { Proxy = new ProxyEndpoint(ProxyKind.Http, "proxy.example", 3128, null) };

    private const string ProxyRefusal = "--masque cannot be combined with the proxy proxy.example:3128, so quic.example port 443 is not connected to; give --noproxy or leave one out";

    [TestMethod]
    public async Task ConnectAsync_RefusesWithExitSevenBeforeOpeningAnything()
    {
        CurlConnector curl = new();

        ConnectResult result = await new TcpRefusingConnector(curl).ConnectAsync(Direct, CancellationToken.None);

        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode);
        Assert.AreEqual("--masque carries only UDP, such as HTTP/3, so no TCP connection to quic.example port 443 is opened", result.ErrorMessage);
        Assert.IsTrue(result.IsRefusedBeforeOpening);
        Assert.IsEmpty(curl.Asked);
    }

    [TestMethod]
    public async Task ConnectMultiplexed_WithoutAnotherProxy_GoesThroughCurlsConnector()
    {
        CurlConnector curl = new();
        TcpRefusingConnector connector = new(curl);

        MultiplexedConnectResult connect = await connector.ConnectMultiplexedAsync(Direct, CancellationToken.None);
        ConnectResult session = await connector.ConnectMultiplexedSessionAsync(Direct, NoSession, CancellationToken.None);

        Assert.AreEqual(CurlConnector.Answer, connect.ErrorMessage);
        Assert.AreEqual(CurlConnector.Answer, session.ErrorMessage);
        CollectionAssert.AreEqual(new[] { Direct, Direct }, curl.Asked);
    }

    [TestMethod]
    public async Task ConnectMultiplexed_WithAnotherProxy_IsRefusedSoTheMasqueProxyIsNotReplaced()
    {
        CurlConnector curl = new();
        TcpRefusingConnector connector = new(curl);

        MultiplexedConnectResult connect = await connector.ConnectMultiplexedAsync(Proxied, CancellationToken.None);
        ConnectResult session = await connector.ConnectMultiplexedSessionAsync(Proxied, NoSession, CancellationToken.None);

        Assert.AreEqual((CurlExitCode.CouldntConnect, ProxyRefusal), (connect.ExitCode, connect.ErrorMessage));
        Assert.AreEqual((CurlExitCode.CouldntConnect, ProxyRefusal), (session.ExitCode, session.ErrorMessage));
        Assert.IsEmpty(curl.Asked);
    }

    [TestMethod]
    public void HttpOverTlsApplicationProtocols_AreCurls() =>
        CollectionAssert.AreEqual(new[] { "h2", "http/1.1" }, new TcpRefusingConnector(new CurlConnector()).HttpOverTlsApplicationProtocols.ToArray());

    private static IConnection NoSession(IMultiplexedConnection connection) => throw new AssertFailedException("no connection opens");

    /// <summary>Stands in for curl's connector: records every target it is asked for and opens none.</summary>
    private sealed class CurlConnector : IConnector
    {
        public const string Answer = "curl's connector answered";

        public List<ConnectTarget> Asked { get; } = [];

        public IReadOnlyList<string> HttpOverTlsApplicationProtocols => ["h2", "http/1.1"];

        public ValueTask<ConnectResult> ConnectAsync(ConnectTarget target, CancellationToken cancellationToken)
        {
            Asked.Add(target);
            return ValueTask.FromResult(ConnectResult.Failed(CurlExitCode.CouldntConnect, Answer));
        }

        public ValueTask<MultiplexedConnectResult> ConnectMultiplexedAsync(ConnectTarget target, CancellationToken cancellationToken)
        {
            Asked.Add(target);
            return ValueTask.FromResult(MultiplexedConnectResult.Failed(CurlExitCode.CouldntConnect, Answer));
        }
    }
}
