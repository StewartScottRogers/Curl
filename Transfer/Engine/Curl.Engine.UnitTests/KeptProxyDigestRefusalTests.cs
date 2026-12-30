using Curl.Api.Options;
using Curl.Protocol.Abstractions;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Engine.UnitTests;

/// <summary>Pins that a proxy's refusal of a Digest answer is kept for that proxy and login alone (BL-7609).</summary>
[TestClass]
public sealed class KeptProxyDigestRefusalTests
{
    [TestMethod]
    [DataRow("p", true)]
    [DataRow("q", false)]
    public void ForCredentialsOf_RefusedProxy_KeepsTheRefusalForItsOwnProxyAlone(string nextProxy, bool kept)
    {
        KeptHttpAuthentication state = new KeptHttpAuthentication { ProxyDigestStaysAvailable = true }.SetUpWith(Through("p"));

        HttpRequestOptions options = state.ForCredentialsOf(Through(nextProxy)).ApplyTo(new HttpRequestOptions());

        Assert.AreEqual(kept, options.ProxyDigestStaysAvailable);
    }

    [TestMethod]
    public void AuthenticationKeptAfter_AReportOfARefusingProxy_KeepsIt()
    {
        TransferResult result = TransferResult.Success(0) with { Report = new TransferReport { ProxyDigestStaysAvailable = true } };

        Assert.IsTrue(ManagedEasyTransfer.AuthenticationKeptAfter(result, new KeptHttpAuthentication()).ProxyDigestStaysAvailable);
    }

    private static EasyOptions Through(string proxy) => new() { Proxy = new() { Proxy = proxy } };
}
