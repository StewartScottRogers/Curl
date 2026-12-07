using System.Text;
using Curl.Authentication;
using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Original.Protocol.Http;

/// <content>
/// Pins the HTTP handler's half of STD-327 (BL-6480): a redirect hop that may not be sent the
/// transfer's credentials arrives from <c>RedirectFollower</c> with no server authentication scheme
/// and no credential, and then no Negotiate context is made and no <c>Authorization</c> is sent, so
/// no token made from the ambient Kerberos ticket cache or SSPI - with <c>--delegation always</c>,
/// one carrying the forwarded TGT - reaches the other host, even when it challenges with
/// <c>Negotiate</c>. A hop <c>--location-trusted</c> sends credentials to keeps Negotiate and the
/// <c>-u :</c> credential, and is sent the token, delegation and all, as curl sends it.
/// </content>
public sealed partial class HttpProtocolHandlerTests
{
    private const string WithheldHopRequest =
        "GET /a HTTP/1.1\r\nHost: 127.0.0.1:18183\r\nUser-Agent: curl/8.23.0\r\nAccept: */*\r\n\r\n";

    [TestMethod]
    [DataRow(SecurityDelegation.None, DisplayName = "(1), (3), (4) without --delegation")]
    [DataRow(SecurityDelegation.Always, DisplayName = "(2) --delegation always")]
    public async Task ExecuteAsync_HopWithheldFromServerAuthentication_AsksForNoTokenAndEndsOnTheNegotiateChallenge(SecurityDelegation delegation)
    {
        TurnTakingConnection connection = new(65536, NegotiateChallengeHead(string.Empty) + "nope");
        ScriptedTokenSource tokens = new(new SecurityContextStep(SecurityContextStatus.Completed, [1, 2, 3]));
        MemoryStream output = new();

        TransferResult result = await DelegatingNegotiateHandler(QueueConnector.For(connection), tokens, delegation)
            .ExecuteAsync(HopContext(output, HttpAuthSchemes.None, credentials: null));

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(WithheldHopRequest, connection.Written);
        Assert.AreEqual("nope", Latin1(output.ToArray()));
        Assert.AreEqual(401, result.Report!.ResponseCode);
        Assert.AreEqual(0, tokens.ContextsMade);
    }

    [TestMethod]
    public async Task ExecuteAsync_HopUnderLocationTrusted_SendsTheDelegatingNegotiateToken()
    {
        TurnTakingConnection connection = new(65536, OkHead + "ok");
        ScriptedTokenSource tokens = new(new SecurityContextStep(SecurityContextStatus.Completed, [1, 2, 3]));
        MemoryStream output = new();

        await DelegatingNegotiateHandler(QueueConnector.For(connection), tokens, SecurityDelegation.Always)
            .ExecuteAsync(HopContext(output, HttpAuthSchemes.Negotiate, new System.Net.NetworkCredential(string.Empty, string.Empty)));

        Assert.AreEqual(NegotiateRequest("AQID"), connection.Written);
        Assert.AreEqual("ok", Latin1(output.ToArray()));
        Assert.AreEqual(SecurityDelegation.Always, tokens.Requests.Single().Delegation);
    }

    [TestMethod]
    public async Task ExecuteAsync_HopStillAllowingNegotiateWithoutCredentials_SendsAnAmbientToken()
    {
        // The leak STD-327 found: Negotiate alone is tried before any challenge from the ambient
        // credentials, credential or not, which is why the hop must arrive with no scheme at all.
        TurnTakingConnection connection = new(65536, OkHead + "ok");
        ScriptedTokenSource tokens = new(new SecurityContextStep(SecurityContextStatus.Completed, [1, 2, 3]));
        MemoryStream output = new();

        await NegotiateHandler(QueueConnector.For(connection), tokens).ExecuteAsync(HopContext(output, HttpAuthSchemes.Negotiate, credentials: null));

        Assert.AreEqual(NegotiateRequest("AQID"), connection.Written);
        Assert.AreEqual(1, tokens.ContextsMade);
    }

    [TestMethod]
    public void StartsWithAnEmptyUser_HopWithheldFromServerAuthentication_IsFalseOnWindowsWithServiceName()
    {
        // The Schannel build's NTLM from the default Windows credentials needs NTLM the one scheme allowed.
        HttpRequestOptions withheld = new() { AuthSchemes = HttpAuthSchemes.None, ServiceName = "HTTP" };

        Assert.IsFalse(HttpProtocolHandler.StartsWithAnEmptyUser(withheld, onWindows: true));
    }

    private static TransferContext HopContext(Stream output, HttpAuthSchemes schemes, System.Net.NetworkCredential? credentials) =>
        new() { Url = CurlUrl.Parse(AuthUrl), Output = output, Credentials = credentials, Http = new HttpRequestOptions { AuthSchemes = schemes } };

    private static HttpProtocolHandler DelegatingNegotiateHandler(QueueConnector connector, ScriptedTokenSource tokens, SecurityDelegation delegation) =>
        new(
            connector,
            new RankedHttpAuthenticator(
                new BasicAndBearerAuthenticator(Encoding.UTF8),
                new DigestAuthenticator(Encoding.UTF8, () => "0"),
                new NegotiateHttpAuthenticator(tokens, new NegotiateOptions(null, null, delegation)),
                new NtlmHttpAuthenticator(tokens, matchesSspiBuild: false)));
}
