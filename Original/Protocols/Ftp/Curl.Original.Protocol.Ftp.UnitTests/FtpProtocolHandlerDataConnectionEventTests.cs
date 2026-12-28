using System.Net;
using System.Text;
using Curl.Original.Protocol.Ftp.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Original.Protocol.Ftp;

/// <summary>
/// Pins the data-connection lines <c>-v</c> and <c>--trace</c> see for FTP against curl
/// 8.21.0 (the Schannel build), measured on 2026-09-29 with <c>Record-CurlExchange.ps1 -Ftp
/// -FtpData 'hello ftp\r\n'</c> (BL-931, whose Notes hold the recordings): the <c>* </c> info
/// lines in order among the command and reply lines, and the bytes of each <c>Recv data</c>
/// and <c>Send data</c> block, the zero-byte read that ends a download included. The
/// <c>Trying</c> and <c>Established</c> lines of a passive connect are the connector's and are
/// not reported here.
/// </summary>
[TestClass]
public sealed class FtpProtocolHandlerDataConnectionEventTests
{
    public TestContext TestContext { get; set; } = null!;

    private const string Host = "127.0.0.1";

    private const int ControlPort = 47931;

    private const string File = "hello ftp\r\n";

    private const string LoggedIn = "220 Recorder ready\r\n331 Password required\r\n230 Logged in\r\n257 \"/\" is current directory\r\n";

    private const string Epsv = "229 Entering Extended Passive Mode (|||55801|)\r\n";

    private const string Pasv = "227 Entering Passive Mode (127,0,0,1,253,48)\r\n";

    private const string Opened = "150 Opening BINARY mode data connection\r\n";

    private const string Complete = "226 Transfer complete\r\n";

    private const string Bye = "221 Bye\r\n";

    private const string Retrieved = "200 Type set\r\n213 11\r\n" + Opened + Complete + Bye;

    private static readonly string[] LoggedInTranscript =
    [
        "< 220 Recorder ready\r\n",
        "> USER anonymous\r\n",
        "< 331 Password required\r\n",
        "> PASS ftp@example.com\r\n",
        "< 230 Logged in\r\n",
        "> PWD\r\n",
        "< 257 \"/\" is current directory\r\n",
        "* Entry path is '/'",
    ];

    private const string SamePath = "* Request has same path as previous transfer";

    private static readonly string[] EpsvTranscript =
    [
        "> EPSV\r\n",
        "* Connect data stream passively",
        "< " + Epsv,
        "* Connecting to 127.0.0.1 port 55801",
    ];

    [TestMethod]
    public async Task ExecuteAsync_PassiveRetr_ReportsCurlsLinesAndTheDataInOrder()
    {
        var diagnostics = TestDiagnostics.For(TestContext);

        // curl -v ftp://127.0.0.1:47931/dir/file.txt; --trace-ascii - for the data blocks.
        DataRun run = await RunAsync(diagnostics, "/dir/file.txt", LoggedIn + "250 OK\r\n" + Epsv + Retrieved, _ => { });

        string[] expected =
        [
            .. LoggedInTranscript,
            "> CWD dir\r\n",
            "< 250 OK\r\n",
            .. EpsvTranscript,
            "> TYPE I\r\n",
            "< 200 Type set\r\n",
            "> SIZE file.txt\r\n",
            "< 213 11\r\n",
            "> RETR file.txt\r\n",
            "< " + Opened,
            "* Maxdownload = -1",
            "* Getting file with size: 11",
            "<= " + File,
            "<= ",
            "* Remembering we are in directory \"dir/\"",
            "< " + Complete,
            "* Connection #0 to host 127.0.0.1:47931 left intact",
        ];
        DiffLines(diagnostics, "transcript", expected, run.Events.Transcript);
        CollectionAssert.AreEqual(expected, run.Events.Transcript);
        DiffLines(diagnostics, "data received", [File, string.Empty], run.Events.DataReceived);
        CollectionAssert.AreEqual(new[] { File, string.Empty }, run.Events.DataReceived);
        diagnostics.Assert("result", TransferResult.Success(11), run.Result);
        Assert.AreEqual(TransferResult.Success(11), run.Result);
    }

    [TestMethod]
    public async Task ExecuteAsync_RetrOfAWholeFile_ReadsItsDataToTheEnd()
    {
        var diagnostics = TestDiagnostics.For(TestContext);

        // curl 8.24.0 reads a whole file until the server closes the data connection, whatever SIZE said (BL-7016).
        var data = new ScriptedConnection(Encoding.Latin1.GetBytes("hello "), Encoding.Latin1.GetBytes("ftp\r\n"));
        diagnostics.Arrange("data chunks", "hello |ftp\\r\\n");

        DataRun run = await RunAsync(diagnostics, "/file.txt", LoggedIn + Epsv + Retrieved, _ => { }, data);

        diagnostics.Act("read lengths", string.Join(",", data.ReadLengths));
        diagnostics.Assert("read lengths", "102400,102400,102400", string.Join(",", data.ReadLengths));
        CollectionAssert.AreEqual(new[] { 102400, 102400, 102400 }, data.ReadLengths);
        DiffLines(diagnostics, "data received", ["hello ", "ftp\r\n", string.Empty], run.Events.DataReceived);
        CollectionAssert.AreEqual(new[] { "hello ", "ftp\r\n", string.Empty }, run.Events.DataReceived);
        diagnostics.Assert("result", TransferResult.Success(11), run.Result);
        Assert.AreEqual(TransferResult.Success(11), run.Result);
    }

    [TestMethod]
    public async Task ExecuteAsync_RetrSendingMoreThanSizeAnnounced_WritesItAllAndFailsWith18()
    {
        var diagnostics = TestDiagnostics.For(TestContext);

        // Record-CurlExchange.ps1 -Ftp with SIZE=213 26 and 31 bytes: curl 8.24.0 writes all 31 and exits 18 (BL-7016).
        var data = new ScriptedConnection(Encoding.Latin1.GetBytes(File));
        diagnostics.Arrange("announced size", 3);

        DataRun run = await RunAsync(diagnostics, "/file.txt", LoggedIn + Epsv + "200 Type set\r\n213 3\r\n" + Opened + Complete + Bye, _ => { }, data);

        DiffLines(diagnostics, "data received", [File, string.Empty], run.Events.DataReceived);
        CollectionAssert.AreEqual(new[] { File, string.Empty }, run.Events.DataReceived);
        var expected = TransferResult.Failure(CurlExitCode.PartialFile, "transfer closed with -8 bytes remaining to read", 11);
        diagnostics.Assert("result", expected, run.Result);
        Assert.AreEqual(expected, run.Result);
    }

    [TestMethod]
    public async Task ExecuteAsync_ListOfAnUnknownSize_ReadsCurlsWholeBufferToTheEnd()
    {
        var diagnostics = TestDiagnostics.For(TestContext);

        // curl -s -v --trace-config tcp ftp://127.0.0.1:P/: [TCP-1] recv(len=102400) -> 0, 14, then
        // -> 0, 0 (BL-1259 Notes).
        var data = new ScriptedConnection(Encoding.Latin1.GetBytes(File));
        diagnostics.Arrange("announced size", "none");

        DataRun run = await RunAsync(diagnostics, "/", LoggedIn + Epsv + "200 Type set\r\n" + Opened + Complete + Bye, _ => { }, data);

        diagnostics.Act("read lengths", string.Join(",", data.ReadLengths));
        diagnostics.Assert("read lengths", "102400,102400", string.Join(",", data.ReadLengths));
        CollectionAssert.AreEqual(new[] { 102400, 102400 }, data.ReadLengths);
        diagnostics.Assert("result", TransferResult.Success(11), run.Result);
        Assert.AreEqual(TransferResult.Success(11), run.Result);
    }

    [TestMethod]
    public async Task ExecuteAsync_ActiveRetrFromAServerConnectedBeforeRetr_SaysNothingAboutAnUnavailableDataConnection()
    {
        // curl 8.24.0 against a server that connects before it answers EPRT (measured, BL-7210).
        var accepted = new ScriptedConnection(Encoding.Latin1.GetBytes(File)) { RemoteEndPoint = new IPEndPoint(IPAddress.Loopback, 55823) };
        DataRun run = await RunAsync(
            TestDiagnostics.For(TestContext),
            "/file.txt",
            LoggedIn + "200 EPRT command successful\r\n" + Retrieved,
            context => context.FtpPort = "-",
            pending: new ScriptedPendingConnection(new IPEndPoint(IPAddress.Loopback, 55822), ConnectResult.Connected(accepted)) { HasConnectionWaiting = true });

        CollectionAssert.Contains(run.Events.Transcript, "* Ready to accept data connection from server");
        CollectionAssert.DoesNotContain(run.Events.Transcript, "* Data conn was not available immediately");
    }

    [TestMethod]
    public async Task ExecuteAsync_ActiveRetr_ReportsTheAcceptedConnectionBeforeTheData()
    {
        var diagnostics = TestDiagnostics.For(TestContext);

        // curl -v -P - ftp://127.0.0.1:47931/file.txt
        var accepted = new ScriptedConnection(Encoding.Latin1.GetBytes(File)) { RemoteEndPoint = new IPEndPoint(IPAddress.Loopback, 55823) };
        diagnostics.Arrange("option", "-P -");
        DataRun run = await RunAsync(
            diagnostics,
            "/file.txt",
            LoggedIn + "200 EPRT command successful\r\n" + Retrieved,
            context => context.FtpPort = "-",
            pending: new ScriptedPendingConnection(new IPEndPoint(IPAddress.Loopback, 55822), ConnectResult.Connected(accepted)) { ConnectsAfterTheReply = true });

        string[] expected =
        [
            .. LoggedInTranscript,
            SamePath,
            "> EPRT |1|127.0.0.1|55822|\r\n",
            "< 200 EPRT command successful\r\n",
            "* Connect data stream actively",
            "> TYPE I\r\n",
            "< 200 Type set\r\n",
            "> SIZE file.txt\r\n",
            "< 213 11\r\n",
            "> RETR file.txt\r\n",
            "< " + Opened,
            "* Maxdownload = -1",
            "* Getting file with size: 11",
            "* Data conn was not available immediately",
            "* Ready to accept data connection from server",
            "* Connection accepted from server",
            "* Established 2nd connection to 127.0.0.1 (127.0.0.1 port 55823) from 127.0.0.1 port 55822 ",
            "<= " + File,
            "<= ",
            "* Remembering we are in directory \"\"",
            "< " + Complete,
            "* Connection #0 to host 127.0.0.1:47931 left intact",
        ];
        DiffLines(diagnostics, "transcript", expected, run.Events.Transcript);
        CollectionAssert.AreEqual(expected, run.Events.Transcript);
    }

    [TestMethod]
    public async Task ExecuteAsync_ActiveRetrWithAnUnknownServerEnd_ReportsNoEstablishedLine()
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("option", "-P -");

        DataRun run = await RunAsync(
            diagnostics,
            "/file.txt",
            LoggedIn + "200 EPRT command successful\r\n" + Retrieved,
            context => context.FtpPort = "-",
            pending: new ScriptedPendingConnection(new IPEndPoint(IPAddress.Loopback, 55822), ConnectResult.Connected(new ScriptedConnection(Encoding.Latin1.GetBytes(File)))) { ConnectsAfterTheReply = true });

        string[] expected = ["Connection accepted from server", "Remembering we are in directory \"\""];
        string[] actual = run.Events.Info.Skip(7).Take(2).ToArray();
        DiffLines(diagnostics, "info lines 7 and 8", expected, actual);
        CollectionAssert.AreEqual(expected, actual);
    }

    [TestMethod]
    public async Task ExecuteAsync_EprtRefused_ReportsDisablingEprtUsageBeforePort()
    {
        var diagnostics = TestDiagnostics.For(TestContext);

        // curl -v -P 127.0.0.1 ftp://127.0.0.1:<port>/f.txt, EPRT answered 500 no (BL-1239).
        diagnostics.Arrange("option", "-P -");
        DataRun run = await RunAsync(
            diagnostics,
            "/file.txt",
            LoggedIn + "500 no\r\n200 PORT command successful\r\n" + Retrieved,
            context => context.FtpPort = "-",
            pending: new ScriptedPendingConnection(new IPEndPoint(IPAddress.Loopback, 55822), ConnectResult.Connected(new ScriptedConnection())),
            portPending: new ScriptedPendingConnection(new IPEndPoint(IPAddress.Loopback, 55823), ConnectResult.Connected(new ScriptedConnection(Encoding.Latin1.GetBytes(File)))));

        string[] expected =
        [
            "> EPRT |1|127.0.0.1|55822|\r\n",
            "< 500 no\r\n",
            "* disabling EPRT usage",
            "> PORT 127,0,0,1,218,15\r\n",
            "< 200 PORT command successful\r\n",
            "* Connect data stream actively",
        ];
        string[] actual = run.Events.Transcript.SkipWhile(line => !line.StartsWith("> EPRT", StringComparison.Ordinal)).Take(6).ToArray();
        DiffLines(diagnostics, "transcript from EPRT", expected, actual);
        CollectionAssert.AreEqual(expected, actual);
        diagnostics.Assert("result", TransferResult.Success(11), run.Result);
        Assert.AreEqual(TransferResult.Success(11), run.Result);
    }

    [TestMethod]
    public async Task ExecuteAsync_Pwd421_ReportsWeGotA421TimeoutAndSendsNothingMore()
    {
        var diagnostics = TestDiagnostics.For(TestContext);

        // curl -v ftp://127.0.0.1:<port>/f.txt, PWD answered 421 Timeout (BL-1239).
        DataRun run = await RunAsync(
            diagnostics,
            "/file.txt",
            "220 Recorder ready\r\n331 Password required\r\n230 Logged in\r\n421 Timeout\r\n",
            _ => { });

        string[] expected = ["> PWD\r\n", "< 421 Timeout\r\n", "* We got a 421 - timeout", "* closing connection #0"];
        string[] actual = run.Events.Transcript.Skip(5).ToArray();
        DiffLines(diagnostics, "transcript after login", expected, actual);
        CollectionAssert.AreEqual(expected, actual);
        diagnostics.Assert("result", TransferResult.Failure(CurlExitCode.OperationTimedOut, "Timeout was reached"), run.Result);
        Assert.AreEqual(TransferResult.Failure(CurlExitCode.OperationTimedOut, "Timeout was reached"), run.Result);
    }

    [TestMethod]
    public async Task ExecuteAsync_ActiveWithPort_ReportsTheActiveLineAfterPort()
    {
        var diagnostics = TestDiagnostics.For(TestContext);

        // curl -v -P - --disable-eprt ftp://127.0.0.1:47931/file.txt
        diagnostics.Arrange("options", "-P - --disable-eprt");
        DataRun run = await RunAsync(
            diagnostics,
            "/file.txt",
            LoggedIn + "200 PORT command successful\r\n" + Retrieved,
            context =>
            {
                context.FtpPort = "-";
                context.FtpUseEprt = false;
            },
            pending: new ScriptedPendingConnection(new IPEndPoint(IPAddress.Loopback, 55822), ConnectResult.Connected(new ScriptedConnection(Encoding.Latin1.GetBytes(File)))));

        string[] expected = ["> PORT 127,0,0,1,218,14\r\n", "< 200 PORT command successful\r\n", "* Connect data stream actively"];
        string[] actual = run.Events.Transcript.Skip(9).Take(3).ToArray();
        DiffLines(diagnostics, "transcript lines 9 to 11", expected, actual);
        CollectionAssert.AreEqual(expected, actual);
    }

    [TestMethod]
    public async Task ExecuteAsync_Upload_ReportsTheSentDataAndCurlsUploadLine()
    {
        var diagnostics = TestDiagnostics.For(TestContext);

        // curl -v -T - ftp://127.0.0.1:47931/up.txt, with "upload bytes\r\n" on standard input.
        diagnostics.Arrange("upload", "upload bytes\\r\\n");
        DataRun run = await RunAsync(
            diagnostics,
            "/up.txt",
            LoggedIn + Epsv + "200 Type set\r\n" + Opened + Complete + Bye,
            context => context.Upload = new MemoryStream(Encoding.Latin1.GetBytes("upload bytes\r\n")),
            data: new ScriptedConnection());

        string[] expected =
        [
            .. LoggedInTranscript,
            SamePath,
            .. EpsvTranscript,
            "> TYPE I\r\n",
            "< 200 Type set\r\n",
            "> STOR up.txt\r\n",
            "< " + Opened,
            "=> upload bytes\r\n",
            "* upload completely sent off: 14 bytes",
            "* Remembering we are in directory \"\"",
            "< " + Complete,
            "* Connection #0 to host 127.0.0.1:47931 left intact",
        ];
        DiffLines(diagnostics, "transcript", expected, run.Events.Transcript);
        CollectionAssert.AreEqual(expected, run.Events.Transcript);
        DiffLines(diagnostics, "data sent", ["upload bytes\r\n"], run.Events.DataSent);
        CollectionAssert.AreEqual(new[] { "upload bytes\r\n" }, run.Events.DataSent);
    }

    [TestMethod]
    public async Task ExecuteAsync_ListOnly_ReportsMaxdownloadButNoFileSize()
    {
        var diagnostics = TestDiagnostics.For(TestContext);

        // curl -v -l ftp://127.0.0.1:47931/dir/
        diagnostics.Arrange("option", "-l");
        DataRun run = await RunAsync(
            diagnostics,
            "/dir/",
            LoggedIn + "250 OK\r\n" + Epsv + "200 Type set\r\n" + Opened + Complete + Bye,
            context => context.ListOnly = true);

        string[] expected =
        [
            "> NLST\r\n",
            "< " + Opened,
            "* Maxdownload = -1",
            "<= " + File,
            "<= ",
            "* Remembering we are in directory \"dir/\"",
            "< " + Complete,
            "* Connection #0 to host 127.0.0.1:47931 left intact",
        ];
        string[] actual = run.Events.Transcript.Skip(16).ToArray();
        DiffLines(diagnostics, "transcript from NLST", expected, actual);
        CollectionAssert.AreEqual(expected, actual);
        DiffLines(diagnostics, "data received", [File, string.Empty], run.Events.DataReceived);
        CollectionAssert.AreEqual(new[] { File, string.Empty }, run.Events.DataReceived);
    }

    [TestMethod]
    [DataRow(FtpFileMethod.NoCwd, 0, "", DisplayName = "nocwd")]
    [DataRow(FtpFileMethod.SingleCwd, 1, "a/b/", DisplayName = "singlecwd")]
    [DataRow(FtpFileMethod.MultiCwd, 2, "a/b/", DisplayName = "multicwd")]
    public async Task ExecuteAsync_FtpMethod_RemembersThePathsDirectories(FtpFileMethod method, int changes, string remembered)
    {
        var diagnostics = TestDiagnostics.For(TestContext);

        // curl -v --ftp-method <method> ftp://127.0.0.1:47931/a/b/file.txt
        diagnostics.Arrange("ftp method", method);
        diagnostics.Arrange("directory changes", changes);
        diagnostics.Arrange("remembered directory", remembered);
        DataRun run = await RunAsync(
            diagnostics,
            "/a/b/file.txt",
            LoggedIn + string.Concat(Enumerable.Repeat("250 OK\r\n", changes)) + Epsv + Retrieved,
            context => context.FtpFileMethod = method);

        diagnostics.Assert("remembered line", "Remembering we are in directory \"" + remembered + "\"", run.Events.Info[^2]);
        Assert.AreEqual("Remembering we are in directory \"" + remembered + "\"", run.Events.Info[^2]);
        diagnostics.Assert("result", TransferResult.Success(11), run.Result);
        Assert.AreEqual(TransferResult.Success(11), run.Result);
    }

    [TestMethod]
    public async Task ExecuteAsync_DisableEpsv_ReportsThePassiveLineAfterPasvAndTheSkippedAddress()
    {
        var diagnostics = TestDiagnostics.For(TestContext);

        // curl -v --disable-epsv ftp://127.0.0.1:47931/file.txt
        diagnostics.Arrange("option", "--disable-epsv");
        DataRun run = await RunAsync(diagnostics, "/file.txt", LoggedIn + Pasv + Retrieved, context => context.FtpDisableEpsv = true);

        string[] expected =
        [
            "> PASV\r\n",
            "* Connect data stream passively",
            "< " + Pasv,
            "* Skip 127.0.0.1 for data connection, reuse 127.0.0.1 instead",
            "* Connecting to 127.0.0.1 port 64816",
            "> TYPE I\r\n",
        ];
        string[] actual = run.Events.Transcript.Skip(9).Take(6).ToArray();
        DiffLines(diagnostics, "transcript lines 9 to 14", expected, actual);
        CollectionAssert.AreEqual(expected, actual);
    }

    [TestMethod]
    public async Task ExecuteAsync_EpsvRefused_ReportsCurlsFallbackLineAndNoSecondPassiveLine()
    {
        var diagnostics = TestDiagnostics.For(TestContext);

        // curl -v ftp://127.0.0.1:47931/file.txt, EPSV answered 500 no
        diagnostics.Arrange("EPSV answer", "500 no");
        DataRun run = await RunAsync(diagnostics, "/file.txt", LoggedIn + "500 no\r\n" + Pasv + Retrieved, _ => { });

        string[] expected =
        [
            "> EPSV\r\n",
            "* Connect data stream passively",
            "< 500 no\r\n",
            "* Failed EPSV attempt. Disabling EPSV",
            "> PASV\r\n",
            "< " + Pasv,
            "* Skip 127.0.0.1 for data connection, reuse 127.0.0.1 instead",
            "* Connecting to 127.0.0.1 port 64816",
        ];
        string[] actual = run.Events.Transcript.Skip(9).Take(8).ToArray();
        DiffLines(diagnostics, "transcript lines 9 to 16", expected, actual);
        CollectionAssert.AreEqual(expected, actual);
    }

    [TestMethod]
    public async Task ExecuteAsync_EpsvRefusedOverIPv6_FailsWithExit8AndSendsNeitherPasvNorQuit()
    {
        var diagnostics = TestDiagnostics.For(TestContext);

        // curl -v -g ftp://[::1]:47931/file.txt, EPSV answered 500 no (BL-903)
        diagnostics.Arrange("control peer", "[::1]");
        DataRun run = await RunAsync(diagnostics, "/file.txt", LoggedIn + "500 no\r\n" + Pasv + Retrieved, _ => { }, controlPeer: new IPEndPoint(IPAddress.IPv6Loopback, ControlPort));

        diagnostics.Assert("result", TransferResult.Failure(CurlExitCode.WeirdServerReply, "Failed EPSV attempt, exiting"), run.Result);
        Assert.AreEqual(TransferResult.Failure(CurlExitCode.WeirdServerReply, "Failed EPSV attempt, exiting"), run.Result);
        string[] expected = ["> EPSV\r\n", "* Connect data stream passively", "< 500 no\r\n"];
        string[] actual = run.Events.Transcript.Skip(9).ToArray();
        DiffLines(diagnostics, "transcript after login", expected, actual);
        CollectionAssert.AreEqual(expected, actual);
    }

    [TestMethod]
    public async Task ExecuteAsync_DisableEpsvOverIPv6_StillSendsEpsv()
    {
        var diagnostics = TestDiagnostics.For(TestContext);

        // curl -sS -g --disable-epsv ftp://[::1]:47931/file.txt sends EPSV all the same (BL-903)
        diagnostics.Arrange("option", "--disable-epsv");
        DataRun run = await RunAsync(
            diagnostics,
            "/file.txt",
            LoggedIn + Epsv + Retrieved,
            context => context.FtpDisableEpsv = true,
            controlPeer: new IPEndPoint(IPAddress.IPv6Loopback, ControlPort));

        diagnostics.Assert("transcript line 9", "> EPSV\r\n", run.Events.Transcript[9]);
        Assert.AreEqual("> EPSV\r\n", run.Events.Transcript[9]);
        diagnostics.Assert("result", TransferResult.Success(11), run.Result);
        Assert.AreEqual(TransferResult.Success(11), run.Result);
    }

    [TestMethod]
    public async Task ExecuteAsync_EpsvRefusedOverIPv4MappedPeer_StillFallsBackToPasv()
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("control peer", "IPv4-mapped loopback");

        DataRun run = await RunAsync(
            diagnostics,
            "/file.txt",
            LoggedIn + "500 no\r\n" + Pasv + Retrieved,
            _ => { },
            controlPeer: new IPEndPoint(IPAddress.Loopback.MapToIPv6(), ControlPort));

        diagnostics.Assert("transcript line 13", "> PASV\r\n", run.Events.Transcript[13]);
        Assert.AreEqual("> PASV\r\n", run.Events.Transcript[13]);
        diagnostics.Assert("result", TransferResult.Success(11), run.Result);
        Assert.AreEqual(TransferResult.Success(11), run.Result);
    }

    [TestMethod]
    public async Task ExecuteAsync_NoFtpSkipPasvIp_ConnectsToThe227AddressWithNoSkipLine()
    {
        var diagnostics = TestDiagnostics.For(TestContext);

        // curl -v --disable-epsv --no-ftp-skip-pasv-ip ftp://127.0.0.1:47931/file.txt
        diagnostics.Arrange("options", "--disable-epsv --no-ftp-skip-pasv-ip");
        DataRun run = await RunAsync(
            diagnostics,
            "/file.txt",
            LoggedIn + Pasv + Retrieved,
            context =>
            {
                context.FtpDisableEpsv = true;
                context.FtpSkipPasvIp = false;
            });

        string[] expected = ["< " + Pasv, "* Connecting to 127.0.0.1 port 64816", "> TYPE I\r\n"];
        string[] actual = run.Events.Transcript.Skip(11).Take(3).ToArray();
        DiffLines(diagnostics, "transcript lines 11 to 13", expected, actual);
        CollectionAssert.AreEqual(expected, actual);
    }

    [TestMethod]
    public async Task ExecuteAsync_LocalhostUrl_ReusesTheUrlHostButConnectsToTheControlPeer()
    {
        var diagnostics = TestDiagnostics.For(TestContext);

        // curl -v --disable-epsv ftp://localhost:47934/file.txt: the control connection went to 127.0.0.1.
        diagnostics.Arrange("host", "localhost");
        DataRun run = await RunAsync(diagnostics, "/file.txt", LoggedIn + Pasv + Retrieved, context => context.FtpDisableEpsv = true, host: "localhost", controlPeer: new IPEndPoint(IPAddress.Loopback, ControlPort));

        diagnostics.Assert("info line 3", "Skip 127.0.0.1 for data connection, reuse localhost instead", run.Events.Info[3]);
        Assert.AreEqual("Skip 127.0.0.1 for data connection, reuse localhost instead", run.Events.Info[3]);
        diagnostics.Assert("info line 4", "Connecting to 127.0.0.1 port 64816", run.Events.Info[4]);
        Assert.AreEqual("Connecting to 127.0.0.1 port 64816", run.Events.Info[4]);
        diagnostics.Assert("last info line", "Connection #0 to host localhost:47931 left intact", run.Events.Info[^1]);
        Assert.AreEqual("Connection #0 to host localhost:47931 left intact", run.Events.Info[^1]);
    }

    [TestMethod]
    public async Task ExecuteAsync_ControlPeerUnknown_NamesTheUrlHostAsWhereTheDataIsDialled()
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("host", "localhost");

        DataRun run = await RunAsync(diagnostics, "/file.txt", LoggedIn + Epsv + Retrieved, _ => { }, host: "localhost");

        diagnostics.Assert("info line 3", "Connecting to localhost port 55801", run.Events.Info[3]);
        Assert.AreEqual("Connecting to localhost port 55801", run.Events.Info[3]);
    }

    [TestMethod]
    public async Task ExecuteAsync_IPv4MappedControlPeer_NamesItAsPlainIPv4()
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("control peer", "IPv4-mapped loopback");

        DataRun run = await RunAsync(
            diagnostics,
            "/file.txt",
            LoggedIn + Epsv + Retrieved,
            _ => { },
            controlPeer: new IPEndPoint(IPAddress.Loopback.MapToIPv6(), ControlPort));

        diagnostics.Assert("info line 3", "Connecting to 127.0.0.1 port 55801", run.Events.Info[3]);
        Assert.AreEqual("Connecting to 127.0.0.1 port 55801", run.Events.Info[3]);
    }

    [TestMethod]
    public async Task ExecuteAsync_Range_ReportsTheRangeThenClosesTheConnection()
    {
        var diagnostics = TestDiagnostics.For(TestContext);

        // curl -v -r 0-4 ftp://127.0.0.1:47931/file.txt: ABOR, then the connection is shut down.
        diagnostics.Arrange("option", "-r 0-4");
        DataRun run = await RunAsync(
            diagnostics,
            "/file.txt",
            LoggedIn + Epsv + "200 Type set\r\n213 11\r\n" + Opened + Complete + Bye,
            context => context.Range = ByteRange.Bounded(0, 4),
            connectionNumber: 3);

        string[] expected =
        [
            "* Maxdownload = 5",
            "* Getting file with size: 5",
            "<= hello",
            "* Remembering we are in directory \"\"",
            "> ABOR\r\n",
            "< " + Complete,
            "* partial download completed, closing connection",
            "* shutting down connection #3",
        ];
        string[] actual = run.Events.Transcript.Skip(19).ToArray();
        DiffLines(diagnostics, "transcript from line 19", expected, actual);
        CollectionAssert.AreEqual(expected, actual);
    }

    [TestMethod]
    public async Task ExecuteAsync_ResumeFrom_ReportsTheOffsetBeforeRestAndTheBytesLeft()
    {
        var diagnostics = TestDiagnostics.For(TestContext);

        // curl -v -C 3 ftp://127.0.0.1:47931/file.txt
        diagnostics.Arrange("option", "-C 3");
        DataRun run = await RunAsync(
            diagnostics,
            "/file.txt",
            LoggedIn + Epsv + "200 Type set\r\n213 11\r\n350 Restarting at 3\r\n" + Opened + Complete + Bye,
            context => context.ResumeFrom = 3,
            data: new ScriptedConnection(Encoding.Latin1.GetBytes("lo ftp\r\n")));

        string[] expected =
        [
            "< 213 11\r\n",
            "* Instructs server to resume from offset 3",
            "> REST 3\r\n",
            "< 350 Restarting at 3\r\n",
            "> RETR file.txt\r\n",
            "< " + Opened,
            "* Maxdownload = -1",
            "* Getting file with size: 8",
        ];
        string[] actual = run.Events.Transcript.Skip(16).Take(8).ToArray();
        DiffLines(diagnostics, "transcript lines 16 to 23", expected, actual);
        CollectionAssert.AreEqual(expected, actual);
    }

    [TestMethod]
    public async Task ExecuteAsync_SizeRefused_ReportsAnUnknownFileSize()
    {
        var diagnostics = TestDiagnostics.For(TestContext);

        // curl -v ftp://127.0.0.1:47931/file.txt, SIZE answered 500 no
        diagnostics.Arrange("SIZE answer", "500 no");
        DataRun run = await RunAsync(diagnostics, "/file.txt", LoggedIn + Epsv + "200 Type set\r\n500 no\r\n" + Opened + Complete + Bye, _ => { });

        diagnostics.Assert("info line 5", "Getting file with size: -1", run.Events.Info[5]);
        Assert.AreEqual("Getting file with size: -1", run.Events.Info[5]);
    }

    [TestMethod]
    public async Task ExecuteAsync_PostTransferQuoteRefused_ReportsTheQuoteTextThenTheLeftIntactLine()
    {
        var diagnostics = TestDiagnostics.For(TestContext);

        // curl 8.24.0 -sv -Q "-DELE nosuch" ftp://H/az.txt against vsftpd: "QUOT string not accepted: DELE nosuch", then
        // "Connection #0 to host H left intact", before curl: (21) (STD-507); 8.22.0 was thought to print neither.
        diagnostics.Arrange("option", "-Q -NOOP");

        DataRun run = await RunAsync(
            diagnostics,
            "/file.txt",
            LoggedIn + Epsv + "200 Type set\r\n213 11\r\n" + Opened + Complete + "500 no\r\n" + Bye,
            context => context.QuoteCommands.Add("-NOOP"));

        string[] lastTwo = run.Events.Info.TakeLast(2).ToArray();
        diagnostics.Assert("last two info lines", "QUOT string not accepted: NOOP", lastTwo[0]);
        Assert.AreEqual("QUOT string not accepted: NOOP", lastTwo[0]);
        Assert.AreEqual("Connection #0 to host 127.0.0.1:47931 left intact", lastTwo[1]);
        diagnostics.Assert("exit code", CurlExitCode.QuoteError, run.Result.ExitCode);
        Assert.AreEqual(CurlExitCode.QuoteError, run.Result.ExitCode);
    }

    [TestMethod]
    [DataRow("229 Entering Extended Passive Mode (|||99999|)\r\n")]
    [DataRow("229 Entering Extended Passive Mode (|||123x)\r\n")]
    public async Task ExecuteAsync_EpsvReplyWithAnIllegalPort_ReportsCurlsLinesAndFailsWithExit13(string reply)
    {
        var diagnostics = TestDiagnostics.For(TestContext);

        // curl -v ftp://127.0.0.1:<port>/f.txt, measured 2026-10-02 (BL-1240).
        diagnostics.Arrange("EPSV reply", FtpDiagnostics.Escape(reply));
        DataRun run = await RunAsync(diagnostics, "/f.txt", LoggedIn + reply + Bye, _ => { });

        string[] expected =
        [
            .. LoggedInTranscript,
            SamePath,
            "> EPSV\r\n",
            "* Connect data stream passively",
            "< " + reply,
            "* Illegal port number in EPSV reply",
            "* Remembering we are in directory \"\"",
            "* Connection #0 to host 127.0.0.1:47931 left intact",
        ];
        DiffLines(diagnostics, "transcript", expected, run.Events.Transcript);
        CollectionAssert.AreEqual(expected, run.Events.Transcript);
        diagnostics.Assert("result", TransferResult.Failure(CurlExitCode.FtpWeirdPasvReply, "Illegal port number in EPSV reply"), run.Result);
        Assert.AreEqual(TransferResult.Failure(CurlExitCode.FtpWeirdPasvReply, "Illegal port number in EPSV reply"), run.Result);
    }

    [TestMethod]
    public async Task ExecuteAsync_PasvRefusedAfterARefusedEpsv_ReportsTheDirectoryAndLeftIntactLinesAndFailsWithExit13()
    {
        var diagnostics = TestDiagnostics.For(TestContext);

        // curl -v ftp://127.0.0.1:<port>/f.txt, EPSV and PASV answered 500 no, measured 2026-10-02 (BL-1251).
        diagnostics.Arrange("EPSV and PASV answers", "500 no");
        DataRun run = await RunAsync(diagnostics, "/f.txt", LoggedIn + "500 no\r\n500 no\r\n" + Bye, _ => { });

        string[] expected =
        [
            "> EPSV\r\n",
            "* Connect data stream passively",
            "< 500 no\r\n",
            "* Failed EPSV attempt. Disabling EPSV",
            "> PASV\r\n",
            "< 500 no\r\n",
            "* Bad PASV/EPSV response: 500",
            "* Remembering we are in directory \"\"",
            "* Connection #0 to host 127.0.0.1:47931 left intact",
        ];
        string[] actual = run.Events.Transcript.TakeLast(expected.Length).ToArray();
        DiffLines(diagnostics, "last transcript lines", expected, actual);
        CollectionAssert.AreEqual(expected, actual);
        diagnostics.Assert("result", TransferResult.Failure(CurlExitCode.FtpWeirdPasvReply, "Bad PASV/EPSV response: 500"), run.Result);
        Assert.AreEqual(TransferResult.Failure(CurlExitCode.FtpWeirdPasvReply, "Bad PASV/EPSV response: 500"), run.Result);
    }

    [TestMethod]
    public async Task ExecuteAsync_TypeRefused_ReportsTheDirectoryAndLeftIntactLinesAndFailsWithExit17()
    {
        var diagnostics = TestDiagnostics.For(TestContext);

        // curl -v ftp://127.0.0.1:<port>/f.txt, TYPE answered 500 no, measured 2026-10-02 (BL-1251).
        diagnostics.Arrange("TYPE answer", "500 no");
        DataRun run = await RunAsync(diagnostics, "/f.txt", LoggedIn + Epsv + "500 no\r\n" + Bye, _ => { });

        string[] expected =
        [
            "> TYPE I\r\n",
            "< 500 no\r\n",
            "* Could not set desired mode",
            "* Remembering we are in directory \"\"",
            "* Connection #0 to host 127.0.0.1:47931 left intact",
        ];
        string[] actual = run.Events.Transcript.TakeLast(expected.Length).ToArray();
        DiffLines(diagnostics, "last transcript lines", expected, actual);
        CollectionAssert.AreEqual(expected, actual);
        diagnostics.Assert("exit code", CurlExitCode.FtpCouldntSetType, run.Result.ExitCode);
        Assert.AreEqual(CurlExitCode.FtpCouldntSetType, run.Result.ExitCode);
    }

    [TestMethod]
    [DataRow("", "> SIZE f.txt\r\n", "The file does not exist", DisplayName = "SIZE 550")]
    [DataRow("213 11\r\n", "> RETR f.txt\r\n", "RETR response: 550", DisplayName = "RETR 550")]
    public async Task ExecuteAsync_FileNotFound_ReportsTheDirectoryAndLeftIntactLinesAndFailsWithExit78(string sizeReply, string refusedCommand, string failure)
    {
        var diagnostics = TestDiagnostics.For(TestContext);

        // curl -v ftp://127.0.0.1:<port>/f.txt, SIZE or RETR answered 550 no, measured 2026-10-02 (BL-1251).
        diagnostics.Arrange("SIZE reply", FtpDiagnostics.Escape(sizeReply));
        diagnostics.Arrange("refused command", FtpDiagnostics.Escape(refusedCommand));
        DataRun run = await RunAsync(diagnostics, "/f.txt", LoggedIn + Epsv + "200 Type set\r\n" + sizeReply + "550 no\r\n" + Bye, _ => { });

        string[] expected =
        [
            refusedCommand,
            "< 550 no\r\n",
            "* " + failure,
            "* Remembering we are in directory \"\"",
            "* Connection #0 to host 127.0.0.1:47931 left intact",
        ];
        string[] actual = run.Events.Transcript.TakeLast(expected.Length).ToArray();
        DiffLines(diagnostics, "last transcript lines", expected, actual);
        CollectionAssert.AreEqual(expected, actual);
        diagnostics.Assert("exit code", CurlExitCode.RemoteFileNotFound, run.Result.ExitCode);
        Assert.AreEqual(CurlExitCode.RemoteFileNotFound, run.Result.ExitCode);
    }

    [TestMethod]
    public async Task ExecuteAsync_ChangeDirectoryRefused_ReportsOnlyTheLeftIntactLineAndFailsWithExit9()
    {
        var diagnostics = TestDiagnostics.For(TestContext);

        // curl -v ftp://127.0.0.1:<port>/d/f.txt, CWD answered 550 no, measured 2026-10-02 (BL-1251):
        // no directory is remembered after a refused CWD.
        diagnostics.Arrange("CWD answer", "550 no");
        DataRun run = await RunAsync(diagnostics, "/d/f.txt", LoggedIn + "550 no\r\n" + Bye, _ => { });

        string[] expected =
        [
            .. LoggedInTranscript,
            "> CWD d\r\n",
            "< 550 no\r\n",
            "* Server denied you to change to the given directory",
            "* Connection #0 to host 127.0.0.1:47931 left intact",
        ];
        DiffLines(diagnostics, "transcript", expected, run.Events.Transcript);
        CollectionAssert.AreEqual(expected, run.Events.Transcript);
        diagnostics.Assert("exit code", CurlExitCode.RemoteAccessDenied, run.Result.ExitCode);
        Assert.AreEqual(CurlExitCode.RemoteAccessDenied, run.Result.ExitCode);
    }

    [TestMethod]
    [DataRow("451 no\r\n", CurlExitCode.PartialFile)]
    [DataRow("552 full\r\n", CurlExitCode.RemoteDiskFull)]
    public async Task ExecuteAsync_TransferEndedWithoutOk_ReportsTheLeftIntactLineAfterTheReply(string reply, CurlExitCode exitCode)
    {
        var diagnostics = TestDiagnostics.For(TestContext);

        // curl -v ftp://127.0.0.1:<port>/f.txt, the reply after RETR's data 451 or 552, measured 2026-10-02 (BL-1251).
        diagnostics.Arrange("closing reply", FtpDiagnostics.Escape(reply));
        diagnostics.Arrange("expected exit code", exitCode);
        DataRun run = await RunAsync(diagnostics, "/f.txt", LoggedIn + Epsv + "200 Type set\r\n213 11\r\n" + Opened + reply + Bye, _ => { });

        string[] expected =
        [
            "* Remembering we are in directory \"\"",
            "< " + reply,
            "* " + run.Result.ErrorMessage,
            "* Connection #0 to host 127.0.0.1:47931 left intact",
        ];
        string[] actual = run.Events.Transcript.TakeLast(expected.Length).ToArray();
        DiffLines(diagnostics, "last transcript lines", expected, actual);
        CollectionAssert.AreEqual(expected, actual);
        diagnostics.Assert("exit code", exitCode, run.Result.ExitCode);
        Assert.AreEqual(exitCode, run.Result.ExitCode);
    }

    [TestMethod]
    public async Task ExecuteAsync_ResumeBeyondTheFileSize_ReportsTheDirectoryAndLeftIntactLinesAndFailsWithExit36()
    {
        var diagnostics = TestDiagnostics.For(TestContext);

        // curl -v -C 200 ftp://127.0.0.1:<port>/f.txt, SIZE answered 213 5, measured 2026-10-02 (BL-1251).
        diagnostics.Arrange("option", "-C 200");
        DataRun run = await RunAsync(diagnostics, "/f.txt", LoggedIn + Epsv + "200 Type set\r\n213 5\r\n" + Bye, context => context.ResumeFrom = 200);

        string[] expected =
        [
            "> SIZE f.txt\r\n",
            "< 213 5\r\n",
            "* Offset (200) was beyond file size (5)",
            "* Remembering we are in directory \"\"",
            "* Connection #0 to host 127.0.0.1:47931 left intact",
        ];
        string[] actual = run.Events.Transcript.TakeLast(expected.Length).ToArray();
        DiffLines(diagnostics, "last transcript lines", expected, actual);
        CollectionAssert.AreEqual(expected, actual);
        diagnostics.Assert("result", TransferResult.Failure(CurlExitCode.BadDownloadResume, "Offset (200) was beyond file size (5)"), run.Result);
        Assert.AreEqual(TransferResult.Failure(CurlExitCode.BadDownloadResume, "Offset (200) was beyond file size (5)"), run.Result);
    }

    [TestMethod]
    public async Task ExecuteAsync_MaxFileSizeExceeded_ReportsTheDirectoryAndLeftIntactLinesAndFailsWithExit63()
    {
        var diagnostics = TestDiagnostics.For(TestContext);

        // curl -v --max-filesize 50 ftp://127.0.0.1:<port>/f.txt, SIZE answered 213 100, measured 2026-10-02 (BL-1251).
        diagnostics.Arrange("option", "--max-filesize 50");
        DataRun run = await RunAsync(diagnostics, "/f.txt", LoggedIn + Epsv + "200 Type set\r\n213 100\r\n" + Bye, context => context.MaxFileSize = 50);

        string[] expected =
        [
            "> SIZE f.txt\r\n",
            "< 213 100\r\n",
            "* Maximum file size exceeded",
            "* Remembering we are in directory \"\"",
            "* Connection #0 to host 127.0.0.1:47931 left intact",
        ];
        string[] actual = run.Events.Transcript.TakeLast(expected.Length).ToArray();
        DiffLines(diagnostics, "last transcript lines", expected, actual);
        CollectionAssert.AreEqual(expected, actual);
        diagnostics.Assert("exit code", CurlExitCode.FilesizeExceeded, run.Result.ExitCode);
        Assert.AreEqual(CurlExitCode.FilesizeExceeded, run.Result.ExitCode);
    }

    [TestMethod]
    public async Task ExecuteAsync_MaxFileSizeExceededWithARange_AbortsAndShutsTheConnectionDown()
    {
        var diagnostics = TestDiagnostics.For(TestContext);

        // curl -v -r 0-2 --max-filesize 50 ftp://127.0.0.1:<port>/f.txt, SIZE answered 213 100,
        // measured 2026-10-02 (BL-1251): ABOR, and the connection is not left intact.
        diagnostics.Arrange("options", "-r 0-2 --max-filesize 50");
        DataRun run = await RunAsync(
            diagnostics,
            "/f.txt",
            LoggedIn + Epsv + "200 Type set\r\n213 100\r\n502 Command not implemented\r\n" + Bye,
            context =>
            {
                context.Range = ByteRange.Bounded(0, 2);
                context.MaxFileSize = 50;
            });

        string[] expected =
        [
            "< 213 100\r\n",
            "* Maximum file size exceeded",
            "* Remembering we are in directory \"\"",
            "> ABOR\r\n",
            "< 502 Command not implemented\r\n",
            "* partial download completed, closing connection",
            "* shutting down connection #0",
        ];
        string[] actual = run.Events.Transcript.TakeLast(expected.Length).ToArray();
        DiffLines(diagnostics, "last transcript lines", expected, actual);
        CollectionAssert.AreEqual(expected, actual);
        diagnostics.Assert("exit code", CurlExitCode.FilesizeExceeded, run.Result.ExitCode);
        Assert.AreEqual(CurlExitCode.FilesizeExceeded, run.Result.ExitCode);
    }

    private static void DiffLines(TestDiagnostics diagnostics, string label, IEnumerable<string> expected, IEnumerable<string> actual) =>
        diagnostics.Diff(label, FtpDiagnostics.Escape(string.Join(" | ", expected)), FtpDiagnostics.Escape(string.Join(" | ", actual)));

    private static async Task<DataRun> RunAsync(
        TestDiagnostics diagnostics,
        string path,
        string replies,
        Action<MutableContext> adjust,
        ScriptedConnection? data = null,
        ScriptedPendingConnection? pending = null,
        string host = Host,
        IPEndPoint? controlPeer = null,
        long connectionNumber = 0,
        ScriptedPendingConnection? portPending = null)
    {
        diagnostics.ArrangeFtp($"ftp://{host}:{ControlPort}{path}", replies);
        var events = new RecordingTransferEvents();
        var control = new ScriptedConnection(Encoding.Latin1.GetBytes(replies))
        {
            LocalEndPoint = new IPEndPoint(IPAddress.Loopback, 55800),
            RemoteEndPoint = controlPeer ?? (host == Host ? new IPEndPoint(IPAddress.Loopback, ControlPort) : null),
        };
        var connector = new QueuedConnector(
            ConnectResult.Connected(control, timings: null, connectionNumber: connectionNumber),
            ConnectResult.Connected(data ?? new ScriptedConnection(Encoding.Latin1.GetBytes(File))));
        var listener = new QueuedListener(
            new[] { pending, portPending }.OfType<ScriptedPendingConnection>().Select(p => ListenResult.Listening(p)).ToArray());
        var context = MutableContext.Build(
            new TransferContext { Url = CurlUrl.Parse($"ftp://{host}:{ControlPort}{path}"), Output = new MemoryStream() },
            mutable =>
            {
                mutable.Events = events;
                adjust(mutable);
            });

        TransferResult result;
        using (diagnostics.Phase("transfer"))
        {
            result = await new FtpProtocolHandler(connector, listener, new QueuedTlsProvider()).ExecuteAsync(context);
        }

        diagnostics.ActResult(result);
        return new DataRun(result with { Report = null }, events);
    }

    /// <summary>One transfer and the events it reported.</summary>
    private sealed record DataRun(TransferResult Result, RecordingTransferEvents Events);
}
