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

    // A refused CONNECT sends no request, yet its challenges replace the ones kept before.
    [TestMethod]
    [DataRow("Digest new", "Digest new")]
    [DataRow(null, "Digest old")]
    public void AuthenticationKeptAfter_AConnectThatSentNoRequest_KeepsItsNewerProxyChallenges(string? refused, string expected)
    {
        TransferReport report = new()
        {
            FailedBeforeRequest = true,
            ProxyChallengesLeftUnanswered = refused is null ? null : new UnansweredProxyChallenges("p", 80, [refused]),
        };
        KeptHttpAuthentication before = new() { ProxyChallenges = new UnansweredProxyChallenges("p", 80, ["Digest old"]) };

        KeptHttpAuthentication after = ManagedEasyTransfer.AuthenticationKeptAfter(TransferResult.Success(0) with { Report = report }, before);

        Assert.AreEqual(expected, after.ProxyChallenges!.Challenges.Single());
    }

    private static EasyOptions Through(string proxy) => new() { Proxy = new() { Proxy = proxy } };
}
