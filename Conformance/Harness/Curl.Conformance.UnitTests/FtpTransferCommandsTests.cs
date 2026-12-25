using System.Text;
using Curl.Protocol.Abstractions;

namespace Curl.Conformance;

/// <summary>Pins that <see cref="FtpTransferCommands"/> answers PASV, EPSV, RETR, LIST, NLST, SIZE, MDTM and REST as ftpserver.pl does.</summary>
[TestClass]
public sealed class FtpTransferCommandsTests
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    [DataRow("", "PASV", "227 Entering Passive Mode (127,0,0,1,35,45)\r\n")]
    [DataRow("<servercmd>\nPASVBADIP\n</servercmd>\n", "PASV", "227 Entering Passive Mode (1,2,3,4,35,45)\r\n")]
    [DataRow("", "EPSV", "229 Entering Passive Mode (|||9005|)\r\n")]
    public void TryAnswer_PassiveCommand_OpensADataConnectionAndNamesItsPort(string reply, string command, string expected)
    {
        List<FtpDataConnection> opened = [];
        FtpTransferCommands commands = Create(reply, opened);

        string answer = Answer(commands, command, string.Empty);

        Assert.AreEqual(expected, answer);
        Assert.HasCount(1, opened);
    }

    [TestMethod]
    [DataRow("<data>\nhello\n</data>\n", "1", "150 Binary data connection for 1 () (6 bytes).\r\n226 File transfer complete\r\n", "hello\n")]
    [DataRow("<data2>\npart\n</data2>\n", "/dir/20002", "150 Binary data connection for 2 (2) (5 bytes).\r\n226 File transfer complete\r\n", "part\n")]
    [DataRow("<data>\nhello\n</data>\n<servercmd>\nRETRWEIRDO\n</servercmd>\n", "1", "150 Binary data connection for 1 () (6 bytes).\r\n226 File transfer complete\r\n", "hello\n")]
    [DataRow("<data>\nhello\n</data>\n<servercmd>\nRETRNOSIZE\n</servercmd>\n", "1", "150 Binary data connection for 1 () size?.\r\n226 File transfer complete\r\n", "hello\n")]
    [DataRow("<data>\nhello\n</data>\n<servercmd>\nRETRSIZE 99\n</servercmd>\n", "1", "150 Binary data connection for 1 () (99 bytes).\r\n226 File transfer complete\r\n", "hello\n")]
    [DataRow("<data sendzero=\"yes\">\n</data>\n", "1", "150 Binary data connection for 1 () (0 bytes).\r\n226 File transfer complete\r\n", "")]
    public async Task TryAnswer_RetrAfterPasv_SendsTheDataAndClosesTheDataConnection(string reply, string argument, string expected, string expectedData)
    {
        List<FtpDataConnection> opened = [];
        FtpTransferCommands commands = Create(reply, opened);
        Answer(commands, "PASV", string.Empty);

        string answer = Answer(commands, "RETR", argument);

        Assert.AreEqual(expected, answer);
        Assert.AreEqual(expectedData, await ReadToEndAsync(opened[0]));
    }

    [TestMethod]
    [DataRow("<data>\nhello\n</data>\n", "file", "550 : No such file or directory.\r\n")]
    [DataRow("<data>\nhello\n</data>\n", "1x", "550 1x: No such file or directory.\r\n")]
    [DataRow("", "1", "550 1: No such file or directory.\r\n")]
    [DataRow("<data>\n</data>\n", "1", "550 1: No such file or directory.\r\n")]
    public void TryAnswer_RetrOfNoData_AnswersNoSuchFile(string reply, string argument, string expected)
    {
        FtpTransferCommands commands = Create(reply, []);
        Answer(commands, "EPSV", string.Empty);

        Assert.AreEqual(expected, Answer(commands, "RETR", argument));
    }

    [TestMethod]
    public void TryAnswer_RestThenRetr_TakesTheOffsetOffTheSizeOnce()
    {
        FtpTransferCommands commands = Create("<data>\nhello\n</data>\n", []);
        Answer(commands, "PASV", string.Empty);

        string rest = Answer(commands, "REST", " 4");
        string first = Answer(commands, "RETR", "1");
        Answer(commands, "PASV", string.Empty);
        string second = Answer(commands, "RETR", "1");

        Assert.AreEqual(string.Empty, rest);
        Assert.StartsWith("150 Binary data connection for 1 () (2 bytes).", first);
        Assert.StartsWith("150 Binary data connection for 1 () (6 bytes).", second);
    }

    [TestMethod]
    [DataRow("RETR")]
    [DataRow("LIST")]
    [DataRow("NLST")]
    public void TryAnswer_TransferWithoutPasv_SendsNothing(string command)
    {
        FtpTransferCommands commands = Create("<data>\nhello\n</data>\n", []);

        Assert.AreEqual(string.Empty, Answer(commands, command, "1"));
    }

    [TestMethod]
    [DataRow("<data>\na\r\nb\n</data>\n", "LIST", "a\r\nb\r\n")]
    [DataRow("", "LIST", "")]
    [DataRow("", "NLST", "file\r\nwith space\r\nfake\r\n..\r\n ..\r\nfunny\r\nREADME\r\n")]
    public async Task TryAnswer_ListingAfterPasv_SendsTheListing(string reply, string command, string expectedData)
    {
        List<FtpDataConnection> opened = [];
        FtpTransferCommands commands = Create(reply, opened);
        Answer(commands, "PASV", string.Empty);

        string answer = Answer(commands, command, string.Empty);

        Assert.AreEqual("226 ASCII transfer complete\r\n", answer);
        Assert.AreEqual(expectedData, await ReadToEndAsync(opened[0]));
    }

    [TestMethod]
    [DataRow("<data>\nhello\n</data>\n", "/a/1/", "213 6\r\n")]
    [DataRow("", "1", "550 1: No such file or directory.\r\n")]
    [DataRow("<size>\n42\n</size>\n", "20003", "213 42\r\n")]
    [DataRow("<size>\n-1\n</size>\n", "1", "550 1: No such file or directory.\r\n")]
    [DataRow("<data>\nhello\n</data>\n", "file", "")]
    public void TryAnswer_Size_AnswersFromTheSizeOrDataPart(string reply, string argument, string expected)
    {
        Assert.AreEqual(expected, Answer(Create(reply, []), "SIZE", argument));
    }

    [TestMethod]
    [DataRow("<mdtm>\n213 20090213134353\n</mdtm>\n", "1", "213 20090213134353\r\n")]
    [DataRow("<mdtm>\n-1\n</mdtm>\n", "20001", "550 2: no such file.\r\n")]
    [DataRow("<mdtm>\n0\n</mdtm>\n", "1", "500 MDTM: no such command.\r\n")]
    [DataRow("<mdtm>\n-x\n</mdtm>\n", "1", "-x\r\n")]
    [DataRow("<mdtm>\n-0\n</mdtm>\n", "1", "-0\r\n")]
    [DataRow("<mdtm>\n-\n</mdtm>\n", "1", "-\r\n")]
    [DataRow("<mdtm>\n213 1\n</mdtm>\n", "file", "500 MDTM: no such command.\r\n")]
    public void TryAnswer_Mdtm_AnswersFromTheMdtmPart(string reply, string argument, string expected)
    {
        Assert.AreEqual(expected, Answer(Create(reply, []), "MDTM", argument));
    }

    [TestMethod]
    [DataRow("/fully_simulated/UNIX/", "-r--r--r--    1 ftp-default ftp-default      38 Jan 11 10:00 chmod1\r\n")]
    [DataRow("/fully_simulated/DOS/", "01-11-10  10:00AM                   38 chmod1\r\n")]
    public async Task TryAnswer_ListInSimulatedDirectory_SendsThatDirectorysListingNotTheCasesData(string directory, string expectedLine)
    {
        List<FtpDataConnection> opened = [];
        FtpTransferCommands commands = Create("<data>\ncase data\n</data>\n", opened);
        commands.ChangeDirectory(directory);
        Answer(commands, "EPSV", string.Empty);

        string answer = Answer(commands, "LIST", string.Empty);

        Assert.AreEqual("226 ASCII transfer complete\r\n", answer);
        Assert.Contains(expectedLine, await ReadToEndAsync(opened[0]));
    }

    [TestMethod]
    [DataRow("/fully_simulated/", "")]
    [DataRow("/other/", "case data\r\n")]
    public async Task TryAnswer_ListAfterChangeDirectory_SendsNothingForAnUnlistedSimulatedDirectoryAndTheCasesDataElsewhere(string directory, string expectedData)
    {
        List<FtpDataConnection> opened = [];
        FtpTransferCommands commands = Create("<data>\ncase data\n</data>\n", opened);
        commands.ChangeDirectory("/fully_simulated/UNIX/");
        commands.ChangeDirectory(directory);
        Answer(commands, "EPSV", string.Empty);

        Answer(commands, "LIST", string.Empty);

        Assert.AreEqual(expectedData, await ReadToEndAsync(opened[0]));
    }

    [TestMethod]
    [DataRow("file.txt", "150 Binary data connection for file.txt (35 bytes).\r\n226 File transfer complete\r\n", "This is content of file \"file.txt\"\n")]
    [DataRow("empty_file.dat", "150 Binary data connection for empty_file.dat (0 bytes).\r\n226 File transfer complete\r\n", "")]
    public async Task TryAnswer_RetrInSimulatedDirectory_SendsTheListedFilesContent(string name, string expected, string expectedData)
    {
        List<FtpDataConnection> opened = [];
        FtpTransferCommands commands = Create(string.Empty, opened);
        commands.ChangeDirectory("/fully_simulated/DOS/");
        Answer(commands, "EPSV", string.Empty);

        string answer = Answer(commands, "RETR", name);

        Assert.AreEqual(expected, answer);
        Assert.AreEqual(expectedData, await ReadToEndAsync(opened[0]));
    }

    [TestMethod]
    [DataRow("/fully_simulated/UNIX/", "nosuchfile")]
    [DataRow("/fully_simulated/", "file.txt")]
    public void TryAnswer_RetrOfAFileTheSimulatedListLacks_AnswersNothing(string directory, string name)
    {
        FtpTransferCommands commands = Create("<data>\nhello\n</data>\n", []);
        commands.ChangeDirectory(directory);
        Answer(commands, "EPSV", string.Empty);

        Assert.AreEqual(string.Empty, Answer(commands, "RETR", name));
    }

    [TestMethod]
    [DataRow("someothertext.txt", "213 47\r\n")]
    [DataRow("1", "550 1: No such file or directory.\r\n")]
    public void TryAnswer_SizeInSimulatedDirectory_AnswersFromTheListedFile(string name, string expected)
    {
        FtpTransferCommands commands = Create("<data>\nhello\n</data>\n", []);
        commands.ChangeDirectory("/fully_simulated/UNIX/");

        Assert.AreEqual(expected, Answer(commands, "SIZE", name));
    }

    [TestMethod]
    [DataRow("someothertext.txt", "Some junk ;-) This file does not really exist.\n")]
    [DataRow("some%2etxt", "percent in file name.\n")]
    public async Task TryAnswer_RetrInThePercentDirectory_SendsTheFileCurlAsksForByItsListedName(string name, string expectedData)
    {
        List<FtpDataConnection> opened = [];
        FtpTransferCommands commands = Create(string.Empty, opened);
        commands.ChangeDirectory("/fully_simulated/percent/");
        Answer(commands, "EPSV", string.Empty);

        Answer(commands, "RETR", name);

        Assert.AreEqual(expectedData, await ReadToEndAsync(opened[0]));
    }

    [TestMethod]
    public async Task TryAnswer_ListInThePercentDirectory_NamesAFileWithAPercentSignAndOneWithASlash()
    {
        List<FtpDataConnection> opened = [];
        FtpTransferCommands commands = Create(string.Empty, opened);
        commands.ChangeDirectory("/fully_simulated/percent/");
        Answer(commands, "EPSV", string.Empty);

        Answer(commands, "LIST", string.Empty);

        string listing = await ReadToEndAsync(opened[0]);
        Assert.Contains(" some%2etxt\r\n", listing);
        Assert.Contains(" really/special\r\n", listing);
    }
    [TestMethod]
    public void TryAnswer_OtherCommand_IsNotATransferCommand()
    {
        bool answered = Create(string.Empty, []).TryAnswer("LPRT", "1", out string answer);

        Assert.IsFalse(answered);
        Assert.AreEqual(string.Empty, answer);
    }

    [TestMethod]
    public async Task DataConnection_ReadBeforeSend_WaitsForTheData()
    {
        FtpDataConnection connection = new();
        byte[] buffer = new byte[8];

        ValueTask<int> read = connection.ReadAsync(buffer, TestContext.CancellationToken);
        bool waited = !read.IsCompleted;
        connection.Send("ab"u8);
        int count = await read;
        connection.Close();
        await connection.WriteAsync(new byte[] { 1 }, TestContext.CancellationToken);
        await connection.FlushAsync(TestContext.CancellationToken);
        int afterClose = await connection.ReadAsync(buffer, TestContext.CancellationToken);
        await connection.DisposeAsync();

        Assert.IsTrue(waited);
        Assert.AreEqual(2, count);
        Assert.AreEqual(0, afterClose);
        Assert.IsFalse(connection.IsSecure);
        Assert.IsNull(connection.RemoteEndPoint);
        Assert.IsNull(connection.LocalEndPoint);
    }

    [TestMethod]
    public async Task ConnectAsync_PassivePort_ReachesTheDataConnectionOnceThenIsRefused()
    {
        FtpServerConnector connector = new(
            ParsedTestCase.From("<reply>\n<data>\nhi\n</data>\n</reply>\n"),
            new NoListenPortConnector(new SwsHttpServerConnector(ParsedTestCase.From(string.Empty), TimeProvider.System)));
        ConnectResult control = await connector.ConnectAsync(new ConnectTarget("127.0.0.1", FtpServerConnector.FtpPort, false), TestContext.CancellationToken);
        await control.Connection!.WriteAsync(Encoding.Latin1.GetBytes("PASV\r\nRETR 1\r\n"), TestContext.CancellationToken);

        ConnectResult data = await connector.ConnectAsync(new ConnectTarget("127.0.0.1", FtpServerConnector.PassivePort, false), TestContext.CancellationToken);
        ConnectResult again = await connector.ConnectAsync(new ConnectTarget("127.0.0.1", NoListenPortConnector.NoListenPort, false), TestContext.CancellationToken);
        ConnectResult passiveAgain = await connector.ConnectAsync(new ConnectTarget("127.0.0.1", FtpServerConnector.PassivePort, false), TestContext.CancellationToken);

        Assert.AreEqual("hi\n", await ReadToEndAsync(data.Connection!));
        Assert.IsTrue(again.IsConnectionRefused);
        Assert.IsTrue(passiveAgain.IsConnectionRefused);
    }

    [TestMethod]
    [DataRow("NODATACONN", "")]
    [DataRow("NODATACONN425", "150 Opening data connection\r\n425 Can't open data connection\r\n")]
    [DataRow("NODATACONN421", "150 Opening data connection\r\n421 Connection timed out\r\n")]
    [DataRow("NODATACONN150", "150 Opening data connection\r\n")]
    public void TryAnswer_TransferUnderNoDataConn_OpensNoPassiveConnectionAndAnswersAsFtpserverDoes(string serverCommand, string expected)
    {
        List<FtpDataConnection> opened = [];
        FtpTransferCommands commands = Create($"<servercmd>\n{serverCommand}\n</servercmd>\n<data>\nhi\n</data>\n", opened);

        string passive = Answer(commands, "EPSV", string.Empty);

        Assert.AreEqual("229 Entering Passive Mode (|||9005|)\r\n", passive);
        Assert.IsEmpty(opened);
        foreach (string command in new[] { "RETR", "LIST", "NLST", "STOR", "APPE" })
        {
            Assert.AreEqual(expected, Answer(commands, command, "1"), command);
        }
    }

    [TestMethod]
    public void TryAnswer_PortUnderNoDataConn_ConnectsToNothing()
    {
        List<int> connected = [];
        FtpTransferCommands commands = new(ParsedTestCase.From("<reply>\n<servercmd>\nNODATACONN425\n</servercmd>\n</reply>\n"), _ => { }, port => { connected.Add(port); return null; }, _ => { });

        string answer = Answer(commands, "PORT", "127,0,0,1,35,47");

        Assert.AreEqual(string.Empty, answer);
        Assert.IsEmpty(connected);
    }

    [TestMethod]
    [DataRow("LIST", "150 here comes a directory\r\n")]
    [DataRow("SIZE 1", "550 1: No such file or directory.\r\n")]
    [DataRow("LPRT 1", "500 LPRT is not dealt with!\r\n")]
    public void Responder_WithTransferCommands_AnswersAfterTheDisplayText(string line, string expected)
    {
        FtpControlChannelResponder responder = new(LineProtocolServerCommands.Read([]), Create(string.Empty, []));

        LineProtocolReply reply = responder.Answer(line);

        Assert.AreEqual(expected, Encoding.Latin1.GetString(reply.Bytes.Span));
    }

    [TestMethod]
    [DataRow("PORT", "127,0,0,1,35,46", "")]
    [DataRow("PORT", "x127,0,0,1,35,46x", "")]
    [DataRow("EPRT", "|1|127.0.0.1|9006|", "200 Thanks for dropping by. We contact you later\r\n")]
    public async Task TryAnswer_ActiveCommandThenRetr_SendsTheDataOverTheConnectionCurlAccepts(string command, string argument, string expected)
    {
        FtpActiveModeListener listener = new();
        ListenResult listening = await listener.ListenAsync(new ListenTarget(System.Net.IPAddress.Loopback, 0, 0), TestContext.CancellationToken);
        FtpTransferCommands commands = new(ParsedTestCase.From("<reply>\n<data>\nhello\n</data>\n</reply>\n"), _ => { }, listener.Connect, _ => { });

        string answer = Answer(commands, command, argument);
        string retrieved = Answer(commands, "RETR", "1");
        ConnectResult accepted = await listening.PendingConnection!.AcceptAsync(TestContext.CancellationToken);

        Assert.AreEqual(expected, answer);
        Assert.AreEqual("150 Binary data connection for 1 () (6 bytes).\r\n226 File transfer complete\r\n", retrieved);
        Assert.AreEqual("hello\n", await ReadToEndAsync(accepted.Connection!));
        Assert.AreEqual(new System.Net.IPEndPoint(System.Net.IPAddress.Loopback, FtpActiveModeListener.FirstPort), listening.PendingConnection.LocalEndPoint);
        Assert.IsNull(listener.Connect(FtpActiveModeListener.FirstPort));
    }

    [TestMethod]
    [DataRow("PORT", "127,0,0,1", "500 silly you, go away\r\n")]
    [DataRow("EPRT", "|1|", "500 silly you, go away\r\n")]
    [DataRow("PORT", "127,0,0,1,0,0", "")]
    [DataRow("EPRT", "|1|127.0.0.1|65536|", "200 Thanks for dropping by. We contact you later\r\n")]
    [DataRow("PORT", "127,0,0,1,35,47", "")]
    public void TryAnswer_ActiveCommandReachingNoListener_LeavesNoDataConnection(string command, string argument, string expected)
    {
        List<int> connected = [];
        FtpTransferCommands commands = new(ParsedTestCase.From("<reply>\n</reply>\n"), _ => { }, port => { connected.Add(port); return null; }, _ => { });

        string answer = Answer(commands, command, argument);

        Assert.AreEqual(expected, answer);
        Assert.AreEqual(string.Empty, Answer(commands, "STOR", "1"));
        Assert.HasCount(argument.EndsWith("35,47", StringComparison.Ordinal) ? 1 : 0, connected);
    }

    [TestMethod]
    [DataRow("STOR", "", "125 Gimme gimme gimme!\r\n226 File transfer complete\r\n")]
    [DataRow("APPE", "<servercmd>\nSTOR 552 disk full\n</servercmd>\n", "125 Gimme gimme gimme!\r\n552 disk full\r\n")]
    public async Task TryAnswer_UploadAfterPasv_HandsTheDataConnectionOverAsTheUpload(string command, string reply, string expected)
    {
        List<FtpDataConnection> opened = [];
        List<FtpDataConnection> uploads = [];
        FtpTransferCommands commands = new(ParsedTestCase.From($"<reply>\n{reply}</reply>\n"), opened.Add, _ => null, uploads.Add);
        Answer(commands, "PASV", string.Empty);

        string answer = Answer(commands, command, "1");
        await opened[0].WriteAsync(Encoding.Latin1.GetBytes("up"), TestContext.CancellationToken);
        await opened[0].WriteAsync(Encoding.Latin1.GetBytes("load"), TestContext.CancellationToken);

        Assert.AreEqual(expected, answer);
        Assert.AreSame(opened[0], uploads.Single());
        Assert.AreEqual("upload", Encoding.Latin1.GetString(uploads[0].ReceivedBytes));
        Assert.AreEqual(string.Empty, Answer(commands, command, "1"));
    }

    [TestMethod]
    public async Task FtpServerConnector_StorOverActiveMode_RecordsTheUploadedBytes()
    {
        FtpServerConnector server = new(ParsedTestCase.From("<reply>\n</reply>\n"), new NoListenPortConnector(null!));
        Assert.IsTrue(server.UploadedBytes.IsEmpty);
        ListenResult listening = await server.ActiveModeListener.ListenAsync(new ListenTarget(System.Net.IPAddress.Loopback, 9010, 9010), TestContext.CancellationToken);
        ConnectResult control = await server.ConnectAsync(new ConnectTarget("127.0.0.1", FtpServerConnector.FtpPort, false), TestContext.CancellationToken);
        IConnection connection = control.Connection!;
        await connection.WriteAsync(Encoding.Latin1.GetBytes("PORT 127,0,0,1,35,50\r\nSTOR 1\r\n"), TestContext.CancellationToken);
        ConnectResult accepted = await listening.PendingConnection!.AcceptAsync(TestContext.CancellationToken);
        await accepted.Connection!.WriteAsync(Encoding.Latin1.GetBytes("uploaded bytes\n"), TestContext.CancellationToken);
        await listening.PendingConnection.DisposeAsync();

        Assert.AreEqual("uploaded bytes\n", Encoding.Latin1.GetString(server.UploadedBytes.Span));
    }

    [TestMethod]
    public async Task TryAnswer_RetrUnderStalldata_AnswersTheDisplayTextAndLeavesTheDataConnectionOpenAndSilent()
    {
        List<FtpDataConnection> opened = [];
        FtpTransferCommands commands = Create("<data>\nhello\n</data>\n<servercmd>\nSTALLDATA\n</servercmd>\n", opened);
        Answer(commands, "PASV", string.Empty);

        string answer = Answer(commands, "RETR", "1");
        Task<int> read = opened[0].ReadAsync(new byte[16], TestContext.CancellationToken).AsTask();
        await Task.Delay(50, TestContext.CancellationToken);

        Assert.AreEqual("150 Binary data connection for 1 () (6 bytes).\r\n", answer);
        Assert.IsFalse(read.IsCompleted);
    }

    [TestMethod]
    public async Task TryAnswer_RetrUnderSlowdowndata_SendsOneByteEach5Milliseconds()
    {
        ManualTimeProvider clock = new();
        List<FtpDataConnection> opened = [];
        FtpTransferCommands commands = new(ParsedTestCase.From("<reply>\n<data>\nhi\n</data>\n<servercmd>\nSLOWDOWNDATA\n</servercmd>\n</reply>\n"), opened.Add, _ => null, _ => { }, clock);
        Answer(commands, "PASV", string.Empty);

        string answer = Answer(commands, "RETR", "1");
        byte[] buffer = new byte[64];
        int first = await opened[0].ReadAsync(buffer, TestContext.CancellationToken);
        Task<int> second = opened[0].ReadAsync(buffer, TestContext.CancellationToken).AsTask();
        bool secondBeforeTheWait = second.IsCompleted;
        clock.Advance(FtpDataConnection.SlowDataByteDelay);

        Assert.AreEqual("150 Binary data connection for 1 () (3 bytes).\r\n226 File transfer complete\r\n", answer);
        Assert.AreEqual(1, first);
        Assert.IsFalse(secondBeforeTheWait);
        Assert.AreEqual(1, await second);
    }

    [TestMethod]
    public async Task TryAnswer_RetrUnderSlowdowndata_SendsEveryByteThenCloses()
    {
        List<FtpDataConnection> opened = [];
        FtpTransferCommands commands = new(ParsedTestCase.From("<reply>\n<data>\nhello\n</data>\n<servercmd>\nSLOWDOWNDATA\n</servercmd>\n</reply>\n"), opened.Add, _ => null, _ => { }, new WaitSkippingTimeProvider());
        Answer(commands, "PASV", string.Empty);

        Answer(commands, "RETR", "1");

        Assert.AreEqual("hello\n", await ReadToEndAsync(opened[0]));
    }

    private static FtpTransferCommands Create(string reply, List<FtpDataConnection> opened) =>
        new(ParsedTestCase.From($"<reply>\n{reply}</reply>\n"), opened.Add, _ => null, _ => { });

    private static string Answer(FtpTransferCommands commands, string command, string argument)
    {
        Assert.IsTrue(commands.TryAnswer(command, argument, out string answer));
        return answer;
    }

    private async Task<string> ReadToEndAsync(IConnection connection)
    {
        List<byte> bytes = [];
        byte[] buffer = new byte[64];
        int count;
        while ((count = await connection.ReadAsync(buffer, TestContext.CancellationToken)) > 0)
        {
            bytes.AddRange(buffer.AsSpan(0, count));
        }

        return Encoding.Latin1.GetString([.. bytes]);
    }
}
