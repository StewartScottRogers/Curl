using Curl.Api.Options;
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
    [DataRow("a:b", "p", 1, "c:d", true, true)]
    [DataRow("x:b", "p", 1, "c:d", false, true)]
    [DataRow("a:b", "q", 1, "c:d", true, false)]
    [DataRow("a:b", "p", 2, "c:d", true, false)]
    [DataRow("a:b", "p", 1, "x:d", true, false)]
    public void ForCredentialsOf_NextPerformsOptions_KeepsOnlyTheAnswersOfUnchangedCredentials(string user, string proxy, int port, string proxyUser, bool keepsServers, bool keepsProxys)
    {
        KeptHttpAuthentication next = Kept.SetUpWith(OptionsOf("a:b", "p", 1, "c:d")).ForCredentialsOf(OptionsOf(user, proxy, port, proxyUser));

        Assert.AreEqual(keepsServers ? "Digest kept" : null, next.DigestAuthorization);
        Assert.AreEqual(keepsProxys ? "Digest proxy" : null, next.ProxyDigestAuthorization);
    }

    private static EasyOptions OptionsOf(string user, string proxy, int port, string proxyUser) => new()
    {
        Authentication = new() { UserPassword = user, ProxyUserPassword = proxyUser },
        Proxy = new() { Proxy = proxy, ProxyPort = port },
    };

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
