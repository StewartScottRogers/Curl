using Curl.Core;
using Curl.Extended.Protocol.WebTransport.Session;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.WebTransport;

/// <summary>
/// Checks that a WebTransport transfer never bypasses the proxy it was given (EXT-153, ADR-1546): through <c>-x</c> or
/// <c>ALL_PROXY</c> without <c>--masque</c> it fails with exit 97 before opening any channel, and through a datagram
/// connector that itself reaches targets through a proxy it goes on to dial.
/// </summary>
[TestClass]
public sealed class WebTransportProxyRefusalTests
{
    private static readonly ProxyEndpoint Proxy = new(ProxyKind.Http, "127.0.0.1", 27605, null);

    [TestMethod]
    public async Task ExecuteAsync_ThroughAProxyWithoutMasque_FailsWithExit97AndOpensNothing()
    {
        var connector = new FakeDatagramConnector(null);

        TransferResult result = await new WebTransportProtocolHandler(connector, null!).ExecuteAsync(Context());

        Assert.AreEqual(CurlExitCode.Proxy, result.ExitCode);
        Assert.AreEqual("webtransport:// cannot go through the proxy 127.0.0.1:27605: WebTransport runs over QUIC on UDP, which reaches a proxy only through --masque; give --masque, or --noproxy to connect directly", result.ErrorMessage);
        Assert.IsEmpty(connector.Opens);
    }

    [TestMethod]
    public async Task ExecuteAsync_ThroughAProxyWithAProxyDatagramConnector_DialsThroughIt()
    {
        var connector = new ProxyDatagramConnector();

        TransferResult result = await new WebTransportProtocolHandler(connector, null!).ExecuteAsync(Context());

        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode);
        Assert.AreEqual(1, connector.Opens);
    }

    private static TransferContext Context() => new()
    {
        Url = CurlUrl.Parse("webtransport://127.0.0.1:27443/ep1"),
        Output = new MemoryStream(),
        PostData = "GET hello.txt"u8.ToArray(),
        Proxy = Proxy,
    };

    /// <summary>A datagram connector that reaches targets through a proxy, as <c>--masque</c>'s does, and fails every open.</summary>
    private sealed class ProxyDatagramConnector : IProxyDatagramConnector
    {
        public int Opens { get; private set; }

        public bool ProxyResolvesHostNames => true;

        public ValueTask<DatagramOpenResult> OpenAsync(string host, int port, CancellationToken cancellationToken)
        {
            Opens++;
            return ValueTask.FromResult(DatagramOpenResult.Failed(CurlExitCode.CouldntConnect, "refused"));
        }
    }
}
