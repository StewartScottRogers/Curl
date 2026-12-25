using System.Net;
using System.Text;
using Curl.Original.Protocol.Imap.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Original.Protocol.Imap;

/// <summary>
/// Pins the <c>-v</c> lines curl 8.21.0 (mingw, Schannel) writes before <c>closing connection</c>
/// when an IMAP login ends exit 67 because no way of logging in is possible, recorded on
/// 2026-10-01 with <c>Record-CurlExchange.ps1 -Imap</c>, <c>-sv ... imap://127.0.0.1:&lt;port&gt;/INBOX</c>
/// (BL-1060 Notes); and that a <c>LOGIN</c> fallback or a failed SASL exchange writes none.
/// </summary>
[TestClass]
public sealed class ImapProtocolHandlerNoLoginMechanismTests
{
    private const string Url = "imap://127.0.0.1:18143/";

    private const string Greeting = "* OK ready\r\n";

    private const string DefaultCapabilities = "IMAP4rev1 STARTTLS AUTH=PLAIN AUTH=LOGIN";

    private const string Offered = "* SASL: no auth mechanism was offered or recognized";

    private const string Overlap = "* SASL: no overlap between offered and configured auth mechanisms";

    private const string Closing = "* closing connection #0";

    /// <summary>Gets or sets the running test's context, which carries its diagnostics.</summary>
    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    [DataRow("IMAP4rev1 LOGINDISABLED AUTH=FOO", "user", null, null, Offered, DisplayName = "-u, LOGINDISABLED AUTH=FOO")]
    [DataRow("IMAP4rev1 LOGINDISABLED AUTH=NTLM", "user", null, null, Offered, DisplayName = "-u, LOGINDISABLED AUTH=NTLM, which curl 8.24.0 does not recognize")]
    [DataRow(DefaultCapabilities, null, "tok", null, Overlap, DisplayName = "--oauth2-bearer against AUTH=PLAIN AUTH=LOGIN")]
    [DataRow(DefaultCapabilities, "user", null, "AUTH=CRAM-MD5", Overlap, DisplayName = "AUTH=CRAM-MD5 against AUTH=PLAIN AUTH=LOGIN")]
    [DataRow("IMAP4rev1 LOGINDISABLED AUTH=PLAIN", "user", null, "AUTH=+LOGIN", Overlap, DisplayName = "AUTH=+LOGIN, LOGINDISABLED AUTH=PLAIN")]
    [DataRow("IMAP4rev1 LOGINDISABLED", "user", null, null, Offered, DisplayName = "-u, LOGINDISABLED only")]
    [DataRow("IMAP4rev1 AUTH=FOO", "user", null, "AUTH=CRAM-MD5", Offered, DisplayName = "AUTH=CRAM-MD5 against AUTH=FOO")]
    [DataRow("IMAP4rev1 LOGINDISABLED", null, "tok", null, Offered, DisplayName = "--oauth2-bearer, LOGINDISABLED only")]
    [DataRow("IMAP4rev1 AUTH=LOGIN", "user", null, "AUTH=PLAIN", Overlap, DisplayName = "AUTH=PLAIN against AUTH=LOGIN")]
    [DataRow("IMAP4rev1 LOGINDISABLED AUTH=SCRAM-SHA-256", null, "tok", null, Overlap, DisplayName = "--oauth2-bearer against SCRAM-SHA-256")]
    [DataRow("IMAP4rev1 LOGINDISABLED AUTH=SCRAM-SHA-256", "user", null, "AUTH=+LOGIN", Overlap, DisplayName = "AUTH=+LOGIN against SCRAM-SHA-256")]
    public async Task ExecuteAsync_NoWayToLogIn_WritesTheSaslLineBeforeClosing(
        string capabilities, string? user, string? bearerToken, string? loginOptions, string expectedLine)
    {
        (ImapRun run, RecordingTransferEvents events) = await RunAsync(capabilities, user, bearerToken, loginOptions);

        Diagnostics.Assert("exit code", CurlExitCode.LoginDenied, run.Result.ExitCode);
        Diagnostics.Diff("sent", "A001 CAPABILITY\r\n", run.Sent);
        Diagnostics.Assert("last two lines", expectedLine + " | " + Closing, string.Join(" | ", events.Transcript.TakeLast(2)));
        Assert.AreEqual(TransferResult.Failure(CurlExitCode.LoginDenied, "Login denied"), run.Result);
        Assert.AreEqual("A001 CAPABILITY\r\n", run.Sent);
        CollectionAssert.AreEqual((string[])[expectedLine, Closing], events.Transcript.TakeLast(2).ToArray());
    }

    [TestMethod]
    [DataRow("IMAP4rev1 LOGINDISABLED AUTH=SCRAM-SHA-256", null, "SCRAM-SHA-256", null, DisplayName = "SCRAM-SHA-256 only")]
    [DataRow("IMAP4rev1 LOGINDISABLED AUTH=scram-sha-256 AUTH=SCRAM-SHA-1", null, "SCRAM-SHA-256", "SCRAM-SHA-1", DisplayName = "Both SCRAMs: SHA-256 named first")]
    [DataRow("IMAP4rev1 AUTH=SCRAM-SHA-256 AUTH=SCRAM-SHA-1", "AUTH=SCRAM-SHA-1", "SCRAM-SHA-1", null, DisplayName = "AUTH=SCRAM-SHA-1 against both")]
    public async Task ExecuteAsync_OnlyScramAllowed_WritesThatNoneCouldBeSelectedAndWhichAreNotBuiltIn(
        string capabilities, string? loginOptions, string first, string? second)
    {
        (ImapRun run, RecordingTransferEvents events) = await RunAsync(capabilities, "user", null, loginOptions);

        string[] notBuiltIn = [.. new[] { first, second }.OfType<string>().Select(mechanism => "* SASL: " + mechanism + " not builtin")];
        Diagnostics.Assert("exit code", CurlExitCode.LoginDenied, run.Result.ExitCode);
        Diagnostics.Assert("not built in", DiagnosticText.Lines(notBuiltIn), DiagnosticText.Lines(events.Transcript.Where(line => line.EndsWith(" not builtin", StringComparison.Ordinal))));
        Assert.AreEqual(CurlExitCode.LoginDenied, run.Result.ExitCode);
        CollectionAssert.AreEqual(
            (string[])["< A001 OK done\r\n", "* SASL: no auth mechanism offered could be selected", .. notBuiltIn, Closing],
            events.Transcript.TakeLast(notBuiltIn.Length + 3).ToArray());
    }

    /// <summary>
    /// Pins the lines curl 8.21.0's <c>Curl_sasl_is_blocked</c> writes after <c>no auth mechanism
    /// offered could be selected</c> (BL-1219). The first four rows were measured on 2026-10-02
    /// (BL-1219 Notes); the rest follow <c>sasl_unchosen</c> in <c>lib/curl_sasl.c</c> for
    /// states the injected authenticator reaches.
    /// </summary>
    [TestMethod]
    [DataRow("IMAP4rev1 AUTH=XOAUTH2 LOGINDISABLED", "user", null, null, "XOAUTH2 is missing CURLOPT_XOAUTH2_BEARER", DisplayName = "-u against XOAUTH2")]
    [DataRow("IMAP4rev1 AUTH=EXTERNAL LOGINDISABLED", "user", null, "AUTH=EXTERNAL", "auth EXTERNAL not chosen with password", DisplayName = "AUTH=EXTERNAL with a password")]
    [DataRow("IMAP4rev1 AUTH=OAUTHBEARER AUTH=SCRAM-SHA-1 LOGINDISABLED", "user", null, null, "SCRAM-SHA-1 not builtin|OAUTHBEARER is missing CURLOPT_XOAUTH2_BEARER", DisplayName = "-u against OAUTHBEARER and SCRAM-SHA-1")]
    [DataRow("IMAP4rev1 AUTH=GSSAPI LOGINDISABLED", "user", null, null, "", DisplayName = "-u against GSSAPI")]
    [DataRow("IMAP4rev1 AUTH=GSSAPI", null, "tok", "AUTH=GSSAPI", "GSSAPI is missing username", DisplayName = "--oauth2-bearer, AUTH=GSSAPI")]
    [DataRow("IMAP4rev1 AUTH=OAUTHBEARER", null, "tok", null, "OAUTHBEARER is missing username", DisplayName = "--oauth2-bearer against OAUTHBEARER")]
    [DataRow("IMAP4rev1 AUTH=xoauth2 LOGINDISABLED", ":secret", null, null, "XOAUTH2 is missing CURLOPT_XOAUTH2_BEARER|XOAUTH2 is missing username", DisplayName = "Empty user against XOAUTH2")]
    [DataRow("IMAP4rev1 AUTH=EXTERNAL AUTH=DIGEST-MD5", "user:", null, "AUTH=EXTERNAL;AUTH=DIGEST-MD5", "DIGEST-MD5 not builtin", DisplayName = "AUTH=EXTERNAL without a password")]
    [DataRow("IMAP4rev1 AUTH=EXTERNAL", null, "tok", "AUTH=EXTERNAL", "", DisplayName = "--oauth2-bearer, AUTH=EXTERNAL")]
    public async Task ExecuteAsync_NoMechanismSelectable_WritesWhyEachWasNotChosen(
        string capabilities, string? user, string? bearerToken, string? loginOptions, string reasons)
    {
        (ImapRun run, RecordingTransferEvents events) = await RunAsync(capabilities, user, bearerToken, loginOptions);

        string[] reasonLines = [.. reasons.Split('|', StringSplitOptions.RemoveEmptyEntries).Select(reason => "* SASL: " + reason)];
        Diagnostics.Assert("exit code", CurlExitCode.LoginDenied, run.Result.ExitCode);
        Diagnostics.Diff("sent", "A001 CAPABILITY\r\n", run.Sent);
        Diagnostics.Assert("reason lines", DiagnosticText.Lines(reasonLines), DiagnosticText.Lines(events.Transcript.Where(line => line.StartsWith("* SASL: ", StringComparison.Ordinal) && !line.Contains("no auth mechanism offered could be selected", StringComparison.Ordinal))));
        Assert.AreEqual(TransferResult.Failure(CurlExitCode.LoginDenied, "Login denied"), run.Result);
        Assert.AreEqual("A001 CAPABILITY\r\n", run.Sent);
        CollectionAssert.AreEqual(
            (string[])["< A001 OK done\r\n", "* SASL: no auth mechanism offered could be selected", .. reasonLines, Closing],
            events.Transcript.TakeLast(reasonLines.Length + 3).ToArray());
    }

    [TestMethod]
    [DataRow("IMAP4rev1 AUTH=FOO", DisplayName = "AUTH=FOO")]
    [DataRow("IMAP4rev1 AUTH=SCRAM-SHA-256", DisplayName = "AUTH=SCRAM-SHA-256")]
    public async Task ExecuteAsync_LoginFallback_WritesNoSaslLine(string capabilities)
    {
        var context = Context("user", null, null, out RecordingTransferEvents events);
        string replies = Greeting + Caps(capabilities) + "A002 OK LOGIN completed\r\nA003 OK LIST completed\r\n* BYE bye\r\nA004 OK LOGOUT completed\r\n";

        Diagnostics.Arrange("url", Url);
        Diagnostics.Arrange("server", DiagnosticText.Escape(replies));

        ImapRun run = await ImapRun.ExecuteAsync(context, new ScriptedConnection(Encoding.Latin1.GetBytes(replies)), new FakeSaslAuthenticator("PLAIN", null));

        Diagnostics.Act("result", DiagnosticText.Result(run.Result));
        Diagnostics.Act("sent", DiagnosticText.Escape(run.Sent));
        Diagnostics.Act("transcript", DiagnosticText.Lines(events.Transcript));
        Diagnostics.Assert("exit code", CurlExitCode.Ok, run.Result.ExitCode);
        Assert.AreEqual(CurlExitCode.Ok, run.Result.ExitCode);
        StringAssert.StartsWith(run.Sent, "A001 CAPABILITY\r\nA002 LOGIN user secret\r\n");
        Assert.IsFalse(events.Transcript.Any(line => line.StartsWith("* SASL:", StringComparison.Ordinal)));
    }

    [TestMethod]
    public async Task ExecuteAsync_ExchangeRefused_WritesNoSaslLine()
    {
        var context = Context("user", null, null, out RecordingTransferEvents events);
        string replies = Greeting + Caps(DefaultCapabilities) + "A002 NO denied\r\n";

        Diagnostics.Arrange("url", Url);
        Diagnostics.Arrange("server", DiagnosticText.Escape(replies));

        ImapRun run = await ImapRun.ExecuteAsync(context, new ScriptedConnection(Encoding.Latin1.GetBytes(replies)), new FakeSaslAuthenticator("PLAIN", null));

        Diagnostics.Act("result", DiagnosticText.Result(run.Result));
        Diagnostics.Act("transcript", DiagnosticText.Lines(events.Transcript));
        Diagnostics.Assert("exit code", CurlExitCode.LoginDenied, run.Result.ExitCode);
        Diagnostics.Assert("last transcript line", Closing, events.Transcript[^1]);
        Assert.AreEqual(TransferResult.Failure(CurlExitCode.LoginDenied, "Login denied"), run.Result);
        Assert.AreEqual(Closing, events.Transcript[^1]);
        Assert.IsFalse(events.Transcript.Any(line => line.StartsWith("* SASL:", StringComparison.Ordinal)));
    }

    private static string Caps(string words) => "* CAPABILITY " + words + "\r\nA001 OK done\r\n";

    /// <summary>
    /// A transfer context; <paramref name="user" /> is <c>name</c>, given password <c>secret</c>,
    /// or <c>name:password</c> as <c>-u</c> takes it.
    /// </summary>
    private static TransferContext Context(string? user, string? bearerToken, string? loginOptions, out RecordingTransferEvents events)
    {
        events = new RecordingTransferEvents();
        string[]? userAndPassword = user?.Split(':', 2);
        return new TransferContext
        {
            Url = CurlUrl.Parse(Url),
            Output = Stream.Null,
            Credentials = userAndPassword is null ? null : new NetworkCredential(userAndPassword[0], userAndPassword is [_, string password] ? password : "secret"),
            Mail = new MailRequestOptions { BearerToken = bearerToken, LoginOptions = loginOptions },
            Events = events,
        };
    }

    /// <summary>
    /// Runs a login against <paramref name="capabilities" /> with an authenticator that, as
    /// curl's does, can use <c>PLAIN</c> for a user and <c>XOAUTH2</c> for a bearer token.
    /// </summary>
    private async Task<(ImapRun Run, RecordingTransferEvents Events)> RunAsync(
        string capabilities, string? user, string? bearerToken, string? loginOptions)
    {
        var context = Context(user, bearerToken, loginOptions, out RecordingTransferEvents events);
        var sasl = new FakeSaslAuthenticator(bearerToken is null ? "PLAIN" : "XOAUTH2", null);
        Diagnostics.Arrange("url", Url);
        Diagnostics.Arrange("server", DiagnosticText.Escape(Greeting + Caps(capabilities)));
        Diagnostics.Arrange("user", user);
        Diagnostics.Arrange("bearer token", bearerToken);
        Diagnostics.Arrange("login options", loginOptions);
        ImapRun run = await ImapRun.ExecuteAsync(context, new ScriptedConnection(Encoding.Latin1.GetBytes(Greeting + Caps(capabilities))), sasl);
        Diagnostics.Act("result", DiagnosticText.Result(run.Result));
        Diagnostics.Act("sent", DiagnosticText.Escape(run.Sent));
        Diagnostics.Act("transcript", DiagnosticText.Lines(events.Transcript));
        return (run, events);
    }
}
