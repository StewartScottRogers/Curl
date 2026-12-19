using System.Diagnostics.CodeAnalysis;
using Curl.Extension.Abstractions.Connection;

namespace Curl.Extension.Abstractions.Transfer;

public sealed partial class TransferHookingProtocolHandlerTests
{
    private static readonly ProxyEndpoint TransferProxy = new(ProxyKind.Http, "127.0.0.1", 3128, null);

    private static readonly ProxyEndpoint EndpointProxy = new(ProxyKind.Http, "127.0.0.1", 8443, null);

    // EXT-220 (ADR-1662): the host's choice of proxy for a hook's own endpoint reaches every hook, also when the services are copied.
    [TestMethod]
    public async Task ExecuteAsync_WithAHookHoldingADpopKey_LendsTheEndpointProxySelectorToTheOtherHooks()
    {
        EndpointProxySelector selector = EndpointProxySelection.Always(EndpointProxy);
        TransferHookServices services = new(UnusedTransferHookServices.Create().Connector, UnusedTransferHookServices.Create().Listener) { EndpointProxySelector = selector };
        TokenHook hook = new();

        await new TransferHooks([hook, new KeyHoldingHook()], services).Around(new HeaderRecordingHandler()).ExecuteAsync(ContextWith(new MemoryStream(), null, null));

        Assert.AreSame(selector, hook.Services!.EndpointProxySelector);
    }

    [TestMethod]
    public void EndpointProxySelectorFor_AHostSelector_ChoosesByTheEndpointNotTheTransfersProxy()
    {
        TransferHookServices unused = UnusedTransferHookServices.Create();
        TransferHookServices services = new(unused.Connector, unused.Listener) { EndpointProxySelector = ChooseForHttpsOnly };

        EndpointProxySelector selector = services.EndpointProxySelectorFor(new TransferContext { Url = CurlUrl.Parse("http://example.test/"), Output = Stream.Null, Proxy = TransferProxy });

        Assert.IsTrue(selector(new Uri("https://tok.example/token"), out ProxyEndpoint? https, out _));
        Assert.IsTrue(selector(new Uri("http://otel.example/v1/traces"), out ProxyEndpoint? http, out _));
        Assert.AreEqual(EndpointProxy, https);
        Assert.IsNull(http);
    }

    [TestMethod]
    public void EndpointProxySelectorFor_NoHostSelector_ChoosesTheTransfersProxyForEveryEndpoint()
    {
        TransferHookServices services = UnusedTransferHookServices.Create();

        EndpointProxySelector selector = services.EndpointProxySelectorFor(new TransferContext { Url = CurlUrl.Parse("http://example.test/"), Output = Stream.Null, Proxy = TransferProxy });

        Assert.IsTrue(selector(new Uri("https://tok.example/token"), out ProxyEndpoint? proxy, out TransferResult? failure));
        Assert.AreEqual(TransferProxy, proxy);
        Assert.IsNull(failure);
    }

    [TestMethod]
    public void EndpointProxySelectorFor_NoContext_Throws() =>
        Assert.ThrowsExactly<ArgumentNullException>(() => UnusedTransferHookServices.Create().EndpointProxySelectorFor(null!));

    private static bool ChooseForHttpsOnly(Uri endpoint, out ProxyEndpoint? proxy, [NotNullWhen(false)] out TransferResult? failure)
    {
        proxy = endpoint.Scheme == Uri.UriSchemeHttps ? EndpointProxy : null;
        failure = null;
        return true;
    }
}
