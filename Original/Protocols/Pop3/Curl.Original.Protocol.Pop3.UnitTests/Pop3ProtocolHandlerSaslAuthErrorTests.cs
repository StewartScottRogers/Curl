using System.Net;
using System.Text;
using Curl.Original.Protocol.Pop3.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Original.Protocol.Pop3;

/// <summary>
/// Pins how a POP3 session ends when the SASL exchange fails with an authentication-function
/// error, as curl 8.21.0 (the Schannel build) did for a DIGEST-MD5 challenge with no nonce,
/// recorded with <c>Record-CurlExchange.ps1 -Pop3</c> on 2026-09-29 (BL-781 Notes): exit 94,
/// "An authentication function returned an error", and nothing sent after <c>AUTH</c>, not
/// even <c>QUIT</c>.
/// </summary>
[TestClass]
public sealed class Pop3ProtocolHandlerSaslAuthErrorTests
{
    /// <summary>Gets or sets the running test's context, which MSTest sets.</summary>
    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    private const string Url = "pop3://127.0.0.1:18110/1";

    // realm="localhost",qop="auth",algorithm=md5-sess,charset=utf-8 - no nonce.
    private const string NoNonceChallenge = "cmVhbG09ImxvY2FsaG9zdCIscW9wPSJhdXRoIixhbGdvcml0aG09bWQ1LXNlc3MsY2hhcnNldD11dGYtOA==";

    [TestMethod]
    public async Task ExecuteAsync_ExchangeRejectsTheChallenge_FailsWithAuthErrorSendingNothingMore()
    {
        var sasl = new RejectingSaslAuthenticator("DIGEST-MD5");
        var connection = new ScriptedConnection(Encoding.Latin1.GetBytes(
            "+OK POP3 ready <1896.697170952@localhost>\r\n+OK\r\nUSER\r\nSASL DIGEST-MD5 PLAIN\r\n.\r\n+ " + NoNonceChallenge + "\r\n+OK Bye\r\n"));
        var context = new TransferContext { Url = CurlUrl.Parse(Url), Output = Stream.Null, Credentials = new NetworkCredential("user", "pencil") };
        Diagnostics.ArrangeRun(Url, connection.Script);
        Diagnostics.Arrange("sasl", "DIGEST-MD5 rejecting the challenge");

        TransferResult result = await new Pop3ProtocolHandler(new QueuedConnector(ConnectResult.Connected(connection)), new QueuedTlsProvider(), sasl)
            .ExecuteAsync(context);
        Diagnostics.ActResult(result);
        Diagnostics.Act("challenges handed over", string.Join(" | ", sasl.Challenges.Select(challenge => Pop3Diagnostics.Show(Encoding.Latin1.GetString(challenge)))));

        Diagnostics.AssertValues("Encoding.Latin1.GetString(connection.Sent)", "CAPA\r\nAUTH DIGEST-MD5\r\n", Encoding.Latin1.GetString(connection.Sent));
        Assert.AreEqual("CAPA\r\nAUTH DIGEST-MD5\r\n", Encoding.Latin1.GetString(connection.Sent));
        Diagnostics.AssertValues("result", TransferResult.Failure(CurlExitCode.AuthError, "An authentication function returned an error"), result);
        Assert.AreEqual(TransferResult.Failure(CurlExitCode.AuthError, "An authentication function returned an error"), result);
        Assert.AreEqual(
            "realm=\"localhost\",qop=\"auth\",algorithm=md5-sess,charset=utf-8",
            Encoding.Latin1.GetString(sasl.Challenges.Single()));
    }

    [TestMethod]
    public async Task ExecuteAsync_ExchangeFailsWithAnInfoLine_WritesItThenFailsWithAuthError()
    {
        // BL-6230: curl 8.23.0 (SSPI) writes the type-3 failure line, then ends with exit 94.
        const string InfoLine = "NTLM handshake failure (type-3 message): Status=0x80090302\n";
        var sasl = new RejectingSaslAuthenticator("NTLM", infoLine: InfoLine);
        var events = new RecordingTransferEvents();
        var connection = new ScriptedConnection(Encoding.Latin1.GetBytes("+OK POP3 ready\r\n+OK\r\nUSER\r\nSASL NTLM\r\n.\r\n+ \r\n+OK Bye\r\n"));
        var context = new TransferContext { Url = CurlUrl.Parse(Url), Output = Stream.Null, Credentials = new NetworkCredential("user", "pencil"), Events = events };

        TransferResult result = await new Pop3ProtocolHandler(new QueuedConnector(ConnectResult.Connected(connection)), new QueuedTlsProvider(), sasl)
            .ExecuteAsync(context);

        Diagnostics.Act("transcript", string.Join(" | ", events.Transcript));
        Assert.AreEqual(TransferResult.Failure(CurlExitCode.AuthError, "An authentication function returned an error"), result);
        CollectionAssert.Contains(events.Transcript, "* " + InfoLine);
    }

    [TestMethod]
    [DataRow(false, "CAPA\r\nAUTH GSSAPI\r\n", DisplayName = "Without --sasl-ir: AUTH GSSAPI, +, then (94)")]
    [DataRow(true, "CAPA\r\n", DisplayName = "--sasl-ir: no AUTH, then (94)")]
    public async Task ExecuteAsync_ExchangeCannotMakeItsInitialResponse_FailsWithAuthErrorSendingNothingMore(bool saslInitialResponse, string expectedSent)
    {
        // Measured 2026-09-29 with -u 'DOMAIN\u:p' and no KDC (BL-856).
        var sasl = new RejectingSaslAuthenticator("GSSAPI", failsInitialResponse: true);
        var connection = new ScriptedConnection(Encoding.Latin1.GetBytes("+OK POP3 ready\r\n+OK\r\nUSER\r\nSASL GSSAPI\r\n.\r\n+ \r\n+OK Bye\r\n"));
        var context = new TransferContext
        {
            Url = CurlUrl.Parse(Url),
            Output = Stream.Null,
            Credentials = new NetworkCredential(@"DOMAIN\u", "p"),
            Mail = new MailRequestOptions { SaslInitialResponse = saslInitialResponse },
        };
        Diagnostics.ArrangeRun(Url, connection.Script);
        Diagnostics.Arrange("sasl", $"GSSAPI failing its initial response, sasl ir {saslInitialResponse}");

        TransferResult result = await new Pop3ProtocolHandler(new QueuedConnector(ConnectResult.Connected(connection)), new QueuedTlsProvider(), sasl)
            .ExecuteAsync(context);
        Diagnostics.ActResult(result);
        Diagnostics.Act("initial responses asked", sasl.InitialResponsesAsked);

        Diagnostics.AssertValues("Encoding.Latin1.GetString(connection.Sent)", expectedSent, Encoding.Latin1.GetString(connection.Sent));
        Assert.AreEqual(expectedSent, Encoding.Latin1.GetString(connection.Sent));
        Diagnostics.AssertValues("result", TransferResult.Failure(CurlExitCode.AuthError, "An authentication function returned an error"), result);
        Assert.AreEqual(TransferResult.Failure(CurlExitCode.AuthError, "An authentication function returned an error"), result);
        Diagnostics.AssertValues("sasl.InitialResponsesAsked", 1, sasl.InitialResponsesAsked);
        Assert.AreEqual(1, sasl.InitialResponsesAsked);
        Diagnostics.AssertValues("sasl.Challenges count", 0, sasl.Challenges.Count());
        Assert.IsEmpty(sasl.Challenges);
    }

    [TestMethod]
    public async Task ExecuteAsync_NtlmServerSaysOkToTheType1Message_DeniesTheLoginSendingNothingMore()
    {
        // BL-5014: +OK before the Type-2 challenge is a mechanism that has not finished.
        var sasl = new ScriptedSaslAuthenticator(("NTLM", ["T1", "T3"]));
        var connection = new ScriptedConnection(Encoding.Latin1.GetBytes("+OK hi\r\n+OK\r\nSASL NTLM\r\n.\r\n+ \r\n+OK early\r\n+OK message\r\n"));
        var context = new TransferContext { Url = CurlUrl.Parse(Url), Output = Stream.Null, Credentials = new NetworkCredential("user", "secret") };
        Diagnostics.ArrangeRun(Url, connection.Script);

        TransferResult result = await new Pop3ProtocolHandler(new QueuedConnector(ConnectResult.Connected(connection)), new QueuedTlsProvider(), sasl)
            .ExecuteAsync(context);
        Diagnostics.ActResult(result);

        string sent = Encoding.Latin1.GetString(connection.Sent);
        Assert.AreEqual(TransferResult.Failure(CurlExitCode.LoginDenied, "Login denied"), result);
        Assert.StartsWith("CAPA\r\nAUTH NTLM\r\nVDE=\r\n", sent);
        Assert.DoesNotContain("RETR", sent);
    }
}
