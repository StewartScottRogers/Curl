using System.Net;
using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Pins the <c>-v</c> lines after SSPI refuses a Digest challenge of a 401 or a forward proxy's 407
/// (BL-7147), measured on curl 8.24.0 (Windows): the response is finished and the request issued
/// again, on the same connection when it persists, the refusal then meets that request before it is
/// sent, and the connection it was made on is left intact.
/// </summary>
[TestClass]
public sealed class SspiRefusedDigestVerboseTests
{
    private const string Url = "http://127.0.0.1:18611/";

    private const string Refusal = "schannel: InitializeSecurityContext failed: SEC_E_QOP_NOT_SUPPORTED (0x8009030a)";

    [TestMethod]
    [DataRow(false, "WWW-Authenticate", "401 Unauthorized", "127.0.0.1:18611")]
    [DataRow(true, "Proxy-Authenticate", "407 Proxy Authentication Required", "127.0.0.1:18611")]
    public async Task ExecuteAsync_DigestRefusedOnAPersistentConnection_IssuesTheRequestAgainThenLeavesItIntact(bool proxy, string header, string status, string host)
    {
        string challenge = $"HTTP/1.1 {status}\r\n{header}: Digest realm=\"r\", nonce=\"n\", algorithm=BOGUS\r\nContent-Length: 5\r\n\r\nhello";
        TurnTakingConnection connection = new(65536, challenge);

        (TransferResult result, RecordingTransferEvents events) = await ExecuteAsync(proxy, QueueConnector.For(connection));

        Assert.AreEqual(CurlExitCode.AuthError, result.ExitCode);
        string[] expected =
        [
            "Ignoring the response-body",
            "setting size while ignoring",
            $"Connection #0 to host {host} left intact",
            $"Issue another request to this URL: '{Url}'",
            Refusal,
            $"Connection #0 to host {host} left intact",
        ];
        CollectionAssert.AreEqual(expected, events.Info.SkipWhile(line => line != expected[0]).ToArray(), string.Join('\n', events.Info));
        Assert.HasCount(1, events.Reused);
        Assert.HasCount(1, connection.Written.Split("GET ").Skip(1).ToArray());
    }

    [TestMethod]
    [DataRow(false, "WWW-Authenticate", "401 Unauthorized")]
    [DataRow(true, "Proxy-Authenticate", "407 Proxy Authentication Required")]
    public async Task ExecuteAsync_DigestRefusedOnAClosingConnection_LeavesTheNewConnectionIntact(bool proxy, string header, string status)
    {
        string challenge = $"HTTP/1.1 {status}\r\n{header}: Digest realm=\"r\"\r\nConnection: close\r\nContent-Length: 5\r\n\r\nhello";
        QueueConnector connector = new(
            ConnectResult.Connected(new TurnTakingConnection(65536, challenge)),
            ConnectResult.Connected(new TurnTakingConnection(65536), null, connectionNumber: 1));

        (TransferResult result, RecordingTransferEvents events) = await ExecuteAsync(proxy, connector);

        Assert.AreEqual(CurlExitCode.AuthError, result.ExitCode);
        Assert.AreEqual("Connection #1 to host 127.0.0.1:18611 left intact", events.Info[^1]);
        CollectionAssert.Contains(events.Info, "shutting down connection #0");
    }

    [TestMethod]
    public async Task ExecuteAsync_ProxyDigestFailsOtherwiseThanBySspi_ReportsTheLineAndFailsAtThe407()
    {
        const string challenge = "HTTP/1.1 407 Proxy Authentication Required\r\nProxy-Authenticate: Digest realm=\"r\", nonce=\"n\"\r\nContent-Length: 5\r\n\r\nhello";
        TurnTakingConnection connection = new(65536, challenge);

        (TransferResult result, RecordingTransferEvents events) = await ExecuteAsync(true, QueueConnector.For(connection), "gss_init_sec_context() failed: no");

        Assert.AreEqual(CurlExitCode.AuthError, result.ExitCode);
        CollectionAssert.Contains(events.Info, "gss_init_sec_context() failed: no");
        CollectionAssert.DoesNotContain(events.Info, "Connection #0 to host 127.0.0.1:18611 left intact");
        Assert.IsEmpty(events.Reused);
    }

    private static async Task<(TransferResult Result, RecordingTransferEvents Events)> ExecuteAsync(bool proxy, QueueConnector connector, string reported = Refusal)
    {
        RecordingTransferEvents events = new();
        TransferContext context = new()
        {
            Url = CurlUrl.Parse(Url),
            Output = new MemoryStream(),
            Credentials = proxy ? null : new NetworkCredential("a", "b"),
            Events = events,
            Http = new HttpRequestOptions
            {
                AuthSchemes = HttpAuthSchemes.Digest,
                ForwardProxy = proxy ? new ProxyEndpoint(ProxyKind.Http, "127.0.0.1", 18611, new NetworkCredential("a", "b")) : null,
            },
        };
        TransferResult result = await new HttpProtocolHandler(connector, new RefusingWithLineAuthenticator(reported), null, HttpAuthSchemes.Digest).ExecuteAsync(context);
        return (result, events);
    }

    private sealed class RefusingWithLineAuthenticator(string reported) : IHttpAuthenticator
    {
        public string? CreateAuthorization(HttpAuthRequest request, IReadOnlyList<string> challenges)
        {
            if (challenges.Count == 0)
            {
                return null;
            }

            request.Events.ReportInfo(reported);
            throw new HttpAuthenticationFailedException(CurlExitCode.AuthError, "An authentication function returned an error");
        }
    }
}
