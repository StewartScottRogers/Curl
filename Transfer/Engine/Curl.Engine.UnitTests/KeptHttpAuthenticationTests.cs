using Curl.Api.Options;
using Curl.Protocol.Abstractions;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Engine.UnitTests;

/// <summary>
/// Pins what an easy handle keeps of its HTTP authentication from one perform to the next, each <c>--retry</c> attempt included
/// (BL-7518, BL-7542, ADR-2024).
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
        ProxySchemePicked = HttpAuthSchemes.Basic,
        HoldsDigestNonce = true,
        HoldsProxyDigestNonce = true,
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
        Assert.AreEqual(HttpAuthSchemes.Basic, options.ProxyAuthSchemePicked);
        Assert.IsTrue(options.HoldsDigestNonce);
        Assert.IsTrue(options.HoldsProxyDigestNonce);
    }

    [TestMethod]
    public void ForAnotherOrigin_KeptState_KeepsOnlyTheSchemeAndTheProxysState()
    {
        KeptHttpAuthentication other = Kept.ForAnotherOrigin();

        Assert.IsEmpty(other.DigestChallenges);
        Assert.IsFalse(other.DigestStaysAvailable);
        Assert.IsNull(other.DigestAuthorization);
        Assert.AreEqual(HttpAuthSchemes.Digest, other.SchemePicked);
        Assert.AreEqual("Digest proxy", other.ProxyDigestAuthorization);
        Assert.IsFalse(other.HoldsDigestNonce);
        Assert.IsTrue(other.HoldsProxyDigestNonce);
        Assert.AreEqual(HttpAuthSchemes.Basic, other.ProxySchemePicked);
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
        Assert.AreEqual(keepsServers, next.HoldsDigestNonce);
        Assert.AreEqual(keepsProxys, next.HoldsProxyDigestNonce);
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
            Assert.AreEqual(HttpAuthSchemes.Basic, after.ProxySchemePicked);
            Assert.IsTrue(after.HoldsDigestNonce);
            Assert.IsTrue(after.HoldsProxyDigestNonce);
        }
    }

    [TestMethod]
    public void AuthenticationKeptAfter_FailedConnect_KeepsTheLast401sChallenges()
    {
        TransferReport report = new() { FailedBeforeRequest = true, AuthSchemePicked = HttpAuthSchemes.Digest, HoldsDigestNonce = true, DigestStaysAvailable = true };

        KeptHttpAuthentication after = ManagedEasyTransfer.AuthenticationKeptAfter(TransferResult.Success(0) with { Report = report }, Kept);

        CollectionAssert.AreEqual(new[] { "Digest a" }, after.DigestChallenges.ToArray());
        Assert.IsNull(after.DigestAuthorization);
        Assert.AreEqual(HttpAuthSchemes.Digest, after.SchemePicked);
        Assert.IsTrue(after.HoldsDigestNonce);
        Assert.IsTrue(after.DigestStaysAvailable);
    }

    [TestMethod]
    public void AuthenticationKeptAfter_ReconnectForTheAnswerRefused_KeepsTheChallengesLeftUnanswered()
    {
        TransferReport report = new() { ChallengesLeftUnanswered = ["Digest b"] };

        KeptHttpAuthentication after = ManagedEasyTransfer.AuthenticationKeptAfter(TransferResult.Success(0) with { Report = report }, Kept);

        CollectionAssert.AreEqual(new[] { "Digest b" }, after.DigestChallenges.ToArray());
        Assert.IsNull(after.DigestAuthorization);
    }

    [TestMethod]
    public void AuthenticationKeptAfter_ProxyChallengesLeftUnanswered_StayForThatProxyAndItsCredentialsOnly()
    {
        UnansweredProxyChallenges unanswered = new("proxy", 8080, ["Digest p"]);
        EasyOptions options = OptionsOf("u:p", "http://proxy:8080", 8080, "p:p");

        KeptHttpAuthentication after = ManagedEasyTransfer.AuthenticationKeptAfter(TransferResult.Success(0) with { Report = new TransferReport { ProxyChallengesLeftUnanswered = unanswered } }, Kept).SetUpWith(options);
        KeptHttpAuthentication unsent = ManagedEasyTransfer.AuthenticationKeptAfter(TransferResult.Success(0) with { Report = new TransferReport { FailedBeforeRequest = true } }, after);

        Assert.AreSame(unanswered, unsent.ProxyChallenges);
        Assert.AreSame(unanswered, after.ForCredentialsOf(options).ProxyChallenges);
        Assert.AreSame(unanswered, after.ForCredentialsOf(options).ApplyTo(new()).KeptProxyChallenges);
        options = OptionsOf("u:p", "http://other:8080", 8080, "p:p");
        Assert.IsNull(after.ForCredentialsOf(options).ProxyChallenges);
        Assert.IsNull(ManagedEasyTransfer.AuthenticationKeptAfter(TransferResult.Success(0) with { Report = new TransferReport() }, after).ProxyChallenges);
    }

    [TestMethod]
    [DataRow(true, "Digest sent", "Digest sent")]
    [DataRow(false, "Digest sent", null)]
    [DataRow(true, null, null)]
    public void AuthenticationKeptAfter_FinalDigest401_KeepsTheSentAnswerOnlyWhenItsNonceStays(bool keepsSentAnswer, string? sent, string? keptAnswer)
    {
        TransferReport report = new()
        {
            ResponseCode = 401,
            ResponseHeaders = [new("WWW-Authenticate", "Digest b")],
            DigestAuthorizationSent = sent,
            KeepsSentDigestAnswer = keepsSentAnswer,
        };

        KeptHttpAuthentication after = ManagedEasyTransfer.AuthenticationKeptAfter(TransferResult.Success(0) with { Report = report }, Kept);

        Assert.AreEqual(keptAnswer, after.DigestAuthorization);
        CollectionAssert.AreEqual(keptAnswer is null ? ["Digest b"] : Array.Empty<string>(), after.DigestChallenges.ToArray());
    }

    [TestMethod]
    public void AuthenticationKeptAfter_AnswersSent_KeepsThem()
    {
        TransferReport report = new() { DigestAuthorizationSent = "Digest sent", ProxyDigestAuthorizationSent = "Digest proxy sent", ProxyAuthSchemePicked = HttpAuthSchemes.Digest, HoldsDigestNonce = true, HoldsProxyDigestNonce = true };

        KeptHttpAuthentication after = ManagedEasyTransfer.AuthenticationKeptAfter(TransferResult.Success(0) with { Report = report }, KeptHttpAuthentication.None);

        Assert.AreEqual("Digest sent", after.DigestAuthorization);
        Assert.AreEqual("Digest proxy sent", after.ProxyDigestAuthorization);
        Assert.AreEqual(HttpAuthSchemes.Digest, after.ProxySchemePicked);
        Assert.IsTrue(after.HoldsDigestNonce);
        Assert.IsTrue(after.HoldsProxyDigestNonce);
    }
}
