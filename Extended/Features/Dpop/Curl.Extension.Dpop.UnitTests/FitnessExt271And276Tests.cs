using System.Security.Cryptography;
using System.Text;
using Curl.Extension.Abstractions.Transfer;

namespace Curl.Extension.Dpop.UnitTests;

/// <summary>
/// Fitness findings EXT-271 and EXT-276 (BL-7200, ADR-1832): a proof names the HTTP request that carries it, and a
/// refusal is retried only when it demands a nonce (RFC 9449 §8, §9).
/// </summary>
[TestClass]
public sealed class FitnessExt271And276Tests
{
    private string _directory = null!;
    private string _keyFile = null!;

    [TestInitialize]
    public void WriteKey()
    {
        _directory = Directory.CreateTempSubdirectory("dpop-").FullName;
        _keyFile = Path.Combine(_directory, "key.pem");
        using var ecdsa = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        File.WriteAllText(_keyFile, ecdsa.ExportECPrivateKeyPem());
    }

    [TestCleanup]
    public void DeleteDirectory() => Directory.Delete(_directory, recursive: true);

    [TestMethod]
    [DataRow("mcp://127.0.0.1:81/m", true, "POST", "http://127.0.0.1:81/m")]
    [DataRow("mcps://a.example:443/m", false, "POST", "https://a.example/m")]
    [DataRow("signalr://127.0.0.1:81/hub", false, "POST", "http://127.0.0.1:81/hub/negotiate")]
    [DataRow("signalrs://a.example/", true, "POST", "https://a.example/negotiate")]
    [DataRow("socketio://127.0.0.1:81/", true, "GET", "http://127.0.0.1:81/socket.io/")]
    [DataRow("socketios://a.example/chat?x=1", false, "GET", "https://a.example/socket.io/")]
    [DataRow("ws://127.0.0.1:81/w", false, "GET", "http://127.0.0.1:81/w")]
    [DataRow("wss://a.example:443/w", true, "GET", "https://a.example/w")]
    [DataRow("ws://a.example:443/w", false, "GET", "http://a.example:443/w")]
    [DataRow("mqtt5+ws://a.example:80/topic", true, "GET", "http://a.example/mqtt")]
    [DataRow("webtransport://a.example/wt", true, "CONNECT", "https://a.example/wt")]
    public async Task ExecuteAsync_ASchemeCarriedByHttp_ProvesTheHttpRequestsMethodAndTarget_Rfc9449Section4Point2(string url, bool postData, string method, string target)
    {
        var requests = await SendAsync(url, postData, Answer(200));

        var claims = DpopProofTests.Decode(ProofOf(requests[0]).Split('.')[1]);
        Assert.AreEqual(method, claims.GetProperty("htm").GetString());
        Assert.AreEqual(target, claims.GetProperty("htu").GetString());
    }

    [TestMethod]
    public void MethodOf_AWebSocketUpgrade_IsCustomMethodOrHeadUnderNoBody()
    {
        var custom = new TransferContext { Url = CurlUrl.Parse("ws://a/"), Output = Stream.Null, Http = new HttpRequestOptions { CustomMethod = "PATCH" } };
        var head = new TransferContext { Url = CurlUrl.Parse("wss://a/"), Output = Stream.Null, NoBody = true, Http = new HttpRequestOptions() };

        Assert.AreEqual("PATCH", DpopTransferHook.MethodOf(custom));
        Assert.AreEqual("HEAD", DpopTransferHook.MethodOf(head));
    }

    [TestMethod]
    [DataRow(400, null, "bad request", DisplayName = "400, not JSON")]
    [DataRow(400, null, "{\"error\":\"invalid_request\"}", DisplayName = "400, another error")]
    [DataRow(400, null, "{\"error\":7}", DisplayName = "400, error not a string")]
    [DataRow(400, null, "[\"use_dpop_nonce\"]", DisplayName = "400, not an object")]
    [DataRow(400, null, "{}", DisplayName = "400, no error")]
    [DataRow(401, null, "{\"error\":\"use_dpop_nonce\"}", DisplayName = "401, no challenge")]
    [DataRow(401, "DPoP error=\"invalid_token\"", "", DisplayName = "401, another error")]
    [DataRow(403, "DPoP error=\"use_dpop_nonce\"", "{\"error\":\"use_dpop_nonce\"}", DisplayName = "403")]
    public async Task ExecuteAsync_ARefusalThatBringsANonceWithoutDemandingIt_IsSentOnce_Rfc9449Sections8And9(int code, string? challenge, string body)
    {
        var requests = await SendAsync("http://a.example/bad", true, Answer(code, challenge, body), Answer(200));

        Assert.HasCount(1, requests);
    }

    [TestMethod]
    [DataRow(400, null, "{\"error\":\"use_dpop_nonce\"}")]
    [DataRow(401, "DPoP error=\"use_dpop_nonce\", error_description=\"nonce\"", "")]
    [DataRow(401, "Bearer, DPoP error=use_dpop_nonce", "")]
    public async Task ExecuteAsync_ARefusalThatDemandsANonce_IsSentAgainOnce_Rfc9449Sections8And9(int code, string? challenge, string body)
    {
        var requests = await SendAsync("http://a.example/r", true, Answer(code, challenge, body), Answer(200));

        Assert.HasCount(2, requests);
    }

    private async Task<List<ITransferContext>> SendAsync(string url, bool postData, params (int Code, string? Challenge, string Body)[] answers)
    {
        var requests = new List<ITransferContext>();
        var context = new TransferContext
        {
            Url = CurlUrl.Parse(url),
            Output = new MemoryStream(),
            PostData = postData ? "a=1"u8.ToArray() : (ReadOnlyMemory<byte>?)null,
            Http = new HttpRequestOptions(),
        };

        await new DpopTransferHook(_keyFile).ExecuteAsync(context, async request =>
        {
            var (code, challenge, body) = answers[requests.Count];
            requests.Add(request);
            await request.Output.WriteAsync(Encoding.UTF8.GetBytes(body));
            List<KeyValuePair<string, string>> headers = [new("DPoP-Nonce", "n-" + requests.Count)];
            if (challenge is not null)
            {
                headers.Add(new("WWW-Authenticate", challenge));
            }

            return TransferResult.Success(body.Length) with { Report = new TransferReport { ResponseCode = code, ResponseHeaders = headers } };
        });

        return requests;
    }

    private static (int Code, string? Challenge, string Body) Answer(int code, string? challenge = null, string body = "") => (code, challenge, body);

    private static string ProofOf(ITransferContext request) => request.Http!.Headers.Single(header => header.StartsWith("DPoP: ", StringComparison.Ordinal))[6..];
}
