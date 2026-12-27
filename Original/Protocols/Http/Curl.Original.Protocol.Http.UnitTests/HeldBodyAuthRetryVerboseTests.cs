using System.Net;
using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Pins the <c>-v</c> lines of an authentication retry that gives up a body held for
/// <c>100 Continue</c> (BL-6534), measured on curl 8.23.0 (Schannel) with
/// <c>Record-CurlExchange.ps1 -RespondAfterBodyBytes 0 -Connections 2</c> and
/// <c>-u u:p --anyauth --data-binary @big.bin</c> (2,000,000 bytes): a 401 offering Negotiate
/// writes <c>NEGOTIATE send, close instead of sending 2000000 more bytes</c>, also beside Basic;
/// a 401 that closes its connection writes only its headers, the empty line and
/// <c>shutting down connection #0</c>, with no <c>Need to rewind upload for next request</c>.
/// </summary>
[TestClass]
public sealed class HeldBodyAuthRetryVerboseTests
{
    private const string Url = "http://127.0.0.1:29082/auth";

    private const string ContinueThenOk = "HTTP/1.1 100 Continue\r\n\r\nHTTP/1.1 200 OK\r\nContent-Length: 2\r\n\r\nok";

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    public async Task ExecuteAsync_Negotiate401DuringTheContinueWaitOfA2MBUpload_PrefixesTheCloseLineWithNegotiate()
    {
        string challenge = "HTTP/1.1 401 Unauthorized\r\nWWW-Authenticate: Negotiate\r\nContent-Length: 0\r\n\r\n";

        string[] lines = await VerboseLinesAfterChallengeAsync(challenge, 4);

        CollectionAssert.AreEqual(
            new[] { "< Content-Length: 0", "* NEGOTIATE send, close instead of sending 2000000 more bytes", "< ", "* shutting down connection #0" },
            lines);
    }

    [TestMethod]
    public async Task ExecuteAsync_BasicAndNegotiate401DuringTheContinueWait_PrefixesTheCloseLineWithNegotiate()
    {
        string challenge = "HTTP/1.1 401 Unauthorized\r\nWWW-Authenticate: Basic realm=\"x\"\r\nWWW-Authenticate: Negotiate\r\nContent-Length: 0\r\n\r\n";

        string[] lines = await VerboseLinesAfterChallengeAsync(challenge, 4);

        Assert.AreEqual("* NEGOTIATE send, close instead of sending 2000000 more bytes", lines[1]);
    }

    [TestMethod]
    public async Task ExecuteAsync_Basic401DuringTheContinueWait_WritesTheCloseLineWithoutAPrefix()
    {
        string challenge = "HTTP/1.1 401 Unauthorized\r\nWWW-Authenticate: Basic realm=\"x\"\r\nContent-Length: 0\r\n\r\n";

        string[] lines = await VerboseLinesAfterChallengeAsync(challenge, 4);

        Assert.AreEqual("* close instead of sending 2000000 more bytes", lines[1]);
    }

    [TestMethod]
    public async Task ExecuteAsync_Closing401DuringTheContinueWaitOfA2MBUpload_WritesNoRewindLine()
    {
        string challenge = "HTTP/1.1 401 Unauthorized\r\nWWW-Authenticate: Basic realm=\"x\"\r\nConnection: close\r\nContent-Length: 0\r\n\r\n";

        string[] lines = await VerboseLinesAfterChallengeAsync(challenge, 3);

        CollectionAssert.AreEqual(new[] { "< Content-Length: 0", "< ", "* shutting down connection #0" }, lines);
    }

    [TestMethod]
    public async Task ExecuteAsync_Ntlm401DuringTheContinueWaitOfA2MBUpload_PrefixesTheCloseLineWithNtlm()
    {
        string challenge = "HTTP/1.1 401 Unauthorized\r\nWWW-Authenticate: NTLM\r\nContent-Length: 0\r\n\r\n";

        string[] lines = await VerboseLinesAfterChallengeAsync(challenge, 4);

        Assert.AreEqual("* NTLM send, close instead of sending 2000000 more bytes", lines[1]);
    }

    [TestMethod]
    public async Task ExecuteAsync_NtlmAndNegotiate401DuringTheContinueWait_PrefixesTheCloseLineWithNegotiate()
    {
        string challenge = "HTTP/1.1 401 Unauthorized\r\nWWW-Authenticate: NTLM\r\nWWW-Authenticate: Negotiate\r\nContent-Length: 0\r\n\r\n";

        string[] lines = await VerboseLinesAfterChallengeAsync(challenge, 4);

        Assert.AreEqual("* NEGOTIATE send, close instead of sending 2000000 more bytes", lines[1]);
    }

    [TestMethod]
    public async Task ExecuteAsync_ProxyNegotiateAndNtlm407DuringTheContinueWait_PrefixesTheCloseLineWithNegotiate()
    {
        string challenge = "HTTP/1.1 407 Proxy Authentication Required\r\nProxy-Authenticate: Negotiate\r\nProxy-Authenticate: NTLM\r\nContent-Length: 0\r\n\r\n";

        string[] lines = await VerboseLinesAfterChallengeAsync(challenge, 4, proxyChallenged: true);

        Assert.AreEqual("* NEGOTIATE send, close instead of sending 2000000 more bytes", lines[1]);
    }

    [TestMethod]
    public async Task ExecuteAsync_ProxyNtlm407DuringTheContinueWait_PrefixesTheCloseLineWithNtlm()
    {
        string challenge = "HTTP/1.1 407 Proxy Authentication Required\r\nProxy-Authenticate: NTLM\r\nContent-Length: 0\r\n\r\n";

        string[] lines = await VerboseLinesAfterChallengeAsync(challenge, 4, proxyChallenged: true);

        Assert.AreEqual("* NTLM send, close instead of sending 2000000 more bytes", lines[1]);
    }

    [TestMethod]
    public async Task ExecuteAsync_ProxyBasic407DuringTheContinueWait_WritesTheCloseLineWithoutAPrefix()
    {
        string challenge = "HTTP/1.1 407 Proxy Authentication Required\r\nProxy-Authenticate: Basic realm=\"x\"\r\nContent-Length: 0\r\n\r\n";

        string[] lines = await VerboseLinesAfterChallengeAsync(challenge, 4, proxyChallenged: true);

        Assert.AreEqual("* close instead of sending 2000000 more bytes", lines[1]);
    }

    /// <summary>The body is no longer held once <c>100 Continue</c> has come, so curl has read some of it and says it must rewind.</summary>
    [TestMethod]
    public async Task ExecuteAsync_Basic401AfterThe100Continue_WritesTheRewindLine()
    {
        string challenge = "HTTP/1.1 100 Continue\r\n\r\nHTTP/1.1 401 Unauthorized\r\nWWW-Authenticate: Basic realm=\"x\"\r\nContent-Length: 0\r\n\r\n";

        string[] lines = await VerboseLinesAfterChallengeAsync(challenge, 4);

        CollectionAssert.Contains(lines, "* Need to rewind upload for next request", string.Join(" | ", lines));
    }

    private async Task<string[]> VerboseLinesAfterChallengeAsync(string challenge, int count, bool proxyChallenged = false)
    {
        HttpRequestOptions options = new()
        {
            AuthSchemes = HttpAuthSchemes.Any,
            Body = new BytesBody(new byte[2_000_000], "application/x-www-form-urlencoded"),
            ForwardProxy = proxyChallenged ? new ProxyEndpoint(ProxyKind.Http, "127.0.0.1", 29083, new NetworkCredential("pu", "pp")) : null,
        };
        TurnTakingConnection challenged = new(65536, challenge);
        QueueConnector connector = QueueConnector.For(challenged, new TurnTakingConnection(65536, ContinueThenOk));
        RecordingTransferEvents events = new();
        TransferContext context = new()
        {
            Url = CurlUrl.Parse(Url),
            Output = new MemoryStream(),
            Credentials = proxyChallenged ? null : new NetworkCredential("u", "p"),
            Http = options,
            Events = events,
        };
        Diagnostics.Arrange("challenge", challenge.Split("\r\n")[1]);

        TransferResult result = await new HttpProtocolHandler(connector, new ScriptedAuthenticator(null, "Basic dTpw"), null, HttpAuthSchemes.Any).ExecuteAsync(context);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        Assert.HasCount(2, connector.Targets);
        string[] lines = [.. events.Events.Select(line => line.TrimEnd('\r', '\n'))];
        int status = Array.FindIndex(lines, line => line.StartsWith("< HTTP/1.1 40", StringComparison.Ordinal));
        string[] afterStatus = [.. lines.Skip(status + 1).Where(line => line.StartsWith("* ", StringComparison.Ordinal) || line.StartsWith("< ", StringComparison.Ordinal))];
        string[] actual = [.. afterStatus.Skip(Array.IndexOf(afterStatus, "< Content-Length: 0")).Take(count)];
        Diagnostics.Assert("-v lines after the status line", "see assertion", string.Join('\n', actual));
        return actual;
    }
}
