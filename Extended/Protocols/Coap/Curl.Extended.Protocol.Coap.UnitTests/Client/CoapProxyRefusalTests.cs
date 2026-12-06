using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Coap.Client;

/// <summary>
/// Checks that a CoAP transfer never bypasses the proxy it was given (EXT-153, ADR-1546): through <c>-x</c> or
/// <c>ALL_PROXY</c> without <c>--masque</c> it fails with exit 97 before opening any channel, and through a datagram
/// connector that itself reaches targets through a proxy it goes on.
/// </summary>
[TestClass]
public sealed class CoapProxyRefusalTests
{
    private static readonly ProxyEndpoint Proxy = new(ProxyKind.Http, "127.0.0.1", 27605, null);

    [TestMethod]
    [DataRow("coap://127.0.0.1:27683/", "coap")]
    [DataRow("coaps://127.0.0.1/", "coaps")]
    public async Task ExecuteAsync_ThroughAProxyWithoutMasque_FailsWithExit97AndOpensNothing(string url, string scheme)
    {
        var connector = new ScriptedDatagramConnector(DatagramOpenResult.Failed(CurlExitCode.CouldntConnect, "unused"));

        TransferResult result = await new CoapProtocolHandler(connector, length => new byte[length], null!).ExecuteAsync(Context(url));

        Assert.AreEqual(CurlExitCode.Proxy, result.ExitCode);
        Assert.AreEqual($"{scheme}:// cannot go through the proxy 127.0.0.1:27605: CoAP runs over UDP, which reaches a proxy only through --masque; give --masque, or --noproxy to connect directly", result.ErrorMessage);
        Assert.IsEmpty(connector.Opened);
    }

    [TestMethod]
    public async Task ExecuteAsync_ThroughAProxyWithAProxyDatagramConnector_OpensTheChannelThroughIt()
    {
        var connector = new ProxyDatagramConnector();

        TransferResult result = await new CoapProtocolHandler(connector, length => new byte[length], null!).ExecuteAsync(Context("coap://127.0.0.1:27683/"));

        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode);
        Assert.AreEqual(1, connector.Opens);
    }

    private static TransferContext Context(string url) => new()
    {
        Url = CurlUrl.Parse(url),
        Output = new MemoryStream(),
        Proxy = Proxy,
        TimeProvider = new ImmediateTimeProvider(),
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
