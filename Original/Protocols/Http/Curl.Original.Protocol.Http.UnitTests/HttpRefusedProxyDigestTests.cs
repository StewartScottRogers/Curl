using System.Net;
using System.Text.RegularExpressions;
using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Pins what a forward proxy's refused Digest answer leaves for the handle's next transfer on each platform's curl 8.24.0,
/// and that a refused kept answer is sent once more (BL-7609).
/// </summary>
[TestClass]
public sealed class HttpRefusedProxyDigestTests
{
    // curl's Windows (SSPI) build keeps the answer's nonce and counts on; its Linux build takes the refusing 407's nonce.
    [TestMethod]
    [DataRow(true, "a1", "Digest a2", null)]
    [DataRow(false, "a1", null, "Digest nonce=b")]
    public async Task ExecuteAsync_RefusedProxyDigestAnswer_LeavesThePlatformsNonce(bool keepsNonce, string sent, string? keptAnswer, string? keptChallenge)
    {
        (TransferReport report, string[] nonces) = await RunAsync(keepsNonce, new HttpRequestOptions(), Refusal("a"), Refusal("b"));

        CollectionAssert.AreEqual(new[] { sent }, nonces);
        Assert.IsTrue(report.ProxyDigestStaysAvailable);
        Assert.AreEqual(keptAnswer is null ? null : "Digest a1", report.ProxyDigestAuthorizationSent);
        Assert.AreEqual(keptChallenge, report.ProxyChallengesLeftUnanswered?.Challenges.Single());
        Assert.AreEqual(keptChallenge is null ? null : "proxy:8080", report.ProxyChallengesLeftUnanswered is { } left ? $"{left.Host}:{left.Port}" : null);
    }

    // The next transfer of a refused handle: the kept answer, refused, goes once more on the same nonce, on both platforms.
    [TestMethod]
    [DataRow(true, "Digest a1", null, "a2 a3")]
    [DataRow(false, null, "Digest nonce=b", "b1 b2")]
    public async Task ExecuteAsync_KeptProxyAnswerRefusedAfterARefusal_IsSentOnceMore(bool keepsNonce, string? keptAnswer, string? keptChallenge, string expected)
    {
        HttpRequestOptions options = new()
        {
            KeptProxyDigestAuthorization = keptAnswer,
            KeptProxyChallenges = keptChallenge is null ? null : new UnansweredProxyChallenges("proxy", 8080, [keptChallenge]),
            HoldsProxyDigestNonce = true,
            ProxyDigestStaysAvailable = true,
        };

        (TransferReport report, string[] nonces) = await RunAsync(keepsNonce, options, Refusal("c"), Refusal("d"));

        CollectionAssert.AreEqual(expected.Split(' '), nonces);
        Assert.AreEqual(keepsNonce ? null : "Digest nonce=d", report.ProxyChallengesLeftUnanswered?.Challenges.Single());
    }

    [TestMethod]
    public async Task ExecuteAsync_KeptProxyAnswerRefusedAfterASuccess_IsNotSentAgain()
    {
        HttpRequestOptions options = new() { KeptProxyDigestAuthorization = "Digest a1", HoldsProxyDigestNonce = true };

        (TransferReport report, string[] nonces) = await RunAsync(true, options, Refusal("c"), Refusal("d"));

        CollectionAssert.AreEqual(new[] { "a2" }, nonces);
        Assert.IsTrue(report.ProxyDigestStaysAvailable);
    }

    [TestMethod]
    public async Task ExecuteAsync_KeptProxyAnswerMetByAStaleNonce_IsAnsweredWithTheNewOne()
    {
        HttpRequestOptions options = new() { KeptProxyDigestAuthorization = "Digest a1", HoldsProxyDigestNonce = true, ProxyDigestStaysAvailable = true };

        (_, string[] nonces) = await RunAsync(true, options, Refusal("c, stale=true"), "HTTP/1.1 200 OK\r\nContent-Length: 0\r\n\r\n");

        CollectionAssert.AreEqual(new[] { "a2", "c1" }, nonces);
    }

    // A refused CONNECT leaves what a refused forwarded request does.
    [TestMethod]
    [DataRow(true, "Digest nonce=b", "Digest a1", null)]
    [DataRow(false, "Digest nonce=b", null, "Digest nonce=b")]
    [DataRow(true, "Digest nonce=b, stale=true", null, "Digest nonce=b, stale=true")]
    public async Task ExecuteAsync_RefusedDigestTunnel_LeavesThePlatformsNonce(bool keepsNonce, string challenge, string? keptAnswer, string? keptChallenge)
    {
        (TransferReport report, _) = await RunTunnelAsync(keepsNonce, new HttpRequestOptions(), Refused("Digest a1", challenge));

        Assert.AreEqual(keptAnswer, report.ProxyDigestAuthorizationSent);
        Assert.AreEqual(keptChallenge, report.ProxyChallengesLeftUnanswered?.Challenges.Single());
        Assert.AreEqual(!challenge.Contains("stale", StringComparison.Ordinal), report.ProxyDigestStaysAvailable);
        Assert.IsTrue(report.HoldsProxyDigestNonce);
    }

    [TestMethod]
    [DataRow("Basic dTpw", "Digest nonce=b")]
    [DataRow("Digest a1", "Basic realm=r")]
    public async Task ExecuteAsync_TunnelRefusedWithoutADigestExchange_LeavesNoRefusal(string sent, string challenge)
    {
        (TransferReport report, _) = await RunTunnelAsync(true, new HttpRequestOptions(), Refused(sent, challenge));

        Assert.IsFalse(report.ProxyDigestStaysAvailable);
        Assert.IsNull(report.ProxyChallengesLeftUnanswered);
    }

    [TestMethod]
    [DataRow("proxy", 8080, 0, true, true)]
    [DataRow("other", 8080, 0, false, true)]
    [DataRow("proxy", 8081, 0, false, true)]
    [DataRow("proxy", 8080, 1, false, false)]
    public async Task ExecuteAsync_TunnelAfterARefusal_GivesTheConnectWhatTheHandleKept(string host, int port, int redirects, bool givesChallenges, bool givesAnswer)
    {
        HttpRequestOptions options = new()
        {
            KeptProxyDigestAuthorization = "Digest a1",
            KeptProxyChallenges = new UnansweredProxyChallenges(host, port, ["Digest nonce=b"]),
            ProxyDigestStaysAvailable = true,
            RedirectsFollowed = redirects,
        };

        (_, ConnectTarget target) = await RunTunnelAsync(true, options, Refused("Digest a2", "Digest nonce=c"));

        Assert.AreEqual(givesAnswer ? "Digest a1" : null, target.ProxyAuthorizationKept);
        Assert.AreEqual(givesAnswer, target.ProxyDigestStaysAvailable);
        Assert.AreEqual(givesChallenges ? 1 : 0, target.ProxyChallengesKept.Count);
    }

    // curl 8.24.0 answers a 407 whose reconnect was refused on the next transfer's first CONNECT, from a count of 1 (BL-7641).
    [TestMethod]
    [DataRow("Digest nonce=b", "Digest nonce=b")]
    [DataRow("NTLM TlRMTVNTUAAC", "NTLM")]
    public async Task ExecuteAsync_TunnelWhoseAnswerNeverLeft_LeavesTheChallengesAndNoAnswer(string challenge, string kept)
    {
        ConnectResult unanswered = ConnectResult.Failed(CurlExitCode.CouldntConnect, "Could not connect to server").WithProxyRefusingChallenges([challenge]);

        (TransferReport report, _) = await RunTunnelAsync(true, new HttpRequestOptions { KeptProxyDigestAuthorization = "Digest a1" }, unanswered);

        Assert.IsNull(report.ProxyDigestAuthorizationSent);
        UnansweredProxyChallenges left = report.ProxyChallengesLeftUnanswered!;
        Assert.AreEqual($"proxy:8080 {kept}", $"{left.Host}:{left.Port} {left.Challenges.Single()}");
    }

    // A connector given its proxy some other way than by the transfer's options leaves nothing to keep challenges for.
    [TestMethod]
    public async Task ExecuteAsync_UnansweredChallengesWithoutATransferProxy_LeavesNone()
    {
        ConnectResult unanswered = ConnectResult.Failed(CurlExitCode.CouldntConnect, "refused").WithProxyRefusingChallenges(["Digest nonce=b"]);
        TransferContext context = new() { Url = CurlUrl.Parse("http://example.com/"), Output = new MemoryStream() };

        TransferResult result = await new HttpProtocolHandler(new QueueConnector(unanswered), new CountingDigest(true)).ExecuteAsync(context);

        Assert.IsNull(result.Report!.ProxyChallengesLeftUnanswered);
    }

    private static ConnectResult Refused(string sent, string challenge) =>
        ConnectResult.Failed(CurlExitCode.CouldntConnect, "CONNECT tunnel failed, response 407")
            .WithProxyAuthorizationSent(sent)
            .WithProxyRefusingChallenges([challenge]);

    private static async Task<(TransferReport Report, ConnectTarget Target)> RunTunnelAsync(bool keepsNonce, HttpRequestOptions options, ConnectResult connect)
    {
        QueueConnector connector = new(connect);
        TransferContext context = new()
        {
            Url = CurlUrl.Parse("http://example.com/"),
            Output = new MemoryStream(),
            Http = options with { ForwardProxy = new ProxyEndpoint(ProxyKind.Http, "proxy", 8080, new NetworkCredential("u", "p")), ProxyTunnel = true },
        };

        TransferResult result = await new HttpProtocolHandler(connector, new CountingDigest(keepsNonce), proxyAuthSchemes: HttpAuthSchemes.Digest).ExecuteAsync(context);

        return (result.Report!, connector.Targets.Single());
    }

    private static string Refusal(string nonce) =>
        $"HTTP/1.1 407 Refused\r\nProxy-Authenticate: Digest nonce={nonce}\r\nContent-Length: 0\r\n\r\n";

    // The report, and the nonce and count of each Proxy-Authorization sent.
    private static async Task<(TransferReport Report, string[] Nonces)> RunAsync(bool keepsNonce, HttpRequestOptions options, params string[] responses)
    {
        TurnTakingConnection connection = new(65536, responses);
        TransferContext context = new()
        {
            Url = CurlUrl.Parse("http://example.com/"),
            Output = new MemoryStream(),
            Http = options with { ForwardProxy = new ProxyEndpoint(ProxyKind.Http, "proxy", 8080, new NetworkCredential("u", "p")) },
        };

        TransferResult result = await new HttpProtocolHandler(QueueConnector.For(connection), new CountingDigest(keepsNonce), proxyAuthSchemes: HttpAuthSchemes.Digest).ExecuteAsync(context);

        return (result.Report!, [.. Regex.Matches(connection.Written, @"Proxy-Authorization: Digest (\w+)").Select(match => match.Groups[1].Value)]);
    }

    // A Digest whose answer is its challenge's nonce and the count, which each repeat raises by one.
    private sealed class CountingDigest(bool keepsNonce) : IHttpAuthenticator
    {
        public bool KeepsNonceOfRefusedDigestAnswer => keepsNonce;

        public string? CreateAuthorization(HttpAuthRequest request, IReadOnlyList<string> challenges) =>
            challenges.Count == 0 ? null : $"Digest {Regex.Match(challenges[0], @"nonce=(\w+)").Groups[1].Value}1";

        public string RepeatAuthorization(HttpAuthRequest request, string sentAuthorization) =>
            sentAuthorization[..^1] + (char)(sentAuthorization[^1] + 1);
    }
}
