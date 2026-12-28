using System.Text;
using Curl.Original.Protocol.Ftp.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Original.Protocol.Ftp;

/// <summary>
/// Pins FTP over TLS against curl 8.21.0: <c>ftps://</c> (implicit TLS), and <c>AUTH</c>,
/// <c>PBSZ</c> and <c>PROT</c> on <c>ftp://</c> under <c>--ssl</c>, <c>--ssl-reqd</c> and
/// <c>--ftp-ssl-control</c>, with the exit code of every refusal. Every case was recorded
/// from real curl (the Schannel build) on 2026-09-27 with <c>Record-CurlExchange.ps1 -Ftp</c>
/// (with <c>-Tls</c> for <c>ftps</c>), which answers <c>AUTH</c> and <c>PROT P</c> by
/// wrapping its streams in TLS, serving the five bytes <c>hello</c> (BL-437, ADR-0102's
/// BL-437 addendum). The fake TLS provider stands a scripted connection in for each
/// secured one, so no test touches the network.
/// </summary>
[TestClass]
public sealed class FtpProtocolHandlerTlsTests
{
    public TestContext TestContext { get; set; } = null!;

    private const string Greeting = "220 Recorder ready\r\n";

    private const string LoggedIn = "331 Password required\r\n230 Logged in\r\n";

    private const string LogInSent = "USER anonymous\r\nPASS ftp@example.com\r\n";

    private const string AuthAccepted = "234 AUTH accepted\r\n";

    private const string Refused = "500 no\r\n";

    private const string Protected = "200 PBSZ=0\r\n200 Protection level set to P\r\n";

    private const string Pwd = "257 \"/\" is current directory\r\n";

    private const string Epsv = "229 Entering Extended Passive Mode (|||64396|)\r\n";

    /// <summary>The replies from <c>EPSV</c> through <c>QUIT</c> for the five-byte file.</summary>
    private const string Retrieved = Epsv + "200 Type set\r\n213 5\r\n150 Opening BINARY mode data connection\r\n226 Transfer complete\r\n221 Bye\r\n";

    /// <summary>What curl sent from <c>PWD</c> through <c>QUIT</c> for <c>a.txt</c>.</summary>
    private const string RetrieveSent = "PWD\r\nEPSV\r\nTYPE I\r\nSIZE a.txt\r\nRETR a.txt\r\n";

    [TestMethod]
    public async Task ExecuteAsync_FtpsUrl_ConnectsWithTlsToPort990AndProtectsTheData()
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        // curl -k ftps://127.0.0.1:18437/a.txt, here without the port
        // curl -v writes the data handshake's schannel: lines, so it reports to the transfer's events (BL-1084).
        var events = new RecordingTransferEvents();
        var securedData = Scripted("hello");
        TlsRun run = await RunAsync(diagnostics,
            "ftps://127.0.0.1/a.txt",
            Greeting + LoggedIn + Protected + Pwd + Retrieved,
            m => m.Events = events,
            ConnectResult.Connected(securedData));

        var expectedSent = LogInSent + "PBSZ 0\r\nPROT P\r\n" + RetrieveSent;
        diagnostics.DiffSent(expectedSent, run.Sent);
        Assert.AreEqual(expectedSent, run.Sent);
        Assert.AreEqual(new ConnectTarget("127.0.0.1", 990, true) { PoolScheme = "ftps" }, run.Connector.Targets[0] with { AcceptsKeptSession = null });
        Assert.AreEqual(new ConnectTarget("127.0.0.1", 64396, false), run.Connector.Targets[1]);
        Assert.AreSame(run.Data, run.Tls.Handshakes.Single().Plaintext);
        Assert.AreSame(events, run.Tls.HandshakeEvents.Single());
        Assert.AreEqual("127.0.0.1", run.Tls.Handshakes.Single().TargetHost);
        Assert.IsTrue(securedData.IsDisposed);
        Assert.AreEqual("hello", run.OutputText);
        var expectedResult = TransferResult.Success(5);
        diagnostics.Assert("result", expectedResult, run.Result);
        Assert.AreEqual(expectedResult, run.Result);
    }

    [TestMethod]
    public async Task ExecuteAsync_FtpsUrlWithPort_ConnectsToThatPort()
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        TlsRun run = await RunAsync(diagnostics,
            "ftps://127.0.0.1:18437/a.txt",
            Greeting + LoggedIn + Protected + Pwd + Retrieved,
            _ => { },
            ConnectResult.Connected(Scripted("hello")));

        Assert.AreEqual(new ConnectTarget("127.0.0.1", 18437, true) { PoolScheme = "ftps" }, run.Connector.Targets[0] with { AcceptsKeptSession = null });
        var expectedResult = TransferResult.Success(5);
        diagnostics.Assert("result", expectedResult, run.Result);
        Assert.AreEqual(expectedResult, run.Result);
    }

    [TestMethod]
    public async Task ExecuteAsync_FtpsUrlWithProtRefused_EndsWithExit64WithoutQuit()
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        // curl 8.23.0 -k ftps://host/, PROT P answered 534 Policy denies SSL: exit 64 and nothing
        // after PROT P, so no data moves in plaintext (upstream test1790, BL-6259).
        TlsRun run = await RunAsync(diagnostics,
            "ftps://127.0.0.1:18437/",
            Greeting + LoggedIn + "200 PBSZ=0\r\n534 Policy denies SSL\r\n" + Pwd + Retrieved,
            _ => { },
            data: "hello");

        var expectedSent = LogInSent + "PBSZ 0\r\nPROT P\r\n";
        diagnostics.DiffSent(expectedSent, run.Sent);
        Assert.AreEqual(expectedSent, run.Sent);
        Assert.HasCount(1, run.Connector.Targets);
        Assert.AreEqual(string.Empty, run.OutputText);
        var expectedResult = TransferResult.Failure(CurlExitCode.UseSslFailed, "Requested SSL level failed");
        diagnostics.Assert("result", expectedResult, run.Result);
        Assert.AreEqual(expectedResult, run.Result);
    }

    [TestMethod]
    public async Task ExecuteAsync_FtpsUrlUnderSslWithProtRefused_EndsWithExit64WithoutQuit()
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        // --ssl only tries TLS on ftp://; an ftps:// URL is TLS throughout, so its refused PROT P
        // still ends the transfer (BL-6259).
        TlsRun run = await RunAsync(diagnostics,
            "ftps://127.0.0.1:18437/a.txt",
            Greeting + LoggedIn + "200 PBSZ=0\r\n" + Refused + Pwd + Retrieved,
            context => context.SslLevel = TransportSecurityLevel.Try,
            data: "hello");

        var expectedSent = LogInSent + "PBSZ 0\r\nPROT P\r\n";
        diagnostics.DiffSent(expectedSent, run.Sent);
        Assert.AreEqual(expectedSent, run.Sent);
        var expectedResult = TransferResult.Failure(CurlExitCode.UseSslFailed, "Requested SSL level failed");
        diagnostics.Assert("result", expectedResult, run.Result);
        Assert.AreEqual(expectedResult, run.Result);
    }

    [TestMethod]
    public async Task ExecuteAsync_FtpsUrlUnderFtpSslControlWithProtCRefused_CarriesOn()
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        // --ftp-ssl-control asks for PROT C, plaintext data by request: its refusal changes nothing.
        TlsRun run = await RunAsync(diagnostics,
            "ftps://127.0.0.1:18437/a.txt",
            Greeting + LoggedIn + "200 PBSZ=0\r\n" + Refused + Pwd + Retrieved,
            context => context.FtpSslControlOnly = true,
            data: "hello");

        var expectedSent = LogInSent + "PBSZ 0\r\nPROT C\r\n" + RetrieveSent;
        diagnostics.DiffSent(expectedSent, run.Sent);
        Assert.AreEqual(expectedSent, run.Sent);
        var expectedResult = TransferResult.Success(5);
        diagnostics.Assert("result", expectedResult, run.Result);
        Assert.AreEqual(expectedResult, run.Result);
    }

    [TestMethod]
    public async Task ExecuteAsync_SslWithProtRefused_TransfersTheDataInPlaintextAndWarns()
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        // curl -k --ssl ftp://127.0.0.1:18437/a.txt, PROT answered 500 no: --ssl only tries TLS,
        // so the data goes on in plaintext (exit 0), with a warning in Curl's own log.
        var log = new RecordingDiagnosticLog(DiagnosticLogLevel.Warning);
        var securedControl = Scripted(LoggedIn + "200 PBSZ=0\r\n" + Refused + Pwd + Retrieved);
        TlsRun run = await RunAsync(diagnostics,
            "ftp://127.0.0.1:18437/a.txt",
            Greeting + AuthAccepted,
            context =>
            {
                context.SslLevel = TransportSecurityLevel.Try;
                context.DiagnosticLog = log;
            },
            [ConnectResult.Connected(securedControl)],
            "hello");

        Assert.AreEqual(LogInSent + "PBSZ 0\r\nPROT P\r\n" + RetrieveSent, Encoding.Latin1.GetString(securedControl.Sent));
        Assert.AreEqual("hello", run.OutputText);
        CollectionAssert.AreEqual(new[] { "PROT P refused; data connections stay plaintext" }, log.At(DiagnosticLogLevel.Warning));
        var expectedResult = TransferResult.Success(5);
        diagnostics.Assert("result", expectedResult, run.Result);
        Assert.AreEqual(expectedResult, run.Result);
    }

    [TestMethod]
    public async Task ExecuteAsync_SslReqd_SendsAuthSslThenCarriesOnOverTheSecuredControl()
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        // curl -k --ssl-reqd ftp://127.0.0.1:18437/a.txt
        var securedControl = Scripted(LoggedIn + Protected + Pwd + Retrieved);
        var securedData = Scripted("hello");
        TlsRun run = await RunAsync(diagnostics,
            "ftp://127.0.0.1:18437/a.txt",
            Greeting + AuthAccepted,
            context => context.SslLevel = TransportSecurityLevel.Required,
            ConnectResult.Connected(securedControl),
            ConnectResult.Connected(securedData));

        var expectedSent = "AUTH SSL\r\n";
        diagnostics.DiffSent(expectedSent, run.Sent);
        Assert.AreEqual(expectedSent, run.Sent);
        Assert.AreEqual(LogInSent + "PBSZ 0\r\nPROT P\r\n" + RetrieveSent, Encoding.Latin1.GetString(securedControl.Sent));
        Assert.AreEqual(new ConnectTarget("127.0.0.1", 18437, false) { PoolScheme = "ftp" }, run.Connector.Targets[0] with { AcceptsKeptSession = null });
        Assert.AreSame(run.Control, run.Tls.Handshakes[0].Plaintext);
        Assert.AreSame(run.Data, run.Tls.Handshakes[1].Plaintext);
        Assert.IsTrue(securedControl.IsDisposed);
        Assert.AreEqual("hello", run.OutputText);
        var expectedResult = TransferResult.Success(5);
        diagnostics.Assert("result", expectedResult, run.Result);
        Assert.AreEqual(expectedResult, run.Result);
    }

    [TestMethod]
    public async Task ExecuteAsync_AuthSslRefusedAndAuthTls334_UpgradesAfterAuthTls()
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        // curl -k --ssl ftp://127.0.0.1:18437/a.txt, AUTH SSL answered 500 no and AUTH TLS 334:
        // curl takes 334 as acceptance and starts the handshake.
        var securedControl = Scripted(LoggedIn + Protected + Pwd + Retrieved);
        TlsRun run = await RunAsync(diagnostics,
            "ftp://127.0.0.1:18437/a.txt",
            Greeting + Refused + ScriptedConnection.NextRead + "334 ok\r\n",
            context => context.SslLevel = TransportSecurityLevel.Try,
            ConnectResult.Connected(securedControl),
            ConnectResult.Connected(Scripted("hello")));

        var expectedSent = "AUTH SSL\r\nAUTH TLS\r\n";
        diagnostics.DiffSent(expectedSent, run.Sent);
        Assert.AreEqual(expectedSent, run.Sent);
        var expectedResult = TransferResult.Success(5);
        diagnostics.Assert("result", expectedResult, run.Result);
        Assert.AreEqual(expectedResult, run.Result);
    }

    [TestMethod]
    public async Task ExecuteAsync_SslReqdAndAuthRefused_EndsWithExit64WithoutQuit()
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        // curl -k --ssl-reqd ftp://127.0.0.1:18437/a.txt, AUTH answered 500 no
        TlsRun run = await RunAsync(diagnostics,
            "ftp://127.0.0.1:18437/a.txt",
            Greeting + Refused + ScriptedConnection.NextRead + Refused + ScriptedConnection.NextRead,
            context => context.SslLevel = TransportSecurityLevel.Required);

        var expectedSent = "AUTH SSL\r\nAUTH TLS\r\n";
        diagnostics.DiffSent(expectedSent, run.Sent);
        Assert.AreEqual(expectedSent, run.Sent);
        var expectedResult = TransferResult.Failure(CurlExitCode.UseSslFailed, "Requested SSL level failed");
        diagnostics.Assert("result", expectedResult, run.Result);
        Assert.AreEqual(expectedResult, run.Result);
        Assert.AreEqual(500, run.Report?.ResponseCode);
    }

    [TestMethod]
    public async Task ExecuteAsync_FtpSslControlAndAuthRefused_EndsWithExit64()
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        // curl -k --ssl --ftp-ssl-control ftp://127.0.0.1:18437/a.txt, AUTH answered 500 no:
        // --ftp-ssl-control outranks --ssl.
        TlsRun run = await RunAsync(diagnostics,
            "ftp://127.0.0.1:18437/a.txt",
            Greeting + Refused + ScriptedConnection.NextRead + Refused + ScriptedConnection.NextRead,
            context =>
            {
                context.SslLevel = TransportSecurityLevel.Try;
                context.FtpSslControlOnly = true;
            });

        var expectedSent = "AUTH SSL\r\nAUTH TLS\r\n";
        diagnostics.DiffSent(expectedSent, run.Sent);
        Assert.AreEqual(expectedSent, run.Sent);
        var expectedResult = TransferResult.Failure(CurlExitCode.UseSslFailed, "Requested SSL level failed");
        diagnostics.Assert("result", expectedResult, run.Result);
        Assert.AreEqual(expectedResult, run.Result);
    }

    [TestMethod]
    public async Task ExecuteAsync_SslAndAuthRefused_CarriesOnInPlaintext()
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        // curl -k --ssl ftp://127.0.0.1:18437/a.txt, AUTH answered 500 no: exit 0, no PBSZ.
        TlsRun run = await RunAsync(diagnostics,
            "ftp://127.0.0.1:18437/a.txt",
            Greeting + Refused + ScriptedConnection.NextRead + Refused + ScriptedConnection.NextRead + LoggedIn + Pwd + Retrieved,
            context => context.SslLevel = TransportSecurityLevel.Try,
            data: "hello");

        var expectedSent = "AUTH SSL\r\nAUTH TLS\r\n" + LogInSent + RetrieveSent;
        diagnostics.DiffSent(expectedSent, run.Sent);
        Assert.AreEqual(expectedSent, run.Sent);
        Assert.IsEmpty(run.Tls.Handshakes);
        var expectedResult = TransferResult.Success(5);
        diagnostics.Assert("result", expectedResult, run.Result);
        Assert.AreEqual(expectedResult, run.Result);
    }

    [TestMethod]
    [DataRow("500 no", TransportSecurityLevel.Try, DisplayName = "--ssl, AUTH SSL=500 with more replies pipelined")]
    [DataRow("234 AUTH accepted", TransportSecurityLevel.Required, DisplayName = "--ssl-reqd, AUTH SSL=234 with more replies pipelined")]
    public async Task ExecuteAsync_AuthReplyWithMoreRepliesPipelined_FailsWithExit8SendingNothingMore(string authReply, TransportSecurityLevel sslLevel)
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        // Upstream test983: a reply pipelined behind AUTH's is exit 8, with no handshake and no QUIT.
        TlsRun run = await RunAsync(diagnostics,
            "ftp://127.0.0.1:18437/a.txt",
            Greeting + authReply + "\r\n" + LoggedIn + Pwd,
            context => context.SslLevel = sslLevel);

        var expectedSent = "AUTH SSL\r\n";
        diagnostics.DiffSent(expectedSent, run.Sent);
        Assert.AreEqual(expectedSent, run.Sent);
        Assert.IsEmpty(run.Tls.Handshakes);
        var expectedResult = TransferResult.Failure(CurlExitCode.WeirdServerReply, "Weird server reply");
        diagnostics.Assert("result", expectedResult, run.Result);
        Assert.AreEqual(expectedResult, run.Result);
    }

    [TestMethod]
    public async Task ExecuteAsync_LoggedInGreetingUnderSslReqdAndAuthRefused_SendsAuthAndEndsWithExit64()
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        // Upstream test986: a 230 greeting under --ssl-reqd is taken as a 220, so AUTH is still sent.
        TlsRun run = await RunAsync(diagnostics,
            "ftp://127.0.0.1:18437/a.txt",
            "230 welcome without password\r\n" + Refused + ScriptedConnection.NextRead + Refused,
            context => context.SslLevel = TransportSecurityLevel.Required);

        var expectedSent = "AUTH SSL\r\nAUTH TLS\r\n";
        diagnostics.DiffSent(expectedSent, run.Sent);
        Assert.AreEqual(expectedSent, run.Sent);
        var expectedResult = TransferResult.Failure(CurlExitCode.UseSslFailed, "Requested SSL level failed");
        diagnostics.Assert("result", expectedResult, run.Result);
        Assert.AreEqual(expectedResult, run.Result);
    }

    [TestMethod]
    public async Task ExecuteAsync_LoggedInGreetingUnderSsl_SkipsAuthAndLogIn()
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        // --ssl only tries TLS, so a 230 greeting is taken as logged in, as curl 8.21.0 does.
        TlsRun run = await RunAsync(diagnostics,
            "ftp://127.0.0.1:18437/a.txt",
            "230 welcome without password\r\n" + Pwd + Retrieved,
            context => context.SslLevel = TransportSecurityLevel.Try,
            data: "hello");

        diagnostics.DiffSent(RetrieveSent, run.Sent);
        Assert.AreEqual(RetrieveSent, run.Sent);
        Assert.IsEmpty(run.Tls.Handshakes);
        var expectedResult = TransferResult.Success(5);
        diagnostics.Assert("result", expectedResult, run.Result);
        Assert.AreEqual(expectedResult, run.Result);
    }

    [TestMethod]
    public async Task ExecuteAsync_FtpSslControl_SendsProtCAndLeavesTheDataInPlaintext()
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        // curl -k --ftp-ssl-control ftp://127.0.0.1:18437/a.txt. The command line also makes
        // SslLevel Required, which must not turn PROT C into PROT P (upstream test407, BL-2237).
        var securedControl = Scripted(LoggedIn + "200 PBSZ=0\r\n200 Protection level set to C\r\n" + Pwd + Retrieved);
        TlsRun run = await RunAsync(diagnostics,
            "ftp://127.0.0.1:18437/a.txt",
            Greeting + AuthAccepted,
            context =>
            {
                context.SslLevel = TransportSecurityLevel.Required;
                context.FtpSslControlOnly = true;
            },
            [ConnectResult.Connected(securedControl)],
            "hello");

        Assert.AreEqual(LogInSent + "PBSZ 0\r\nPROT C\r\n" + RetrieveSent, Encoding.Latin1.GetString(securedControl.Sent));
        Assert.AreEqual(1, run.Tls.Handshakes.Count);
        var expectedResult = TransferResult.Success(5);
        diagnostics.Assert("result", expectedResult, run.Result);
        Assert.AreEqual(expectedResult, run.Result);
    }

    [TestMethod]
    public async Task ExecuteAsync_FtpSslControlAndProtCRefused_CarriesOn()
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        // curl -k --ftp-ssl-control ftp://127.0.0.1:18437/a.txt, PROT answered 500 no: exit 0.
        var securedControl = Scripted(LoggedIn + "200 PBSZ=0\r\n" + Refused + Pwd + Retrieved);
        TlsRun run = await RunAsync(diagnostics,
            "ftp://127.0.0.1:18437/a.txt",
            Greeting + AuthAccepted,
            context => context.FtpSslControlOnly = true,
            [ConnectResult.Connected(securedControl)],
            "hello");

        var expectedResult = TransferResult.Success(5);
        diagnostics.Assert("result", expectedResult, run.Result);
        Assert.AreEqual(expectedResult, run.Result);
    }

    [TestMethod]
    public async Task ExecuteAsync_SslReqd_SendsProtP()
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        // curl -k --ssl-reqd --ftp-ssl-control ftp://127.0.0.1:18437/a.txt: --ssl-reqd outranks
        // it, so the context carries SslLevel Required without FtpSslControlOnly.
        var securedControl = Scripted(LoggedIn + Protected + Pwd + Retrieved);
        TlsRun run = await RunAsync(diagnostics,
            "ftp://127.0.0.1:18437/a.txt",
            Greeting + AuthAccepted,
            context => context.SslLevel = TransportSecurityLevel.Required,
            ConnectResult.Connected(securedControl),
            ConnectResult.Connected(Scripted("hello")));

        StringAssert.Contains(Encoding.Latin1.GetString(securedControl.Sent), "PROT P\r\n");
        var expectedResult = TransferResult.Success(5);
        diagnostics.Assert("result", expectedResult, run.Result);
        Assert.AreEqual(expectedResult, run.Result);
    }

    [TestMethod]
    public async Task ExecuteAsync_SslReqdAndProtRefused_EndsWithExit64WithoutQuit()
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        // curl -k --ssl-reqd ftp://127.0.0.1:18437/a.txt, PROT answered 500 no
        var securedControl = Scripted(LoggedIn + "200 PBSZ=0\r\n" + Refused);
        TlsRun run = await RunAsync(diagnostics,
            "ftp://127.0.0.1:18437/a.txt",
            Greeting + AuthAccepted,
            context => context.SslLevel = TransportSecurityLevel.Required,
            ConnectResult.Connected(securedControl));

        Assert.AreEqual(LogInSent + "PBSZ 0\r\nPROT P\r\n", Encoding.Latin1.GetString(securedControl.Sent));
        var expectedResult = TransferResult.Failure(CurlExitCode.UseSslFailed, "Requested SSL level failed");
        diagnostics.Assert("result", expectedResult, run.Result);
        Assert.AreEqual(expectedResult, run.Result);
    }

    [TestMethod]
    public async Task ExecuteAsync_PbszRefused_CarriesOn()
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        // curl -k --ssl-reqd ftp://127.0.0.1:18437/a.txt, PBSZ answered 500 no: exit 0.
        var securedControl = Scripted(LoggedIn + Refused + "200 Protection level set to P\r\n" + Pwd + Retrieved);
        TlsRun run = await RunAsync(diagnostics,
            "ftp://127.0.0.1:18437/a.txt",
            Greeting + AuthAccepted,
            context => context.SslLevel = TransportSecurityLevel.Required,
            ConnectResult.Connected(securedControl),
            ConnectResult.Connected(Scripted("hello")));

        var expectedResult = TransferResult.Success(5);
        diagnostics.Assert("result", expectedResult, run.Result);
        Assert.AreEqual(expectedResult, run.Result);
    }

    [TestMethod]
    public async Task ExecuteAsync_ControlHandshakeFails_EndsWithItsExitCodeAndSendsNothingMore()
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        // curl --ssl-reqd ftp://127.0.0.1:18437/a.txt without -k: the certificate is refused.
        TlsRun run = await RunAsync(diagnostics,
            "ftp://127.0.0.1:18437/a.txt",
            Greeting + AuthAccepted,
            context => context.SslLevel = TransportSecurityLevel.Required,
            ConnectResult.Failed(CurlExitCode.PeerFailedVerification, "schannel: SEC_E_UNTRUSTED_ROOT (0x80090325)"));

        var expectedSent = "AUTH SSL\r\n";
        diagnostics.DiffSent(expectedSent, run.Sent);
        Assert.AreEqual(expectedSent, run.Sent);
        Assert.IsTrue(run.Control.IsDisposed);
        Assert.AreEqual(
            TransferResult.Failure(CurlExitCode.PeerFailedVerification, "schannel: SEC_E_UNTRUSTED_ROOT (0x80090325)"),
            run.Result);
    }

    [TestMethod]
    public async Task ExecuteAsync_DataHandshakeFails_EndsWithItsExitCodeWithoutQuit()
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        TlsRun run = await RunAsync(diagnostics,
            "ftps://127.0.0.1:18437/a.txt",
            Greeting + LoggedIn + Protected + Pwd + Retrieved,
            _ => { },
            ConnectResult.Failed(CurlExitCode.SslConnectError, "schannel: failed to receive handshake"));

        // The handshake starts at connect but its result is read after the transfer command (STD-157, BL-5478).
        var expectedSent = LogInSent + "PBSZ 0\r\nPROT P\r\nPWD\r\nEPSV\r\nTYPE I\r\nSIZE a.txt\r\nRETR a.txt\r\n";
        diagnostics.DiffSent(expectedSent, run.Sent);
        Assert.AreEqual(expectedSent, run.Sent);
        Assert.IsTrue(run.Data.IsDisposed);
        var expectedResult = TransferResult.Failure(CurlExitCode.SslConnectError, "schannel: failed to receive handshake");
        diagnostics.Assert("result", expectedResult, run.Result);
        Assert.AreEqual(expectedResult, run.Result);
    }

    [TestMethod]
    public async Task ExecuteAsync_PassiveProtP_StartsTheDataHandshakeBeforeTheTransferCommand()
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        // curl 8.22.0 -v -k --ssl-reqd ftp://127.0.0.1:18021/a.txt sends TYPE I, SIZE and RETR
        // before the data connection's handshake completes, so a server that starts data TLS
        // only after RETR (vsftpd, proftpd) is served (CGR-005, BL-3534).
        var events = new RecordingTransferEvents();
        var securedControl = Scripted(LoggedIn + Protected + Pwd + Retrieved);
        var tls = new QueuedTlsProvider(ConnectResult.Connected(securedControl), ConnectResult.Connected(Scripted("hello")));
        var headersAtHandshake = new List<string[]>();
        diagnostics.ArrangeFtp("ftp://127.0.0.1:18021/a.txt", Greeting + AuthAccepted);
        diagnostics.Arrange("ssl level", TransportSecurityLevel.Required);
        tls.BeforeEachHandshake = () => headersAtHandshake.Add([.. events.Headers]);
        var connector = new QueuedConnector(
            ConnectResult.Connected(Scripted(Greeting + AuthAccepted)),
            ConnectResult.Connected(new ScriptedConnection()));
        TransferContext context = MutableContext.Build(
            new TransferContext { Url = CurlUrl.Parse("ftp://127.0.0.1:18021/a.txt"), Output = new MemoryStream() },
            m =>
            {
                m.SslLevel = TransportSecurityLevel.Required;
                m.Events = events;
            });

        TransferResult result = await new FtpProtocolHandler(connector, new QueuedListener(), tls).ExecuteAsync(context);

        diagnostics.ActResult(result);
        diagnostics.Assert("header before the second handshake", "< 229 Entering Extended Passive Mode (|||64396|)\r\n", headersAtHandshake[1][^1]);
        Assert.AreEqual("< 229 Entering Extended Passive Mode (|||64396|)\r\n", headersAtHandshake[1][^1]);
        Assert.AreEqual(TransferResult.Success(5), result with { Report = null });
    }

    [TestMethod]
    public async Task ExecuteAsync_ActiveProtP_RunsTheDataHandshakeAfterTheAccept()
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        // curl -k --ssl-reqd -P - ftp://127.0.0.1:18437/a.txt: the server connects back only
        // after RETR, so the handshake runs over the accepted connection.
        var accepted = new ScriptedConnection();
        var pending = new ScriptedPendingConnection(new System.Net.IPEndPoint(System.Net.IPAddress.Loopback, 56703), ConnectResult.Connected(accepted));
        var controlLocal = new System.Net.IPEndPoint(System.Net.IPAddress.Loopback, 55129);
        var securedControl = new ScriptedConnection(Encoding.Latin1.GetBytes(
            LoggedIn + Protected + Pwd + "200 EPRT command successful\r\n200 Type set\r\n213 5\r\n150 Opening BINARY mode data connection\r\n226 Transfer complete\r\n221 Bye\r\n"))
        {
            LocalEndPoint = controlLocal,
        };
        diagnostics.ArrangeFtp("ftp://127.0.0.1:18437/a.txt", Greeting + AuthAccepted);
        diagnostics.Arrange("option", "--ssl-reqd -P -");

        var tls = new QueuedTlsProvider(ConnectResult.Connected(securedControl), ConnectResult.Connected(Scripted("hello")));
        var control = new ScriptedConnection(Encoding.Latin1.GetBytes(Greeting + AuthAccepted))
        {
            LocalEndPoint = controlLocal,
        };
        var connector = new QueuedConnector(ConnectResult.Connected(control));
        TransferContext context = MutableContext.Build(
            new TransferContext { Url = CurlUrl.Parse("ftp://127.0.0.1:18437/a.txt"), Output = new MemoryStream() },
            m =>
            {
                m.SslLevel = TransportSecurityLevel.Required;
                m.FtpPort = "-";
            });

        TransferResult result = await new FtpProtocolHandler(connector, new QueuedListener(ListenResult.Listening(pending)), tls).ExecuteAsync(context);

        diagnostics.ActResult(result);
        diagnostics.Assert("data handshake ran over the accepted connection", true, ReferenceEquals(accepted, tls.Handshakes[1].Plaintext));
        Assert.AreSame(accepted, tls.Handshakes[1].Plaintext);
        StringAssert.Contains(Encoding.Latin1.GetString(securedControl.Sent), "RETR a.txt\r\n");
        Assert.AreEqual(TransferResult.Success(5), result with { Report = null });
    }

    [TestMethod]
    public async Task ExecuteAsync_ActiveProtPServerAlreadyConnected_StartsTheDataHandshakeBeforeTheTransferReply()
    {
        await RunActiveHandshakeBeforeReplyAsync(hasConnectionWaiting: true);
    }

    [TestMethod]
    public async Task ExecuteAsync_ActiveProtP_StartsTheDataHandshakeBeforeTheTransferReply()
    {
        await RunActiveHandshakeBeforeReplyAsync(hasConnectionWaiting: false);
    }

    private static async Task RunActiveHandshakeBeforeReplyAsync(bool hasConnectionWaiting)
    {
        // STD-175: a server may finish its data handshake before it sends 150, so the client
        // must accept and start its handshake while the reply is still awaited.
        using var cancel = new CancellationTokenSource();
        var accepted = new ScriptedConnection();
        var pending = new ScriptedPendingConnection(new System.Net.IPEndPoint(System.Net.IPAddress.Loopback, 56703), ConnectResult.Connected(accepted)) { HasConnectionWaiting = hasConnectionWaiting };
        var controlLocal = new System.Net.IPEndPoint(System.Net.IPAddress.Loopback, 55129);
        var securedControl = new ScriptedConnection(Encoding.Latin1.GetBytes(
            LoggedIn + Protected + Pwd + "200 EPRT command successful\r\n200 Type set\r\n213 5\r\n"))
        {
            LocalEndPoint = controlLocal,
            HangsWhenExhausted = true,
        };
        var tls = new QueuedTlsProvider(ConnectResult.Connected(securedControl), ConnectResult.Connected(Scripted("hello")));
        int handshakesWhenReplyAwaited = -1;
        securedControl.OnReadHangs = () =>
        {
            handshakesWhenReplyAwaited = tls.Handshakes.Count;
            cancel.Cancel();
        };
        var control = new ScriptedConnection(Encoding.Latin1.GetBytes(Greeting + AuthAccepted))
        {
            LocalEndPoint = controlLocal,
        };
        var connector = new QueuedConnector(ConnectResult.Connected(control));
        TransferContext context = MutableContext.Build(
            new TransferContext { Url = CurlUrl.Parse("ftp://127.0.0.1:18437/a.txt"), Output = new MemoryStream(), CancellationToken = cancel.Token },
            m =>
            {
                m.SslLevel = TransportSecurityLevel.Required;
                // A clock that never moves: only the cancellation ends the transfer, so no test waits on the server response timeout (BL-7520).
                m.TimeProvider = new SteppingTimeProvider();
                m.CancellationToken = cancel.Token;
                m.FtpPort = "-";
            });

        await Assert.ThrowsAsync<OperationCanceledException>(async () => await new FtpProtocolHandler(connector, new QueuedListener(ListenResult.Listening(pending)), tls).ExecuteAsync(context));

        Assert.AreEqual(2, handshakesWhenReplyAwaited);
        Assert.AreSame(accepted, tls.Handshakes[1].Plaintext);
    }

    [TestMethod]
    public async Task ExecuteAsync_UploadAndDataHandshakeFails_EndsWithItsExitCode()
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        TlsRun run = await RunAsync(diagnostics,
            "ftps://127.0.0.1:18437/u.txt",
            Greeting + LoggedIn + Protected + Pwd + Epsv + "200 Type set\r\n150 Opening BINARY mode data connection\r\n",
            context => context.Upload = new MemoryStream([1]),
            ConnectResult.Failed(CurlExitCode.SslConnectError, "schannel: failed to receive handshake"));

        var expectedResult = TransferResult.Failure(CurlExitCode.SslConnectError, "schannel: failed to receive handshake");
        diagnostics.Assert("result", expectedResult, run.Result);
        Assert.AreEqual(expectedResult, run.Result);
    }

    [TestMethod]
    public async Task ExecuteAsync_UploadOverFtps_WritesTheFileToTheSecuredDataConnection()
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        var securedData = new ScriptedConnection();
        TlsRun run = await RunAsync(diagnostics,
            "ftps://127.0.0.1:18437/u.txt",
            Greeting + LoggedIn + Protected + Pwd + Epsv + "200 Type set\r\n150 Opening BINARY mode data connection\r\n226 Transfer complete\r\n221 Bye\r\n",
            context => context.Upload = new MemoryStream(Encoding.Latin1.GetBytes("hello")),
            ConnectResult.Connected(securedData));

        Assert.AreEqual("hello", Encoding.Latin1.GetString(securedData.Sent));
        Assert.IsEmpty(run.Data.Sent);
        var expectedResult = TransferResult.Success(5);
        diagnostics.Assert("result", expectedResult, run.Result);
        Assert.AreEqual(expectedResult, run.Result);
    }

    [TestMethod]
    public async Task ExecuteAsync_LoggedInByTheGreeting_SkipsAuth()
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        // A 230 greeting logs in at once; curl 8.21.0 sends AUTH only after a 220.
        TlsRun run = await RunAsync(diagnostics,
            "ftp://127.0.0.1:18437/a.txt",
            "230 Logged in\r\n" + Pwd + Retrieved,
            context => context.SslLevel = TransportSecurityLevel.Try,
            data: "hello");

        var expectedSent = RetrieveSent;
        diagnostics.DiffSent(expectedSent, run.Sent);
        Assert.AreEqual(expectedSent, run.Sent);
        var expectedResult = TransferResult.Success(5);
        diagnostics.Assert("result", expectedResult, run.Result);
        Assert.AreEqual(expectedResult, run.Result);
    }

    [TestMethod]
    public async Task ExecuteAsync_HandlerWithoutTls_EndsAnAcceptedAuthWithExit64()
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        // A handler built with a connector only cannot secure the control connection.
        diagnostics.ArrangeFtp("ftp://127.0.0.1:18437/a.txt", Greeting + AuthAccepted);
        diagnostics.Arrange("ssl level", TransportSecurityLevel.Try);
        var control = Scripted(Greeting + AuthAccepted);
        var context = new TransferContext
        {
            Url = CurlUrl.Parse("ftp://127.0.0.1:18437/a.txt"),
            Output = new MemoryStream(),
            SslLevel = TransportSecurityLevel.Try,
        };

        TransferResult result = await new FtpProtocolHandler(new QueuedConnector(ConnectResult.Connected(control))).ExecuteAsync(context);

        diagnostics.ActResult(result);
        diagnostics.DiffSent("AUTH SSL\r\n", Encoding.Latin1.GetString(control.Sent));
        Assert.AreEqual("AUTH SSL\r\n", Encoding.Latin1.GetString(control.Sent));
        Assert.IsTrue(control.IsDisposed);
        Assert.AreEqual(TransferResult.Failure(CurlExitCode.UseSslFailed, "Requested SSL level failed"), result with { Report = null });
    }

    [TestMethod]
    public void SupportedSchemes_HandlerWithListenerAndTls_ServesFtpAndFtps()
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("handler", "connector, listener and TLS provider");
        var handler = new FtpProtocolHandler(new QueuedConnector(), new QueuedListener(), new QueuedTlsProvider());
        string[] schemes = handler.SupportedSchemes.ToArray();
        diagnostics.Act("supported schemes", string.Join(",", schemes));

        diagnostics.Assert("supported schemes", "ftp,ftps", string.Join(",", schemes));
        CollectionAssert.AreEqual(new[] { "ftp", "ftps" }, schemes);
    }

    [TestMethod]
    public void SupportedSchemes_HandlerWithConnectorOnly_ServesFtpOnly()
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("handler", "connector only");
        var handler = new FtpProtocolHandler(new QueuedConnector());
        string[] schemes = handler.SupportedSchemes.ToArray();
        diagnostics.Act("supported schemes", string.Join(",", schemes));

        diagnostics.Assert("supported schemes", "ftp", string.Join(",", schemes));
        CollectionAssert.AreEqual(new[] { "ftp" }, schemes);
    }

    [TestMethod]
    public void Constructor_NullListener_Throws()
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("listener", "null");

        var thrown = Assert.ThrowsExactly<ArgumentNullException>(() => new FtpProtocolHandler(new QueuedConnector(), null!, new QueuedTlsProvider()));

        diagnostics.Act("throws", thrown.GetType().Name);
        diagnostics.Assert("exception parameter", "listener", thrown.ParamName);
    }

    [TestMethod]
    public void Constructor_NullTlsProvider_Throws()
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("TLS provider", "null");

        var thrown = Assert.ThrowsExactly<ArgumentNullException>(() => new FtpProtocolHandler(new QueuedConnector(), new QueuedListener(), null!));

        diagnostics.Act("throws", thrown.GetType().Name);
        diagnostics.Assert("exception parameter", "tlsProvider", thrown.ParamName);
    }

    private static ScriptedConnection Scripted(string text) => new(Encoding.Latin1.GetBytes(text));

    private static Task<TlsRun> RunAsync(TestDiagnostics diagnostics, string url, string replies, Action<MutableContext> adjust, params ConnectResult[] handshakes) =>
        RunAsync(diagnostics, url, replies, adjust, handshakes, string.Empty);

    private static Task<TlsRun> RunAsync(TestDiagnostics diagnostics, string url, string replies, Action<MutableContext> adjust, string data) =>
        RunAsync(diagnostics, url, replies, adjust, [], data);

    private static async Task<TlsRun> RunAsync(
        TestDiagnostics diagnostics,
        string url,
        string replies,
        Action<MutableContext> adjust,
        ConnectResult[] handshakes,
        string data)
    {
        diagnostics.ArrangeFtp(url, replies, data.Length == 0 ? null : data);

        var control = ScriptedConnection.FromReplies(replies);
        var dataConnection = data.Length == 0 ? new ScriptedConnection() : Scripted(data);
        var connector = new QueuedConnector(ConnectResult.Connected(control), ConnectResult.Connected(dataConnection));
        var tls = new QueuedTlsProvider(handshakes);
        var context = MutableContext.Build(new TransferContext { Url = CurlUrl.Parse(url), Output = new MemoryStream() }, adjust);

        TransferResult result = await new FtpProtocolHandler(connector, new QueuedListener(), tls).ExecuteAsync(context);

        var run = new TlsRun(result with { Report = null }, result.Report, control, dataConnection, connector, tls, context.Output);
        diagnostics.ActResult(run.Result);
        diagnostics.Act("control commands sent", FtpDiagnostics.Escape(run.Sent));

        return run;
    }

    /// <summary>One transfer over TLS and what it left behind.</summary>
    private sealed record TlsRun(
        TransferResult Result,
        TransferReport? Report,
        ScriptedConnection Control,
        ScriptedConnection Data,
        QueuedConnector Connector,
        QueuedTlsProvider Tls,
        Stream Output)
    {
        public string Sent => Encoding.Latin1.GetString(Control.Sent);

        public string OutputText => Encoding.Latin1.GetString(((MemoryStream)Output).ToArray());
    }
}
