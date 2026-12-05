using System.Net;
using System.Text;
using Curl.Original.Protocol.Imap.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Original.Protocol.Imap;

/// <summary>
/// Pins how an IMAP session ends when the SASL exchange fails with an authentication-function
/// error, as curl 8.21.0 (the Schannel build) did for a DIGEST-MD5 challenge with no nonce,
/// recorded with <c>Record-CurlExchange.ps1 -Imap</c> on 2026-09-29 (BL-781 Notes): exit 94,
/// "An authentication function returned an error", and nothing sent after
/// <c>AUTHENTICATE</c>, not even <c>LOGOUT</c>.
/// </summary>
[TestClass]
public sealed class ImapProtocolHandlerSaslAuthErrorTests
{
    private const string Url = "imap://127.0.0.1:18143/";

    /// <summary>Gets or sets the running test's context, which carries its diagnostics.</summary>
    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    // realm="localhost",qop="auth",algorithm=md5-sess,charset=utf-8 - no nonce.
    private const string NoNonceChallenge = "cmVhbG09ImxvY2FsaG9zdCIscW9wPSJhdXRoIixhbGdvcml0aG09bWQ1LXNlc3MsY2hhcnNldD11dGYtOA==";

    [TestMethod]
    public async Task ExecuteAsync_ExchangeRejectsTheChallenge_FailsWithAuthErrorSendingNothingMore()
    {
        var sasl = new RejectingSaslAuthenticator("DIGEST-MD5");

        ImapRun run = await ImapRun.ExecuteAsync(
            new TransferContext { Url = CurlUrl.Parse(Url), Output = Stream.Null, Credentials = new NetworkCredential("user", "pencil") },
            new ScriptedConnection(Encoding.Latin1.GetBytes(
                "* OK [CAPABILITY IMAP4rev1 AUTH=DIGEST-MD5 AUTH=PLAIN] ready\r\n* CAPABILITY IMAP4rev1 AUTH=DIGEST-MD5 AUTH=PLAIN\r\nA001 OK done\r\n+ "
                    + NoNonceChallenge + "\r\nA002 NO failed\r\n")),
            sasl);

        Report("DIGEST-MD5", "A001 CAPABILITY\r\nA002 AUTHENTICATE DIGEST-MD5\r\n", run);
        Assert.AreEqual("A001 CAPABILITY\r\nA002 AUTHENTICATE DIGEST-MD5\r\n", run.Sent);
        Assert.AreEqual(TransferResult.Failure(CurlExitCode.AuthError, "An authentication function returned an error"), run.Result);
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

        ImapRun run = await ImapRun.ExecuteAsync(
            new TransferContext { Url = CurlUrl.Parse(Url), Output = Stream.Null, Credentials = new NetworkCredential("user", "pencil"), Events = events },
            new ScriptedConnection(Encoding.Latin1.GetBytes("* OK ready\r\n* CAPABILITY IMAP4rev1 AUTH=NTLM\r\nA001 OK done\r\n+ \r\nA002 NO failed\r\n")),
            sasl);

        Diagnostics.Act("transcript", DiagnosticText.Lines(events.Transcript));
        Assert.AreEqual(TransferResult.Failure(CurlExitCode.AuthError, "An authentication function returned an error"), run.Result);
        CollectionAssert.Contains(events.Transcript, "* " + InfoLine);
    }

    [TestMethod]
    public async Task ExecuteAsync_OkBeforeTheNtlmTypeTwo_FailsWithLoginDeniedSendingNothingMore()
    {
        var sasl = new RankedSaslAuthenticator(("NTLM", Encoding.Latin1.GetBytes("T1"), [Encoding.Latin1.GetBytes("T3")]));

        ImapRun run = await ImapRun.ExecuteAsync(
            new TransferContext { Url = CurlUrl.Parse(Url + "INBOX/;UID=1"), Output = Stream.Null, Credentials = new NetworkCredential("user", "secret") },
            new ScriptedConnection(Encoding.Latin1.GetBytes(
                "* OK ready\r\n* CAPABILITY IMAP4rev1 AUTH=NTLM\r\nA001 OK done\r\n+ \r\nA002 OK auth\r\n")),
            sasl);

        Report("NTLM OK before Type 2", "A001 CAPABILITY\r\nA002 AUTHENTICATE NTLM\r\nVDE=\r\n", run);
        Assert.AreEqual("A001 CAPABILITY\r\nA002 AUTHENTICATE NTLM\r\nVDE=\r\n", run.Sent);
        Assert.AreEqual(TransferResult.Failure(CurlExitCode.LoginDenied, "Login denied"), run.Result);
    }

    [TestMethod]
    public async Task ExecuteAsync_OkAfterTheFirstDigestMd5ChallengeOnly_FailsWithLoginDeniedSendingNothingMore()
    {
        // BL-5810 STD-166: DIGEST-MD5 finishes only after the rspauth continuation is answered.
        var sasl = new RankedSaslAuthenticator(("DIGEST-MD5", null, [Encoding.Latin1.GetBytes("R1")]));

        ImapRun run = await ImapRun.ExecuteAsync(
            new TransferContext { Url = CurlUrl.Parse(Url + "INBOX/;UID=1"), Output = Stream.Null, Credentials = new NetworkCredential("user", "secret") },
            new ScriptedConnection(Encoding.Latin1.GetBytes(
                "* OK ready\r\n* CAPABILITY IMAP4rev1 AUTH=DIGEST-MD5\r\nA001 OK done\r\n+ " + NoNonceChallenge + "\r\nA002 OK auth\r\n")),
            sasl);

        Assert.AreEqual(TransferResult.Failure(CurlExitCode.LoginDenied, "Login denied"), run.Result);
        Assert.IsFalse(run.Sent.Contains("SELECT", StringComparison.Ordinal));
    }

    [TestMethod]
    public async Task ExecuteAsync_CompleteNtlmExchange_LogsIn()
    {
        var sasl = new RankedSaslAuthenticator(("NTLM", Encoding.Latin1.GetBytes("T1"), [Encoding.Latin1.GetBytes("T3")]));

        ImapRun run = await ImapRun.ExecuteAsync(
            new TransferContext { Url = CurlUrl.Parse(Url + "INBOX/;UID=1"), Output = Stream.Null, Credentials = new NetworkCredential("user", "secret") },
            new ScriptedConnection(Encoding.Latin1.GetBytes(
                "* OK ready\r\n* CAPABILITY IMAP4rev1 AUTH=NTLM\r\nA001 OK done\r\n+ \r\n+ VDI=\r\nA002 OK auth\r\n")),
            sasl);

        StringAssert.StartsWith(run.Sent, "A001 CAPABILITY\r\nA002 AUTHENTICATE NTLM\r\nVDE=\r\nVDM=\r\nA003 ");
    }
    [TestMethod]
    public async Task ExecuteAsync_ServerOffersSaslIrToAMechanismWithNoInitialResponse_SendsTheBareCommandAndAnswersTheChallenge()
    {
        var sasl = new RejectingSaslAuthenticator("DIGEST-MD5");

        ImapRun run = await ImapRun.ExecuteAsync(
            new TransferContext { Url = CurlUrl.Parse(Url), Output = Stream.Null, Credentials = new NetworkCredential("user", "pencil") },
            new ScriptedConnection(Encoding.Latin1.GetBytes(
                "* OK ready\r\n* CAPABILITY IMAP4rev1 SASL-IR AUTH=DIGEST-MD5\r\nA001 OK done\r\n+ " + NoNonceChallenge + "\r\nA002 NO failed\r\n")),
            sasl);

        Report("DIGEST-MD5 with SASL-IR offered", "A001 CAPABILITY\r\nA002 AUTHENTICATE DIGEST-MD5\r\n", run);
        Assert.AreEqual("A001 CAPABILITY\r\nA002 AUTHENTICATE DIGEST-MD5\r\n", run.Sent);
        Assert.AreEqual(TransferResult.Failure(CurlExitCode.AuthError, "An authentication function returned an error"), run.Result);
        Assert.AreEqual(1, sasl.InitialResponsesAsked);
        Assert.HasCount(1, sasl.Challenges);
    }

    [TestMethod]
    [DataRow(false, "", "A001 CAPABILITY\r\nA002 AUTHENTICATE GSSAPI\r\n", DisplayName = "Without --sasl-ir: AUTHENTICATE GSSAPI, +, then (94)")]
    [DataRow(true, "", "A001 CAPABILITY\r\n", DisplayName = "--sasl-ir: no AUTHENTICATE, then (94)")]
    [DataRow(false, " SASL-IR", "A001 CAPABILITY\r\n", DisplayName = "Server offers SASL-IR: no AUTHENTICATE, then (94)")]
    public async Task ExecuteAsync_ExchangeCannotMakeItsInitialResponse_FailsWithAuthErrorSendingNothingMore(bool saslInitialResponse, string saslIr, string expectedSent)
    {
        // Measured 2026-09-29 with -u 'DOMAIN\u:p' and no KDC (BL-856).
        var sasl = new RejectingSaslAuthenticator("GSSAPI", failsInitialResponse: true);

        ImapRun run = await ImapRun.ExecuteAsync(
            new TransferContext
            {
                Url = CurlUrl.Parse(Url),
                Output = Stream.Null,
                Credentials = new NetworkCredential(@"DOMAIN\u", "p"),
                Mail = new MailRequestOptions { SaslInitialResponse = saslInitialResponse },
            },
            new ScriptedConnection(Encoding.Latin1.GetBytes(
                "* OK ready\r\n* CAPABILITY IMAP4rev1 AUTH=GSSAPI" + saslIr + "\r\nA001 OK done\r\n+ \r\nA002 NO failed\r\n")),
            sasl);

        Report("GSSAPI saslInitialResponse=" + saslInitialResponse + " saslIr=" + DiagnosticText.Escape(saslIr), expectedSent, run);
        Assert.AreEqual(expectedSent, run.Sent);
        Assert.AreEqual(TransferResult.Failure(CurlExitCode.AuthError, "An authentication function returned an error"), run.Result);
        Assert.AreEqual(1, sasl.InitialResponsesAsked);
        Assert.IsEmpty(sasl.Challenges);
    }

    private void Report(string mechanism, string expectedSent, ImapRun run)
    {
        Diagnostics.Arrange("url", Url);
        Diagnostics.Arrange("sasl mechanism", mechanism);
        Diagnostics.Act("result", DiagnosticText.Result(run.Result));
        Diagnostics.Act("sent", DiagnosticText.Escape(run.Sent));
        Diagnostics.Diff("sent", expectedSent, run.Sent);
        Diagnostics.Assert("exit code", CurlExitCode.AuthError, run.Result.ExitCode);
    }
}
