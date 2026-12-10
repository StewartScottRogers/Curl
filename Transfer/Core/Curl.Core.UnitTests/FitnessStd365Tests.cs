using Curl.Protocol.Abstractions;

namespace Curl.Core;

/// <summary>Pins that NO_PROXY and --noproxy are matched against the punycode form of an IDN host (BL-6551, STD-365).</summary>
[TestClass]
public sealed class FitnessStd365Tests
{
    private const string Proxy = "http://127.0.0.1:47051";

    private static bool GoesViaProxy(string url, string noProxy)
    {
        ProxySelector selector = new(name => name == "ALL_PROXY" ? Proxy : null);
        Assert.IsTrue(selector.TrySelect(CurlUrl.Parse(url), null, ProxyKind.Http, noProxy, out ProxyEndpoint? proxy, out _));
        return proxy is not null;
    }

    [TestMethod]
    public void TrySelect_PunycodeEntryForIdnHost_ConnectsDirectly()
    {
        Assert.IsFalse(GoesViaProxy("http://bücher.example/x", "xn--bcher-kva.example"));
    }

    [TestMethod]
    public void TrySelect_UnicodeEntryForIdnHost_StillUsesProxy()
    {
        Assert.IsTrue(GoesViaProxy("http://bücher.example/x", "bücher.example"));
    }
}
