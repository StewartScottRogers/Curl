using System.Net;
using System.Text;
using Curl.Original.Protocol.Pop3.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Original.Protocol.Pop3;

/// <summary>
/// Pins how a POP3 session logs in against curl 8.21.0: SASL <c>AUTH</c>, <c>APOP</c>,
/// <c>USER</c>/<c>PASS</c>, the login options that steer the choice, and the exit code and
/// message of every refusal. Every case named after a recording was recorded from real curl
/// (the Schannel build) on 2026-09-28 with <c>Record-CurlExchange.ps1 -Pop3</c>, curl running
/// <c>-sS -u u:p pop3://127.0.0.1:&lt;port&gt;/</c> unless stated (BL-548 Notes).
/// </summary>
[TestClass]
public sealed class Pop3ProtocolHandlerLoginTests
{
    /// <summary>Gets or sets the running test's context, which MSTest sets.</summary>
    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    private const string Url = "pop3://127.0.0.1:18110/";

    private const string Greeting = "+OK POP3 ready <1896.697170952@localhost>\r\n";

    private const string PlainGreeting = "+OK hi\r\n";

    /// <summary>The recorder's default <c>CAPA</c> answer.</summary>
    private const string CapaReply =
        "+OK Capability list follows\r\nUSER\r\nSASL PLAIN LOGIN\r\nSTLS\r\nTOP\r\nUIDL\r\n.\r\n";

    private const string UserOnlyCapaReply = "+OK\r\nUSER\r\n.\r\n";

    private const string ListReply = "+OK 2 messages (104 octets)\r\n1 52\r\n2 52\r\n.\r\n";

    private const long ListedBytes = 12;

    private const string Bye = "+OK Bye\r\n";

    private const string Capa = "CAPA\r\n";

    private const string List = "LIST\r\n";

    private const string Quit = "QUIT\r\n";

    /// <summary>What curl sent for <c>-u u:p</c> and the recorder's timestamp.</summary>
    private const string Apop = "APOP u d727ab40e6dcedbb6cf2f6735fe51cc8\r\n";

    private const string UserAndPass = "USER u\r\nPASS p\r\n";

    private const string LoginDenied = "Login denied";

    private static readonly NetworkCredential UserP = new("u", "p");

    [TestMethod]
    public async Task ExecuteAsync_SaslOffered_AuthenticatesWithTheChosenMechanism()
    {
        // Recording "sasl": AUTH PLAIN, "+ ", AHUAcA==, +OK, then LIST and QUIT.
        var sasl = PlainAndLogin();
        Pop3Run run = await RunAsync(Greeting + CapaReply + "+ \r\n+OK Authenticated\r\n" + ListReply + Bye, sasl: sasl);

        Diagnostics.Diff("sent", Capa + "AUTH PLAIN\r\nAHUAcA==\r\n" + List + Quit, run.Sent);
        Assert.AreEqual(Capa + "AUTH PLAIN\r\nAHUAcA==\r\n" + List + Quit, run.Sent);
        Diagnostics.AssertResult(TransferResult.Success(ListedBytes), run.Result);
        Assert.AreEqual(TransferResult.Success(ListedBytes), run.Result);
        CollectionAssert.AreEqual(new[] { "PLAIN", "LOGIN" }, sasl.Offers.Single());
    }

    [TestMethod]
    public async Task ExecuteAsync_SaslRequest_CarriesTheTransfersCredentialsAndOptions()
    {
        var sasl = PlainAndLogin();
        var mail = new MailRequestOptions { SaslAuthorizationIdentity = "z", BearerToken = "tok" };
        await RunAsync(Greeting + CapaReply + "+ \r\n+OK\r\n" + ListReply + Bye, mail: mail, sasl: sasl);

        Diagnostics.AssertValues("sasl request", new SaslRequest(UserP, "z", "tok", null, "pop", "127.0.0.1", 18110), sasl.Requests.Single());
        Assert.AreEqual(new SaslRequest(UserP, "z", "tok", null, "pop", "127.0.0.1", 18110), sasl.Requests.Single());
    }

    [TestMethod]
    [DataRow(Url, 18110, DisplayName = "The URL's port")]
    [DataRow("pop3://127.0.0.1/", 110, DisplayName = "The scheme's default")]
    public async Task ExecuteAsync_SaslRequest_CarriesTheConnectionsPort(string url, int expected)
    {
        var sasl = PlainAndLogin();
        await RunAsync(Greeting + CapaReply + "+ \r\n+OK\r\n" + ListReply + Bye, sasl: sasl, url: url);

        Diagnostics.AssertValues("sasl.Requests.Single().Port", expected, sasl.Requests.Single().Port);
        Assert.AreEqual(expected, sasl.Requests.Single().Port);
    }

    [TestMethod]
    public async Task ExecuteAsync_ServiceName_ReplacesPop()
    {
        var sasl = PlainAndLogin();
        await RunAsync(Greeting + CapaReply + "+ \r\n+OK\r\n" + ListReply + Bye, mail: new MailRequestOptions { ServiceName = "pop3" }, sasl: sasl);

        Diagnostics.AssertValues("sasl.Requests.Single().ServiceName", "pop3", sasl.Requests.Single().ServiceName);
        Assert.AreEqual("pop3", sasl.Requests.Single().ServiceName);
    }

    [TestMethod]
    public async Task ExecuteAsync_SaslIr_SendsTheInitialResponseOnTheAuthLine()
    {
        // Recording "saslir": --sasl-ir.
        Pop3Run run = await RunAsync(
            Greeting + CapaReply + "+OK Authenticated\r\n" + ListReply + Bye, mail: new MailRequestOptions { SaslInitialResponse = true }, sasl: PlainAndLogin());

        Diagnostics.Diff("sent", Capa + "AUTH PLAIN AHUAcA==\r\n" + List + Quit, run.Sent);
        Assert.AreEqual(Capa + "AUTH PLAIN AHUAcA==\r\n" + List + Quit, run.Sent);
        Diagnostics.AssertResult(TransferResult.Success(ListedBytes), run.Result);
        Assert.AreEqual(TransferResult.Success(ListedBytes), run.Result);
    }

    [TestMethod]
    [DataRow(177, true, DisplayName = "--sasl-ir -u u:<177 p>: 5 + 240 characters, inline")]
    [DataRow(180, false, DisplayName = "--sasl-ir -u u:<180 p>: 5 + 244 characters, after the continuation")]
    public async Task ExecuteAsync_SaslIrLongerThan247_WaitsForTheContinuation(int passwordLength, bool inline)
    {
        string password = new('p', passwordLength);
        string encoded = Convert.ToBase64String(Encoding.Latin1.GetBytes("\0u\0" + password));
        var sasl = new ScriptedSaslAuthenticator(("PLAIN", ["\0u\0" + password]));
        string replies = inline ? "+OK\r\n" : "+ \r\n+OK\r\n";

        Pop3Run run = await RunAsync(
            Greeting + CapaReply + replies + ListReply + Bye, new NetworkCredential("u", password), new MailRequestOptions { SaslInitialResponse = true }, sasl);

        string expected = inline ? $"AUTH PLAIN {encoded}\r\n" : $"AUTH PLAIN\r\n{encoded}\r\n";
        Diagnostics.Diff("sent", Capa + expected + List + Quit, run.Sent);
        Assert.AreEqual(Capa + expected + List + Quit, run.Sent);
    }

    [TestMethod]
    public async Task ExecuteAsync_LoginOptionsNameLogin_AnswersBothContinuations()
    {
        // Recording "login": --login-options AUTH=LOGIN.
        var sasl = PlainAndLogin();
        Pop3Run run = await RunAsync(
            Greeting + CapaReply + "+ VXNlcm5hbWU6\r\n+ UGFzc3dvcmQ6\r\n+OK Authenticated\r\n" + ListReply + Bye,
            mail: new MailRequestOptions { LoginOptions = "AUTH=LOGIN" },
            sasl: sasl);

        Diagnostics.Diff("sent", Capa + "AUTH LOGIN\r\ndQ==\r\ncA==\r\n" + List + Quit, run.Sent);
        Assert.AreEqual(Capa + "AUTH LOGIN\r\ndQ==\r\ncA==\r\n" + List + Quit, run.Sent);
        Diagnostics.AssertResult(TransferResult.Success(ListedBytes), run.Result);
        Assert.AreEqual(TransferResult.Success(ListedBytes), run.Result);
        Diagnostics.AssertValues("sasl.Requests.Single().RequiredMechanism", "LOGIN", sasl.Requests.Single().RequiredMechanism);
        Assert.AreEqual("LOGIN", sasl.Requests.Single().RequiredMechanism);
        CollectionAssert.AreEqual(new[] { "Password:" }, sasl.Challenges);
    }

    [TestMethod]
    public async Task ExecuteAsync_ChallengeThatIsNotBase64_IsAnEmptyChallenge()
    {
        // Recording "authbad64": AUTH=LOGIN, "+ !!!" answered dQ==, then -ERR: exit 67.
        var sasl = PlainAndLogin();
        Pop3Run run = await RunAsync(
            Greeting + CapaReply + "+ !!!\r\n-ERR Command not recognized\r\n",
            mail: new MailRequestOptions { LoginOptions = "AUTH=LOGIN" },
            sasl: sasl);

        Diagnostics.Diff("sent", Capa + "AUTH LOGIN\r\ndQ==\r\n", run.Sent);
        Assert.AreEqual(Capa + "AUTH LOGIN\r\ndQ==\r\n", run.Sent);
        Diagnostics.AssertResult(TransferResult.Failure(CurlExitCode.LoginDenied, LoginDenied), run.Result);
        Assert.AreEqual(TransferResult.Failure(CurlExitCode.LoginDenied, LoginDenied), run.Result);
    }

    [TestMethod]
    [DataRow("-ERR bad\r\n", "AUTH PLAIN\r\n", false, DisplayName = "AUTH=-ERR bad")]
    [DataRow("+OK\r\n", "AUTH PLAIN\r\n", false, DisplayName = "+OK before the initial response")]
    [DataRow("+ YWJj\r\n+OK\r\n", "AUTH PLAIN AHUAcA==\r\n", true, DisplayName = "--sasl-ir, AUTH=+ YWJj")]
    [DataRow("+junk\r\n+OK yes\r\n", "AUTH PLAIN AHUAcA==\r\n", true, DisplayName = "--sasl-ir, AUTH=+junk then +OK yes")]
    public async Task ExecuteAsync_SaslExchangeFails_Exit67WithNoFallbackAndNoQuit(string authReplies, string sent, bool initialResponse)
    {
        // Recordings "autherr", "authokbare" (measured with LOGIN), "plainextra", "plainjunk".
        Pop3Run run = await RunAsync(
            Greeting + CapaReply + authReplies, mail: new MailRequestOptions { SaslInitialResponse = initialResponse }, sasl: PlainAndLogin());

        Diagnostics.Diff("sent", Capa + sent, run.Sent);
        Assert.AreEqual(Capa + sent, run.Sent);
        Diagnostics.AssertResult(TransferResult.Failure(CurlExitCode.LoginDenied, LoginDenied), run.Result);
        Assert.AreEqual(TransferResult.Failure(CurlExitCode.LoginDenied, LoginDenied), run.Result);
    }

    [TestMethod]
    public async Task ExecuteAsync_BearerTokenWithoutUser_AuthenticatesWithXOAuth2()
    {
        // Recording "bearernouser": --oauth2-bearer tok --sasl-ir, no -u.
        var sasl = new ScriptedSaslAuthenticator(("XOAUTH2", ["user=\u0001auth=Bearer tok\u0001\u0001"]));
        Pop3Run run = await RunAsync(
            PlainGreeting + "+OK\r\nUSER\r\nSASL XOAUTH2\r\n.\r\n+OK Authenticated\r\n" + ListReply + Bye,
            noCredential: true,
            mail: new MailRequestOptions { BearerToken = "tok", SaslInitialResponse = true },
            sasl: sasl);

        Diagnostics.Diff("sent", Capa + "AUTH XOAUTH2 dXNlcj0BYXV0aD1CZWFyZXIgdG9rAQE=\r\n" + List + Quit, run.Sent);
        Assert.AreEqual(Capa + "AUTH XOAUTH2 dXNlcj0BYXV0aD1CZWFyZXIgdG9rAQE=\r\n" + List + Quit, run.Sent);
        Diagnostics.AssertResult(TransferResult.Success(ListedBytes), run.Result);
        Assert.AreEqual(TransferResult.Success(ListedBytes), run.Result);
    }

    [TestMethod]
    public async Task ExecuteAsync_BearerTokenWithoutUserAndNoSaslChosen_Exit67WithoutUser()
    {
        // Recording "bearerfallback": --oauth2-bearer tok, CAPA offering USER only.
        Pop3Run run = await RunAsync(
            PlainGreeting + UserOnlyCapaReply, noCredential: true, mail: new MailRequestOptions { BearerToken = "tok" }, sasl: PlainAndLogin());

        Diagnostics.Diff("sent", Capa, run.Sent);
        Assert.AreEqual(Capa, run.Sent);
        Diagnostics.AssertResult(TransferResult.Failure(CurlExitCode.LoginDenied, LoginDenied), run.Result);
        Assert.AreEqual(TransferResult.Failure(CurlExitCode.LoginDenied, LoginDenied), run.Result);
    }

    [TestMethod]
    [DataRow(true, "AUTH EXTERNAL =\r\n", DisplayName = "upstream test886: --sasl-ir, = on the line")]
    [DataRow(false, "AUTH EXTERNAL\r\n\r\n", DisplayName = "upstream test884: an empty line after the continuation")]
    public async Task ExecuteAsync_ExternalNamedAndOfferedWithoutUser_AuthenticatesWithAnEmptyUserName(bool initialResponse, string sent)
    {
        // curl 8.21.0's tests 884 and 886: pop3://;AUTH=EXTERNAL@host/884, no -u (BL-1989).
        var sasl = new ScriptedSaslAuthenticator(("EXTERNAL", [string.Empty]));
        string replies = initialResponse ? "+OK\r\n" : "+ \r\n+OK\r\n";
        Pop3Run run = await RunAsync(
            Greeting + "+OK\r\nSASL EXTERNAL\r\n.\r\n" + replies + ListReply + Bye,
            noCredential: true,
            mail: new MailRequestOptions { LoginOptions = "AUTH=EXTERNAL", SaslInitialResponse = initialResponse },
            sasl: sasl);

        Diagnostics.Diff("sent", Capa + sent + List + Quit, run.Sent);
        Assert.AreEqual(Capa + sent + List + Quit, run.Sent);
        Assert.IsNull(sasl.Requests.Single().Credential);
        Assert.AreEqual("EXTERNAL", sasl.Requests.Single().RequiredMechanism);
    }

    [TestMethod]
    [DataRow("+OK\r\nSASL PLAIN\r\n.\r\n", "AUTH=EXTERNAL", DisplayName = "EXTERNAL named but not offered")]
    [DataRow("-ERR no\r\n", "AUTH=EXTERNAL", DisplayName = "EXTERNAL named, CAPA refused")]
    [DataRow("+OK\r\nSASL EXTERNAL\r\n.\r\n", "AUTH=PLAIN", DisplayName = "EXTERNAL offered, PLAIN named")]
    [DataRow("+OK\r\nSASL EXTERNAL\r\n.\r\n", null, DisplayName = "EXTERNAL offered, no login options")]
    public async Task ExecuteAsync_NoUserAndNoNamedExternalOffered_SendsNoLogin(string capaReply, string? loginOptions)
    {
        var sasl = new ScriptedSaslAuthenticator(("EXTERNAL", [string.Empty]));
        Pop3Run run = await RunAsync(
            Greeting + capaReply + ListReply + Bye,
            noCredential: true,
            mail: new MailRequestOptions { LoginOptions = loginOptions },
            sasl: sasl);

        Diagnostics.Diff("sent", Capa + List + Quit, run.Sent);
        Assert.AreEqual(Capa + List + Quit, run.Sent);
        Assert.IsEmpty(sasl.Requests);
    }

    [TestMethod]
    public async Task ExecuteAsync_LaterChallengeThatIsNotBase64_ReachesTheExchangeEmpty()
    {
        var sasl = PlainAndLogin();
        Pop3Run run = await RunAsync(
            Greeting + CapaReply + "+ VXNlcm5hbWU6\r\n+ !!!\r\n+OK\r\n" + ListReply + Bye,
            mail: new MailRequestOptions { LoginOptions = "AUTH=LOGIN" },
            sasl: sasl);

        Diagnostics.Diff("sent", Capa + "AUTH LOGIN\r\ndQ==\r\ncA==\r\n" + List + Quit, run.Sent);
        Assert.AreEqual(Capa + "AUTH LOGIN\r\ndQ==\r\ncA==\r\n" + List + Quit, run.Sent);
        CollectionAssert.AreEqual(new[] { string.Empty }, sasl.Challenges);
    }

    [TestMethod]
    [DataRow(false, "=", DisplayName = "explicit empty response: LOGIN's empty password")]
    [DataRow(true, "", DisplayName = "no message: DIGEST-MD5's answer to rspauth (upstream test869)")]
    public async Task ExecuteAsync_EmptyAnswerToAChallenge_IsEqualsOrAnEmptyLineAsTheExchangeSays(bool sendsEmptyLine, string line)
    {
        var sasl = new ScriptedSaslAuthenticator(("LOGIN", ["u", string.Empty])) { SendsLastAnswerAsEmptyLine = sendsEmptyLine };
        string expected = Capa + "AUTH LOGIN\r\ndQ==\r\n" + line + "\r\n" + List + Quit;

        Pop3Run run = await RunAsync(
            Greeting + CapaReply + "+ VXNlcm5hbWU6\r\n+ UGFzc3dvcmQ6\r\n+OK\r\n" + ListReply + Bye,
            mail: new MailRequestOptions { LoginOptions = "AUTH=LOGIN" },
            sasl: sasl);

        Diagnostics.Diff("sent", expected, run.Sent);
        Assert.AreEqual(expected, run.Sent);
    }

    [TestMethod]
    [DataRow(true, "AUTH EXTERNAL =\r\n", DisplayName = "--sasl-ir: = on the line")]
    [DataRow(false, "AUTH EXTERNAL\r\n\r\n", DisplayName = "no --sasl-ir: an empty line after the continuation")]
    public async Task ExecuteAsync_EmptyInitialResponse_IsEqualsInlineAndAnEmptyLineAfterTheContinuation(bool initialResponse, string sent)
    {
        // curl 8.22.0's tests 884 and 886: "=" on the AUTH line, an empty line after the "+".
        var sasl = new ScriptedSaslAuthenticator(("EXTERNAL", [string.Empty]));
        string replies = initialResponse ? "+OK\r\n" : "+ \r\n+OK\r\n";
        Pop3Run run = await RunAsync(
            Greeting + "+OK\r\nSASL EXTERNAL\r\n.\r\n" + replies + ListReply + Bye,
            new NetworkCredential("", ""),
            new MailRequestOptions { SaslInitialResponse = initialResponse },
            sasl);

        Diagnostics.Diff("sent", Capa + sent + List + Quit, run.Sent);
        Assert.AreEqual(Capa + sent + List + Quit, run.Sent);
    }

    [TestMethod]
    [DataRow(PlainGreeting, "+OK\r\nUSER\r\n.\r\n", DisplayName = "CAPA offering USER only")]
    [DataRow(PlainGreeting, "+OK\r\nuser\r\n.\r\n", DisplayName = "CAPA offering user")]
    [DataRow(PlainGreeting, "-ERR no\r\n", DisplayName = "CAPA=-ERR no")]
    [DataRow(PlainGreeting, "+OK\r\nSASL\r\nUSER\r\n.\r\n", DisplayName = "SASL listing no mechanism")]
    public async Task ExecuteAsync_NoTimestampAndNoSasl_SendsUserThenPass(string greeting, string capaReply)
    {
        // Recordings "useronly", "userlowonly", "capaerr", "capasaslnomech".
        Pop3Run run = await RunAsync(greeting + capaReply + "+OK User accepted\r\n+OK Logged in\r\n" + ListReply + Bye, sasl: PlainAndLogin());

        Diagnostics.Diff("sent", Capa + UserAndPass + List + Quit, run.Sent);
        Assert.AreEqual(Capa + UserAndPass + List + Quit, run.Sent);
        Diagnostics.AssertResult(TransferResult.Success(ListedBytes), run.Result);
        Assert.AreEqual(TransferResult.Success(ListedBytes), run.Result);
    }

    // Measured 2026-12-05 against System32 curl 8.23.0 (Unicode): -u é日:ü本 sends USER c3 a9 e6 97 a5 and PASS c3 bc e6 9c ac (BL-6416).
    [TestMethod]
    public async Task ExecuteAsync_NonAsciiCredentials_SendUserAndPassAsUtf8Bytes()
    {
        Pop3Run run = await RunAsync(
            PlainGreeting + UserOnlyCapaReply + "+OK\r\n+OK\r\n" + ListReply + Bye, new NetworkCredential("é日", "ü本"));

        string expected = Capa + "USER Ã©æ\u0097¥\r\nPASS Ã¼æ\u009C¬\r\n" + List + Quit;
        Diagnostics.Diff("sent", expected, run.Sent);
        Assert.AreEqual(expected, run.Sent);
    }

    [TestMethod]
    public async Task ExecuteAsync_EmptyUser_SendsUserWithNothingAfterIt()
    {
        // Recording "emptyuser": -u :p.
        Pop3Run run = await RunAsync(
            PlainGreeting + UserOnlyCapaReply + "+OK\r\n+OK\r\n" + ListReply + Bye, new NetworkCredential(string.Empty, "p"));

        Diagnostics.Diff("sent", Capa + "USER \r\nPASS p\r\n" + List + Quit, run.Sent);
        Assert.AreEqual(Capa + "USER \r\nPASS p\r\n" + List + Quit, run.Sent);
    }

    [TestMethod]
    [DataRow("+OK\r\nUSER\r\nAPOP\r\n.\r\n", DisplayName = "CAPA offering USER and APOP")]
    [DataRow(UserOnlyCapaReply, DisplayName = "CAPA offering USER only")]
    [DataRow("-ERR no\r\n", DisplayName = "CAPA=-ERR no")]
    [DataRow("+OK\r\nUSER\r\nSASL SCRAM-SHA-256\r\n.\r\n", DisplayName = "SASL offering no usable mechanism")]
    public async Task ExecuteAsync_TimestampAndNoSaslChosen_SendsApop(string capaReply)
    {
        // Recordings "apop", "tsuseronly", "capaerr-ts", "saslunusable".
        Pop3Run run = await RunAsync(Greeting + capaReply + "+OK Logged in\r\n" + ListReply + Bye, sasl: PlainAndLogin());

        Diagnostics.Diff("sent", Capa + Apop + List + Quit, run.Sent);
        Assert.AreEqual(Capa + Apop + List + Quit, run.Sent);
        Diagnostics.AssertResult(TransferResult.Success(ListedBytes), run.Result);
        Assert.AreEqual(TransferResult.Success(ListedBytes), run.Result);
    }

    [TestMethod]
    public async Task ExecuteAsync_NoAuthenticator_LogsInWithoutSasl()
    {
        Pop3Run run = await RunAsync(Greeting + CapaReply + "+OK Logged in\r\n" + ListReply + Bye);

        Diagnostics.Diff("sent", Capa + Apop + List + Quit, run.Sent);
        Assert.AreEqual(Capa + Apop + List + Quit, run.Sent);
    }

    [TestMethod]
    [DataRow("AUTH=+APOP", null, DisplayName = "--login-options AUTH=+APOP")]
    [DataRow("auth=+apop", null, DisplayName = "--login-options auth=+apop")]
    [DataRow(null, "pop3://u:p;AUTH=+APOP@127.0.0.1:18110/", DisplayName = "pop3://u:p;AUTH=+APOP@...")]
    [DataRow("AUTH=+APOP", "pop3://u:p;AUTH=PLAIN@127.0.0.1:18110/", DisplayName = "the command line wins")]
    public async Task ExecuteAsync_LoginOptionsAskForApop_SendsApopThoughSaslIsOffered(string? loginOptions, string? url)
    {
        // Recordings "forceapop", "apoplower", "urlapop".
        var sasl = PlainAndLogin();
        Pop3Run run = await RunAsync(
            Greeting + CapaReply + "+OK Logged in\r\n" + ListReply + Bye, mail: new MailRequestOptions { LoginOptions = loginOptions }, sasl: sasl, url: url ?? Url);

        Diagnostics.Diff("sent", Capa + Apop + List + Quit, run.Sent);
        Assert.AreEqual(Capa + Apop + List + Quit, run.Sent);
        Diagnostics.AssertValues("sasl.Requests count", 0, sasl.Requests.Count());
        Assert.IsEmpty(sasl.Requests);
    }

    [TestMethod]
    [DataRow(PlainGreeting, CapaReply, "AUTH=+APOP", DisplayName = "AUTH=+APOP, no timestamp")]
    [DataRow(Greeting, CapaReply, "AUTH=CRAM-MD5", DisplayName = "AUTH=CRAM-MD5, not offered")]
    [DataRow(PlainGreeting, "+OK\r\nTOP\r\n.\r\n", null, DisplayName = "no SASL, no timestamp, no USER")]
    public async Task ExecuteAsync_NoWayToLogIn_Exit67LoginDenied(string greeting, string capaReply, string? loginOptions)
    {
        // Recordings "forceapop-nots", "crammissing", "nothing": nothing sent after CAPA.
        Pop3Run run = await RunAsync(greeting + capaReply, mail: new MailRequestOptions { LoginOptions = loginOptions }, sasl: PlainAndLogin());

        Diagnostics.Diff("sent", Capa, run.Sent);
        Assert.AreEqual(Capa, run.Sent);
        Diagnostics.AssertResult(TransferResult.Failure(CurlExitCode.LoginDenied, LoginDenied), run.Result);
        Assert.AreEqual(TransferResult.Failure(CurlExitCode.LoginDenied, LoginDenied), run.Result);
    }

    [TestMethod]
    public async Task ExecuteAsync_SaslMechanismRequiredButNoAuthenticator_Exit67()
    {
        Pop3Run run = await RunAsync(Greeting + CapaReply, mail: new MailRequestOptions { LoginOptions = "AUTH=PLAIN" });

        Diagnostics.Diff("sent", Capa, run.Sent);
        Assert.AreEqual(Capa, run.Sent);
        Diagnostics.AssertResult(TransferResult.Failure(CurlExitCode.LoginDenied, LoginDenied), run.Result);
        Assert.AreEqual(TransferResult.Failure(CurlExitCode.LoginDenied, LoginDenied), run.Result);
    }

    [TestMethod]
    [DataRow("-ERR who\r\n", "USER u\r\n", "Access denied. -", DisplayName = "USER=-ERR who")]
    [DataRow("+junk\r\n", "USER u\r\n", "Access denied. *", DisplayName = "USER=+junk")]
    [DataRow("+OK User accepted\r\n-ERR denied\r\n", UserAndPass, "Access denied. -", DisplayName = "PASS=-ERR denied")]
    [DataRow("+OK User accepted\r\n+junk\r\n", UserAndPass, "Access denied. *", DisplayName = "PASS=+junk")]
    public async Task ExecuteAsync_UserOrPassRefused_Exit67AccessDenied(string replies, string sent, string message)
    {
        // Recordings "usererr", "userplus", "passerr", "passplus": no QUIT.
        Pop3Run run = await RunAsync(PlainGreeting + UserOnlyCapaReply + replies);

        Diagnostics.Diff("sent", Capa + sent, run.Sent);
        Assert.AreEqual(Capa + sent, run.Sent);
        Diagnostics.AssertResult(TransferResult.Failure(CurlExitCode.LoginDenied, message), run.Result);
        Assert.AreEqual(TransferResult.Failure(CurlExitCode.LoginDenied, message), run.Result);
    }

    [TestMethod]
    [DataRow("-ERR bad\r\n", "Authentication failed: 45", DisplayName = "APOP=-ERR bad")]
    [DataRow("+junk\r\n", "Authentication failed: 42", DisplayName = "APOP=+junk")]
    public async Task ExecuteAsync_ApopRefused_Exit67AuthenticationFailed(string reply, string message)
    {
        // Recordings "apoperr", "apopplus": no QUIT.
        Pop3Run run = await RunAsync(Greeting + UserOnlyCapaReply + reply);

        Diagnostics.Diff("sent", Capa + Apop, run.Sent);
        Assert.AreEqual(Capa + Apop, run.Sent);
        Diagnostics.AssertResult(TransferResult.Failure(CurlExitCode.LoginDenied, message), run.Result);
        Assert.AreEqual(TransferResult.Failure(CurlExitCode.LoginDenied, message), run.Result);
    }

    [TestMethod]
    public async Task ExecuteAsync_NoCredentials_SendsNoLogin()
    {
        // Recording "nocreds": no -u.
        var sasl = PlainAndLogin();
        Pop3Run run = await RunAsync(Greeting + CapaReply + ListReply + Bye, noCredential: true, sasl: sasl);

        Diagnostics.Diff("sent", Capa + List + Quit, run.Sent);
        Assert.AreEqual(Capa + List + Quit, run.Sent);
        Diagnostics.AssertValues("sasl.Requests count", 0, sasl.Requests.Count());
        Assert.IsEmpty(sasl.Requests);
    }

    [TestMethod]
    [DataRow("AUTH=USER", DisplayName = "--login-options AUTH=USER")]
    [DataRow("FOO=bar", DisplayName = "--login-options FOO=bar")]
    public async Task ExecuteAsync_LoginOptionsCurlRefuses_Exit3BeforeReadingOrSending(string loginOptions)
    {
        // Recordings "forceuser", "othopt": exit 3, nothing sent.
        Pop3Run run = await RunAsync(Greeting + CapaReply, mail: new MailRequestOptions { LoginOptions = loginOptions });

        Diagnostics.Diff("sent", string.Empty, run.Sent);
        Assert.AreEqual(string.Empty, run.Sent);
        Assert.AreEqual(
            TransferResult.Failure(CurlExitCode.UrlMalformat, "URL using bad/illegal format or missing URL"), run.Result);
    }

    [TestMethod]
    public async Task ExecuteAsync_ServerClosesDuringLogin_Exit56()
    {
        Pop3Run run = await RunAsync(PlainGreeting + UserOnlyCapaReply);

        Diagnostics.Diff("sent", Capa + "USER u\r\n", run.Sent);
        Assert.AreEqual(Capa + "USER u\r\n", run.Sent);
        Diagnostics.AssertResult(TransferResult.Failure(CurlExitCode.RecvError, Pop3SessionMessages.ResponseReadingFailed), run.Result);
        Assert.AreEqual(TransferResult.Failure(CurlExitCode.RecvError, Pop3SessionMessages.ResponseReadingFailed), run.Result);
    }

    [TestMethod]
    public async Task ExecuteAsync_CompleteNtlmExchange_LogsIn()
    {
        // BL-5014: Type-1, Type-2, Type-3, then +OK finishes the exchange.
        var sasl = new ScriptedSaslAuthenticator(("NTLM", ["T1", "T3"]));
        Pop3Run run = await RunAsync(Greeting + "+OK\r\nSASL NTLM\r\n.\r\n+ \r\n+ VDI=\r\n+OK Authenticated\r\n" + ListReply + Bye, sasl: sasl);

        Assert.AreEqual(Capa + "AUTH NTLM\r\nVDE=\r\nVDM=\r\n" + List + Quit, run.Sent);
        Assert.AreEqual(TransferResult.Success(ListedBytes), run.Result);
    }
    [TestMethod]
    [DataRow("LOGIN", "u", "AUTH LOGIN dQ==\r\n", DisplayName = "BL-5477 STD-156: LOGIN --sasl-ir, +OK before the password prompt")]
    [DataRow("CRAM-MD5", null, "AUTH CRAM-MD5\r\n", DisplayName = "BL-5477 STD-156: CRAM-MD5 --sasl-ir, +OK before the challenge")]
    [DataRow("DIGEST-MD5", null, "AUTH DIGEST-MD5\r\n", DisplayName = "BL-5810 STD-166: DIGEST-MD5 --sasl-ir, +OK before the challenge")]
    public async Task ExecuteAsync_SaslIrOkBeforeFirstChallenge_Exit67LoginDenied(string mechanism, string? initialResponse, string authLine)
    {
        var sasl = new RankedSaslAuthenticator((mechanism, initialResponse is null ? null : Encoding.ASCII.GetBytes(initialResponse), [Encoding.ASCII.GetBytes("p")]));
        Pop3Run run = await RunAsync(
            Greeting + "+OK\r\nSASL " + mechanism + "\r\n.\r\n+OK auth\r\n" + ListReply + Bye,
            mail: new MailRequestOptions { SaslInitialResponse = true, LoginOptions = "AUTH=" + mechanism },
            sasl: sasl);

        Assert.AreEqual(TransferResult.Failure(CurlExitCode.LoginDenied, LoginDenied), run.Result);
        Assert.AreEqual(Capa + authLine, run.Sent.Replace("QUIT\r\n", string.Empty, StringComparison.Ordinal));
    }

    private static ScriptedSaslAuthenticator PlainAndLogin() =>
        new(("PLAIN", ["\0u\0p"]), ("LOGIN", ["u", "p"]));

    private async Task<Pop3Run> RunAsync(
        string replies,
        NetworkCredential? credential = null,
        MailRequestOptions? mail = null,
        ISaslAuthenticator? sasl = null,
        string url = Url,
        bool noCredential = false)
    {
        int listEnd = replies.IndexOf(ListReply, StringComparison.Ordinal) + ListReply.Length;
        string[] reads = listEnd < ListReply.Length ? [replies] : [replies[..listEnd], replies[listEnd..]];
        var connection = new ScriptedConnection([.. reads.Where(read => read.Length > 0).Select(Encoding.Latin1.GetBytes)]);
        using var output = new MemoryStream();
        var progress = new RecordingProgress();
        var context = new TransferContext
        {
            Url = CurlUrl.Parse(url),
            Output = output,
            Progress = progress,
            Credentials = noCredential ? null : credential ?? UserP,
            Mail = mail,
        };
        var connector = new QueuedConnector(ConnectResult.Connected(connection));
        var tls = new QueuedTlsProvider();

        Diagnostics.ArrangeRun(url, connection.Script);
        Diagnostics.Arrange("credentials", context.Credentials is null ? "(none)" : context.Credentials.UserName + ":" + context.Credentials.Password);
        Diagnostics.Arrange("mail options", mail is null ? "(none)" : $"login options {Pop3Diagnostics.Show(mail.LoginOptions)}, bearer {Pop3Diagnostics.Show(mail.BearerToken)}, sasl ir {mail.SaslInitialResponse}");
        Diagnostics.Arrange("sasl", sasl is null ? "(no authenticator)" : "scripted");

        TransferResult result = StampedTimings.Without(await new Pop3ProtocolHandler(connector, tls, sasl).ExecuteAsync(context));
        var run = new Pop3Run(StampedTimings.Without(result), connection, connector, tls, output.ToArray(), progress);
        Diagnostics.ActRun(run);
        return run;
    }
}
