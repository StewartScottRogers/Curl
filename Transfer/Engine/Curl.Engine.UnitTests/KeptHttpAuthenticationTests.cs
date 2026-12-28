using Curl.Protocol.Abstractions;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Engine.UnitTests;

/// <summary>
/// Pins what an easy handle keeps of its HTTP authentication from one perform to the next, each <c>--retry</c> attempt included
/// (BL-7518, ADR-2022).
/// </summary>
[TestClass]
public sealed class KeptHttpAuthenticationTests
{
    private static readonly KeptHttpAuthentication Kept = new()
    {
        DigestChallenges = ["Digest a"],
        DigestStaysAvailable = true,
        SchemePicked = HttpAuthSchemes.Digest,
        DigestAuthorization = "Digest kept",
        ProxyDigestAuthorization = "Digest proxy",
    };

    [TestMethod]
    public void ApplyTo_KeptState_GivesItToTheFirstRequest()
    {
        HttpRequestOptions options = Kept.ApplyTo(new HttpRequestOptions());

        CollectionAssert.AreEqual(new[] { "Digest a" }, options.KeptDigestChallenges.ToArray());
        Assert.IsTrue(options.DigestStaysAvailable);
        Assert.AreEqual(HttpAuthSchemes.Digest, options.AuthSchemePicked);
        Assert.AreEqual("Digest kept", options.KeptDigestAuthorization);
        Assert.AreEqual("Digest proxy", options.KeptProxyDigestAuthorization);
    }

    [TestMethod]
    public void ForAnotherOrigin_KeptState_KeepsOnlyTheSchemeAndTheProxysAnswer()
    {
        KeptHttpAuthentication other = Kept.ForAnotherOrigin();

        Assert.IsEmpty(other.DigestChallenges);
        Assert.IsFalse(other.DigestStaysAvailable);
        Assert.IsNull(other.DigestAuthorization);
        Assert.AreEqual(HttpAuthSchemes.Digest, other.SchemePicked);
        Assert.AreEqual("Digest proxy", other.ProxyDigestAuthorization);
    }

    [TestMethod]
    public void AuthenticationKeptAfter_NoResultOrNoReport_KeepsTheEarlierAnswers()
    {
        KeptHttpAuthentication aborted = ManagedEasyTransfer.AuthenticationKeptAfter(null, Kept);
        KeptHttpAuthentication unreported = ManagedEasyTransfer.AuthenticationKeptAfter(TransferResult.Success(0) with { Report = null }, Kept);

        foreach (KeptHttpAuthentication after in new[] { aborted, unreported })
        {
            Assert.AreEqual("Digest kept", after.DigestAuthorization);
            Assert.AreEqual("Digest proxy", after.ProxyDigestAuthorization);
            Assert.AreEqual(HttpAuthSchemes.Digest, after.SchemePicked);
        }
    }

    [TestMethod]
    public void AuthenticationKeptAfter_AnswersSent_KeepsThem()
    {
        TransferReport report = new() { DigestAuthorizationSent = "Digest sent", ProxyDigestAuthorizationSent = "Digest proxy sent" };

        KeptHttpAuthentication after = ManagedEasyTransfer.AuthenticationKeptAfter(TransferResult.Success(0) with { Report = report }, KeptHttpAuthentication.None);

        Assert.AreEqual("Digest sent", after.DigestAuthorization);
        Assert.AreEqual("Digest proxy sent", after.ProxyDigestAuthorization);
    }
}
