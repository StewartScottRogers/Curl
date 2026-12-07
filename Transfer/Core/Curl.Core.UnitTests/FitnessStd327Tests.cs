using System.Net;
using Curl.Protocol.Abstractions;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Core;

/// <summary>
/// Pins STD-327 (BL-6480): after <c>--negotiate -u : -L</c> follows a redirect to another host,
/// another port or another scheme without <c>--location-trusted</c>, the hop is handed no server
/// authentication scheme, none picked and no credential, so the HTTP handler sends it no
/// <c>Authorization</c> - not even a Negotiate token made from the ambient Kerberos ticket cache
/// or SSPI, which with <c>--delegation always</c> would carry the user's forwarded TGT. A hop to
/// the first URL's origin, any hop under <c>--location-trusted</c>, and a hop whose own URL brings
/// credentials keep the schemes, as curl's <c>Curl_auth_allowed_to_host</c> gate does.
/// </summary>
[TestClass]
public sealed class FitnessStd327Tests
{
    private const string Start = "http://web.test.local:29090/redir";

    [TestMethod]
    [DataRow("http://evil.test.local:29091/chal", DisplayName = "(1) another host and port")]
    [DataRow("http://web.test.local:29091/chal", DisplayName = "(3) the same host, another port")]
    [DataRow("http://evil.test.local:29090/plain", DisplayName = "(4) another host, the same port")]
    [DataRow("https://web.test.local:29090/chal", DisplayName = "another scheme")]
    public async Task FollowAsync_NegotiateToAnotherOrigin_HandsTheHopNoSchemeAndNoCredential(string target)
    {
        HopRecorder handler = new(target);

        await FollowAsync(handler, trusted: false);

        ITransferContext hop = handler.Contexts[1];
        Assert.AreEqual(HttpAuthSchemes.None, hop.Http!.AuthSchemes);
        Assert.AreEqual(HttpAuthSchemes.None, hop.Http.AuthSchemePicked);
        Assert.IsNull(hop.Credentials);
    }

    [TestMethod]
    public async Task FollowAsync_NegotiateToAnotherOriginUnderLocationTrusted_KeepsTheSchemeAndTheCredential()
    {
        HopRecorder handler = new("http://evil.test.local:29091/chal");

        await FollowAsync(handler, trusted: true);

        ITransferContext hop = handler.Contexts[1];
        Assert.AreEqual(HttpAuthSchemes.Negotiate, hop.Http!.AuthSchemes);
        Assert.AreEqual(HttpAuthSchemes.Negotiate, hop.Http.AuthSchemePicked);
        Assert.IsNotNull(hop.Credentials);
    }

    [TestMethod]
    public async Task FollowAsync_NegotiateToTheSameOrigin_KeepsTheSchemeAndTheCredential()
    {
        HopRecorder handler = new("http://web.test.local:29090/chal");

        await FollowAsync(handler, trusted: false);

        ITransferContext hop = handler.Contexts[1];
        Assert.AreEqual(HttpAuthSchemes.Negotiate, hop.Http!.AuthSchemes);
        Assert.IsNotNull(hop.Credentials);
    }

    [TestMethod]
    public async Task FollowAsync_ToAnotherOriginWhoseUrlBringsCredentials_KeepsTheSchemes()
    {
        // Credentials written in the target URL belong to it, so its hop authenticates with them (BL-814).
        HopRecorder handler = new("http://c:d@evil.test.local:29091/chal");

        await FollowAsync(handler, trusted: false);

        ITransferContext hop = handler.Contexts[1];
        Assert.AreEqual(HttpAuthSchemes.Negotiate, hop.Http!.AuthSchemes);
        Assert.AreEqual("c", hop.Credentials!.UserName);
    }

    [TestMethod]
    public async Task FollowAsync_BackToTheFirstOriginAfterAnotherHost_GetsTheSchemeAgain()
    {
        HopRecorder handler = new("http://evil.test.local:29091/chal", "http://web.test.local:29090/back");

        await FollowAsync(handler, trusted: false);

        Assert.AreEqual(HttpAuthSchemes.None, handler.Contexts[1].Http!.AuthSchemes);
        Assert.AreEqual(HttpAuthSchemes.Negotiate, handler.Contexts[2].Http!.AuthSchemes);
        Assert.IsNotNull(handler.Contexts[2].Credentials);
    }

    [TestMethod]
    public async Task FollowAsync_NtlmToAnotherHostWithoutCredentials_HandsTheHopNoScheme()
    {
        // NTLM from the default Windows credentials (--service-name with --ntlm on Windows) is ambient too.
        HopRecorder handler = new("http://evil.test.local:29091/chal");

        await FollowAsync(handler, trusted: false, HttpAuthSchemes.Ntlm, credentials: null);

        Assert.AreEqual(HttpAuthSchemes.None, handler.Contexts[1].Http!.AuthSchemes);
    }

    private static Task<TransferResult> FollowAsync(HopRecorder handler, bool trusted, HttpAuthSchemes schemes = HttpAuthSchemes.Negotiate, NetworkCredential? credentials = null) =>
        new RedirectFollower(new ProtocolDispatcher([handler]))
            .FollowAsync(
                new TransferContext
                {
                    Url = CurlUrl.Parse(Start),
                    Output = Stream.Null,
                    Credentials = schemes == HttpAuthSchemes.Negotiate ? new NetworkCredential(string.Empty, string.Empty) : credentials,
                    Http = new HttpRequestOptions { FollowRedirects = true, AuthSchemes = schemes },
                    TimeProvider = TimeProvider.System,
                },
                new RedirectPolicy { LocationTrusted = trusted })
            .AsTask();

    /// <summary>
    /// Serves http and https: each call but the last redirects to the next of
    /// <paramref name="locations" />, reporting that the server picked Negotiate, and the last
    /// answers 200; every hop's context is recorded.
    /// </summary>
    private sealed class HopRecorder(params string[] locations) : IProtocolHandler
    {
        public List<ITransferContext> Contexts { get; } = [];

        public IReadOnlyCollection<string> SupportedSchemes => ["http", "https"];

        public ValueTask<TransferResult> ExecuteAsync(ITransferContext context)
        {
            Contexts.Add(context);
            int call = Contexts.Count - 1;
            return ValueTask.FromResult(call < locations.Length
                ? TransferResult.Success(0) with { Report = new TransferReport { ResponseCode = 302, RedirectUrl = locations[call], AuthSchemePicked = HttpAuthSchemes.Negotiate } }
                : TransferResult.Success(0) with { Report = new TransferReport { ResponseCode = 200 } });
        }
    }
}
