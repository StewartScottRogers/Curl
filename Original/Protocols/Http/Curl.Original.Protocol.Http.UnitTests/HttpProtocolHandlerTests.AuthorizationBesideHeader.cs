using System.Net;
using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Original.Protocol.Http;

/// <content>
/// Pins what curl 8.21.0 sends when an <c>-H</c> value names <c>Authorization</c> beside
/// <c>-u</c> (measured with <c>Record-CurlExchange.ps1</c>, BL-986 Notes): its own Digest or
/// NTLM value straight after <c>Host</c> and the <c>-H</c> one in the custom headers' place,
/// but no Basic value at all.
/// </content>
public sealed partial class HttpProtocolHandlerTests
{
    private const string AuthorizationHeaderRequest = "GET /a HTTP/1.1\r\nHost: 127.0.0.1:18183\r\nUser-Agent: curl/8.24.0\r\nAccept: */*\r\nAuthorization: x\r\n\r\n";

    /// <summary>
    /// Measured: <c>curl --digest -u u:p -H "Authorization: x"</c> against a Digest 401 sends
    /// only <c>Authorization: x</c> first, then its Digest value and <c>Authorization: x</c>.
    /// </summary>
    [TestMethod]
    public async Task ExecuteAsync_DigestWithAnAuthorizationHeader_SendsTheDigestValueBesideIt()
    {
        foreach (int chunkSize in ChunkSizes)
        {
            TurnTakingConnection connection = new(chunkSize, ChallengeHead + "nope", OkHead + "ok");
            ScriptedAuthenticator authenticator = new(null, DigestValue);
            HttpRequestOptions options = new() { Headers = ["Authorization: x"] };
            Diagnostics.Arrange("url, chunk size, headers", $"{AuthUrl}, {chunkSize}, Authorization: x");

            TransferResult result = await new HttpProtocolHandler(QueueConnector.For(connection), authenticator).ExecuteAsync(AuthContext(new MemoryStream(), options: options));

            WriteResult(result);
            Diagnostics.Assert("exit code", CurlExitCode.Ok, result.ExitCode);
            Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, $"Chunk size {chunkSize}");
            Diagnostics.Diff(
                "connection written",
                AuthorizationHeaderRequest
                + "GET /a HTTP/1.1\r\nHost: 127.0.0.1:18183\r\nAuthorization: " + DigestValue + "\r\nUser-Agent: curl/8.24.0\r\nAccept: */*\r\nAuthorization: x\r\n\r\n",
                connection.Written);
            Assert.AreEqual(
                AuthorizationHeaderRequest
                + "GET /a HTTP/1.1\r\nHost: 127.0.0.1:18183\r\nAuthorization: " + DigestValue + "\r\nUser-Agent: curl/8.24.0\r\nAccept: */*\r\nAuthorization: x\r\n\r\n",
                connection.Written,
                $"Chunk size {chunkSize}");
        }
    }

    /// <summary>
    /// Measured: <c>curl --ntlm -u u:p -H "Authorization: x"</c> sends its NTLM type-1 and
    /// type-3 values each before <c>Authorization: x</c>.
    /// </summary>
    [TestMethod]
    public async Task ExecuteAsync_NtlmWithAnAuthorizationHeader_SendsTheNtlmValueBesideIt()
    {
        foreach (int chunkSize in ChunkSizes)
        {
            TurnTakingConnection connection = new(chunkSize, NtlmChallengeHead + "nope", OkHead + "ok");
            HandshakeAuthenticator authenticator = new("NTLM T1", ["NTLM T3"]);
            TransferContext context = new()
            {
                Url = CurlUrl.Parse(AuthUrl),
                Output = new MemoryStream(),
                Credentials = new NetworkCredential("u", "p"),
                Http = new HttpRequestOptions { AuthSchemes = HttpAuthSchemes.Ntlm, Headers = ["Authorization: x"] },
            };
            Diagnostics.Arrange("url, chunk size, headers", $"{AuthUrl}, {chunkSize}, Authorization: x");

            TransferResult result = await new HttpProtocolHandler(QueueConnector.For(connection), authenticator).ExecuteAsync(context);

            WriteResult(result);
            Diagnostics.Assert("exit code", CurlExitCode.Ok, result.ExitCode);
            Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, $"Chunk size {chunkSize}");
            Diagnostics.Diff(
                "connection written",
                "GET /a HTTP/1.1\r\nHost: 127.0.0.1:18183\r\nAuthorization: NTLM T1\r\nUser-Agent: curl/8.24.0\r\nAccept: */*\r\nAuthorization: x\r\n\r\n"
                + "GET /a HTTP/1.1\r\nHost: 127.0.0.1:18183\r\nAuthorization: NTLM T3\r\nUser-Agent: curl/8.24.0\r\nAccept: */*\r\nAuthorization: x\r\n\r\n",
                connection.Written);
            Assert.AreEqual(
                "GET /a HTTP/1.1\r\nHost: 127.0.0.1:18183\r\nAuthorization: NTLM T1\r\nUser-Agent: curl/8.24.0\r\nAccept: */*\r\nAuthorization: x\r\n\r\n"
                + "GET /a HTTP/1.1\r\nHost: 127.0.0.1:18183\r\nAuthorization: NTLM T3\r\nUser-Agent: curl/8.24.0\r\nAccept: */*\r\nAuthorization: x\r\n\r\n",
                connection.Written,
                $"Chunk size {chunkSize}");
        }
    }

    /// <summary>
    /// Measured (BL-954 Notes): <c>curl -u u:p -H "Authorization: x"</c> sends only
    /// <c>Authorization: x</c>; the Basic value is dropped.
    /// </summary>
    [TestMethod]
    public async Task ExecuteAsync_BasicWithAnAuthorizationHeader_SendsOnlyTheHeader()
    {
        foreach (int chunkSize in ChunkSizes)
        {
            TurnTakingConnection connection = new(chunkSize, OkHead + "ok");
            ScriptedAuthenticator authenticator = new("Basic dTpw", null);
            HttpRequestOptions options = new() { Headers = ["Authorization: x"] };
            Diagnostics.Arrange("url, chunk size, headers", $"{AuthUrl}, {chunkSize}, Authorization: x");

            TransferResult result = await new HttpProtocolHandler(QueueConnector.For(connection), authenticator).ExecuteAsync(AuthContext(new MemoryStream(), options: options));

            WriteResult(result);
            Diagnostics.Assert("exit code", CurlExitCode.Ok, result.ExitCode);
            Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, $"Chunk size {chunkSize}");
            Diagnostics.Diff("connection written", AuthorizationHeaderRequest, connection.Written);
            Assert.AreEqual(AuthorizationHeaderRequest, connection.Written, $"Chunk size {chunkSize}");
        }
    }

    /// <summary>
    /// Measured (BL-6999 Notes): <c>curl --negotiate -u u:p -H "Authorization: x"</c>, or
    /// <c>-H "Authorization:"</c>, makes no token, names no Negotiate in <c>-v</c> and ends on the
    /// <c>401</c> after one request.
    /// </summary>
    [TestMethod]
    [DataRow("Authorization: x", "Authorization: x\r\n")]
    [DataRow("Authorization:", "")]
    public async Task ExecuteAsync_NegotiateWithAnAuthorizationHeader_SendsNoTokenAndAsksOnce(string header, string sentLine)
    {
        TurnTakingConnection connection = new(65536, NegotiateDenied, NegotiateDenied);
        ScriptedAuthenticator authenticator = new("Negotiate T1", "Negotiate T2");
        RecordingTransferEvents events = new();

        TransferResult result = await new HttpProtocolHandler(QueueConnector.For(connection), authenticator)
            .ExecuteAsync(NegotiateBesideHeaderContext(HttpAuthSchemes.Negotiate, header, events));

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(BesideHeaderRequest(sentLine), connection.Written);
        Assert.IsTrue(authenticator.Calls.All(call => call.Challenges.Count > 0), "no token is made before the challenge");
        Assert.IsFalse(events.Events.Any(line => line.Contains("Server auth using", StringComparison.Ordinal)));
    }

    /// <summary>
    /// Measured (BL-6999 Notes): <c>curl --anyauth -u u:p -H "Authorization: x"</c> against a
    /// <c>401 Negotiate</c> sends the request again, with the <c>-H</c> value and no token.
    /// </summary>
    [TestMethod]
    public async Task ExecuteAsync_AnyAuthNegotiateWithAnAuthorizationHeader_SendsItAgainWithoutAToken()
    {
        TurnTakingConnection connection = new(65536, NegotiateDenied, NegotiateDenied, NegotiateDenied);
        HandshakeAnswerAuthenticator authenticator = new("Negotiate T1");
        RecordingTransferEvents events = new();

        TransferResult result = await new HttpProtocolHandler(QueueConnector.For(connection), authenticator)
            .ExecuteAsync(NegotiateBesideHeaderContext(HttpAuthSchemes.Any, "Authorization: x", events));

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(BesideHeaderRequest("Authorization: x\r\n") + BesideHeaderRequest("Authorization: x\r\n"), connection.Written);
        Assert.IsFalse(events.Events.Any(line => line.Contains("Server auth using", StringComparison.Ordinal)));
    }

    private static string BesideHeaderRequest(string sentLine) =>
        "GET /a HTTP/1.1\r\nHost: 127.0.0.1:18183\r\nUser-Agent: curl/8.24.0\r\nAccept: */*\r\n" + sentLine + "\r\n";

    private static TransferContext NegotiateBesideHeaderContext(HttpAuthSchemes schemes, string header, ITransferEvents events) => new()
    {
        Url = CurlUrl.Parse(AuthUrl),
        Output = new MemoryStream(),
        Credentials = new NetworkCredential("u", "p"),
        Http = new HttpRequestOptions { AuthSchemes = schemes, Headers = [header] },
        Events = events,
    };

    /// <summary>Gives no value before a challenge, <paramref name="answer" /> to a challenge and nothing to continue with.</summary>
    private sealed class HandshakeAnswerAuthenticator(string answer) : IHttpAuthenticator
    {
        public string? CreateAuthorization(HttpAuthRequest request, IReadOnlyList<string> challenges) =>
            challenges.Count == 0 ? null : answer;
    }
}
