using System.Net;
using System.Text;
using Curl.Original.Protocol.Ftp.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Ftp;

/// <summary>
/// STD-507, STD-574 and STD-575 (BL-7052): the <c>-v</c> lines, timeout texts and replies of curl 8.24.0's official
/// Windows build, measured on 2026-12-23 with <c>Record-CurlExchange.ps1 -Ftp</c>.
/// </summary>
[TestClass]
public sealed class FitnessStd507And574VerboseTests
{
    private const string Url = "ftp://127.0.0.1:47152/f";

    private const string Greeting = "220 Recorder ready\r\n";

    private const string LoggedIn = Greeting + "331 Password required\r\n230 Logged in\r\n257 \"/\" is current directory\r\n";

    private const string Passive = "229 Entering Extended Passive Mode (|||63829|)\r\n200 Type set\r\n";

    private const string Opened = "150 Opening BINARY mode data connection\r\n";

    private const string Completed = "226 Transfer complete\r\n";

    private const string Remembering = "Remembering we are in directory \"\"";

    private const string LeftIntact = "Connection #0 to host 127.0.0.1:47152 left intact";

    private const string Established = "Established connection to 127.0.0.1 (127.0.0.1 port 47152) from 127.0.0.1 port 50000 ";

    private static readonly TimeSpan OneSecond = TimeSpan.FromSeconds(1);

    private readonly SteppingTimeProvider clock = new();

    private readonly RecordingTransferEvents events = new();

    [TestMethod]
    public void ControlConnectionEstablished_ThroughAUnixSocket_NamesTheSocketAsCurl()
    {
        string line = FtpTransferMessages.ControlConnectionEstablished(new ConnectionOpenedEvent
        {
            HostName = "ftp.example",
            RemoteEndPoint = new System.Net.IPEndPoint(System.Net.IPAddress.Loopback, 21),
            LocalEndPoint = new System.Net.IPEndPoint(System.Net.IPAddress.Loopback, 50000),
            ConnectionNumber = 0,
            UnixSocketRemoteIp = "/tmp/s.sock",
        });

        Assert.AreEqual("Established connection to ftp.example (/tmp/s.sock port 0) from  port 0 ", line);
    }

    [TestMethod]
    public async Task ExecuteAsync_NoGreetingBeforeTheConnectTimeout_SaysServerResponseTimeoutAndClosesTheConnection()
    {
        var control = new StallingConnection();
        Task<TransferResult> run = StartAsync(new QueuedConnector(ConnectResult.Connected(control)), new QueuedTlsProvider(), _ => { });
        await control.Stalled;

        clock.Advance(OneSecond);
        TransferResult result = await run;

        Assert.AreEqual(CurlExitCode.OperationTimedOut, result.ExitCode);
        Assert.AreEqual("server response timeout", result.ErrorMessage);
        CollectionAssert.AreEqual(new[] { "server response timeout", "closing connection #0" }, events.Info);
    }

    [TestMethod]
    public async Task ExecuteAsync_ControlTlsHandshakeStalledPastTheConnectTimeout_SaysConnectionTimedOut()
    {
        var control = new ScriptedConnection(Encoding.Latin1.GetBytes(Greeting + "234 AUTH accepted\r\n"));
        var tls = new StallingTlsProvider();
        Task<TransferResult> run = StartAsync(
            new QueuedConnector(ConnectResult.Connected(control)), tls, mutable => mutable.SslLevel = TransportSecurityLevel.Required);
        await tls.Started;

        clock.Advance(OneSecond);
        TransferResult result = await run;

        Assert.AreEqual(CurlExitCode.OperationTimedOut, result.ExitCode);
        Assert.AreEqual("Connection timed out after 1000 milliseconds", result.ErrorMessage);
    }

    [TestMethod]
    public async Task ExecuteAsync_TransferCancelledWhileTheControlTlsHandshakeIsStalled_Ends()
    {
        var control = new ScriptedConnection(Encoding.Latin1.GetBytes(Greeting + "234 AUTH accepted\r\n"));
        var tls = new StallingTlsProvider();
        using var maxTime = new CancellationTokenSource();
        Task<TransferResult> run = StartAsync(
            new QueuedConnector(ConnectResult.Connected(control)),
            tls,
            mutable =>
            {
                mutable.SslLevel = TransportSecurityLevel.Required;
                mutable.CancellationToken = maxTime.Token;
            });
        await tls.Started;

        await maxTime.CancelAsync();

        await Assert.ThrowsAsync<OperationCanceledException>(async () => await run);
        Assert.IsTrue(control.IsDisposed);
    }

    [TestMethod]
    public async Task ExecuteAsync_LoggedIn_WritesTheEstablishedLineAfterTheEntryPath()
    {
        TransferResult result = await RunAsync(LoggedIn + Passive + "213 5\r\n" + Opened + Completed, "hello");

        Assert.IsTrue(result.IsSuccess, result.ErrorMessage);
        Assert.AreEqual(events.Info.IndexOf("Entry path is '/'") + 1, events.Info.IndexOf(Established));
        Assert.IsTrue(events.ConnectionsOpened[0].IsInfoLineHeld);
    }

    [TestMethod]
    public async Task ExecuteAsync_LoginRefused_WritesNoEstablishedLine()
    {
        TransferResult result = await RunAsync(Greeting + "331 Password required\r\n530 no\r\n", string.Empty);

        Assert.AreEqual(CurlExitCode.LoginDenied, result.ExitCode);
        Assert.DoesNotContain(Established, events.Info);
    }

    [TestMethod]
    [DataRow(99L, DisplayName = "-C 99 past the file")]
    [DataRow(null, DisplayName = "-C - of a complete file")]
    public async Task ExecuteAsync_UploadAlreadyComplete_NamesTheDirectoryAndLeavesTheConnectionIntact(long? resumeFrom)
    {
        TransferResult result = await RunAsync(
            LoggedIn + Passive + "213 26\r\n",
            string.Empty,
            mutable =>
            {
                mutable.Upload = new MemoryStream(new byte[26]);
                mutable.ResumeFrom = resumeFrom;
                mutable.ResumeUploadFromUnknownOffset = resumeFrom is null;
            });

        Assert.IsTrue(result.IsSuccess, result.ErrorMessage);
        CollectionAssert.AreEqual(
            new[] { "File already completely uploaded", Remembering, LeftIntact }, events.Info.TakeLast(3).ToArray());
    }

    [TestMethod]
    public async Task ExecuteAsync_ListingAnswered450_NamesTheDirectoryAndLeavesTheConnectionIntact()
    {
        TransferResult result = await RunAsync(
            LoggedIn + "250 OK\r\n" + Passive + "450 nothing\r\n", string.Empty, url: "ftp://127.0.0.1:47152/d/");

        Assert.IsTrue(result.IsSuccess, result.ErrorMessage);
        CollectionAssert.AreEqual(
            new[] { "Remembering we are in directory \"d/\"", LeftIntact }, events.Info.TakeLast(2).ToArray());
    }

    [TestMethod]
    public async Task ExecuteAsync_RangeAtTheFileSize_SendsAbortWithoutReadingItsReply()
    {
        var control = new ScriptedConnection(Encoding.Latin1.GetBytes(LoggedIn + Passive + "213 26\r\n"));

        TransferResult result = await StartAsync(
            new QueuedConnector(ConnectResult.Connected(control), ConnectResult.Connected(new ScriptedConnection())),
            new QueuedTlsProvider(),
            mutable => mutable.Range = ByteRange.Bounded(26, 30));

        Assert.IsTrue(result.IsSuccess, result.ErrorMessage);
        Assert.AreEqual(213, result.Report!.ResponseCode);
        StringAssert.Contains(Encoding.Latin1.GetString(control.Sent), "ABOR\r\n");
    }

    [TestMethod]
    [DataRow("", DisplayName = "no byte sent")]
    [DataRow("abc", DisplayName = "fewer bytes than the range")]
    public async Task ExecuteAsync_RangeOfUnknownSizeEndingShort_SendsNoAbortAndReadsTheTransferReply(string data)
    {
        var control = new ScriptedConnection(Encoding.Latin1.GetBytes(LoggedIn + Passive + "500 no\r\n" + Opened + Completed));

        TransferResult result = await StartAsync(
            new QueuedConnector(ConnectResult.Connected(control), ConnectResult.Connected(Data(data))),
            new QueuedTlsProvider(),
            mutable => mutable.Range = ByteRange.Bounded(0, 4));

        Assert.IsTrue(result.IsSuccess, result.ErrorMessage);
        Assert.AreEqual(226, result.Report!.ResponseCode);
        Assert.DoesNotContain("ABOR", Encoding.Latin1.GetString(control.Sent));
        Assert.Contains("partial download completed, closing connection", events.Info);
    }

    [TestMethod]
    public async Task ExecuteAsync_EmptyUpload_SaysRequestCompletelySentOff()
    {
        TransferResult result = await RunAsync(
            LoggedIn + Passive + Opened + Completed, string.Empty, mutable => mutable.Upload = new MemoryStream());

        Assert.IsTrue(result.IsSuccess, result.ErrorMessage);
        Assert.Contains("Request completely sent off", events.Info);
    }

    [TestMethod]
    public async Task ExecuteAsync_PathFromTheRoot_RemembersTheDirectoryWithOneLeadingSlash()
    {
        TransferResult result = await RunAsync(
            LoggedIn + "250 OK\r\n250 OK\r\n" + Passive + "213 5\r\n" + Opened + Completed,
            "hello",
            url: "ftp://127.0.0.1:47152/%2fproc/x");

        Assert.IsTrue(result.IsSuccess, result.ErrorMessage);
        Assert.Contains("Remembering we are in directory \"/proc/\"", events.Info);
    }

    [TestMethod]
    public async Task ExecuteAsync_DataConnectionResetAfterTheLastByte_EndsWithExit56()
    {
        var data = Data("hello");
        data.FailReadsWhenExhausted = true;

        TransferResult result = await StartAsync(
            new QueuedConnector(
                ConnectResult.Connected(new ScriptedConnection(Encoding.Latin1.GetBytes(LoggedIn + Passive + "213 5\r\n" + Opened + Completed))),
                ConnectResult.Connected(data)),
            new QueuedTlsProvider(),
            _ => { });

        Assert.AreEqual(CurlExitCode.RecvError, result.ExitCode);
        Assert.AreEqual(5, result.BytesTransferred);
    }

    [TestMethod]
    public async Task ExecuteAsync_ProtectedTransferStoppedBeforeData_CancelsTheDataHandshakeBeforeClosingItsConnection()
    {
        var data = new ScriptedConnection();
        var tls = new StallingTlsProvider(
            ConnectResult.Connected(new ScriptedConnection(Encoding.Latin1.GetBytes(
                "331 Password required\r\n230 Logged in\r\n200 PBSZ=0\r\n200 PROT P\r\n257 \"/\" is current directory\r\n" + Passive + "550 no\r\n"))))
        {
            DataConnection = data,
        };

        TransferResult result = await StartAsync(
            new QueuedConnector(
                ConnectResult.Connected(new ScriptedConnection(Encoding.Latin1.GetBytes(Greeting + "234 AUTH accepted\r\n"))),
                ConnectResult.Connected(data)),
            tls,
            mutable =>
            {
                mutable.SslLevel = TransportSecurityLevel.Required;
                mutable.Range = ByteRange.FromOffset(0);
            });

        Assert.AreEqual(CurlExitCode.RemoteFileNotFound, result.ExitCode);
        Assert.IsFalse(tls.ConnectionWasClosedWhenCancelled);
        Assert.IsTrue(data.IsDisposed);
        Assert.IsFalse(events.Info.Any(line => line.StartsWith("Established 2nd", StringComparison.Ordinal)));
    }

    [TestMethod]
    public async Task ExecuteAsync_ProtectedDownload_WritesTheSecondEstablishedLineAfterTheTransferOpens()
    {
        var control = new ScriptedConnection(Encoding.Latin1.GetBytes(Greeting + "234 AUTH accepted\r\n"));
        var tls = new QueuedTlsProvider(
            ConnectResult.Connected(new ScriptedConnection(Encoding.Latin1.GetBytes(
                "331 Password required\r\n230 Logged in\r\n200 PBSZ=0\r\n200 PROT P\r\n257 \"/\" is current directory\r\n" + Passive + "213 5\r\n" + Opened + Completed))),
            ConnectResult.Connected(Data("hello")));

        TransferResult result = await StartAsync(
            new ReportingConnector(ConnectResult.Connected(control), ConnectResult.Connected(new ScriptedConnection())),
            tls,
            mutable => mutable.SslLevel = TransportSecurityLevel.Required);

        Assert.IsTrue(result.IsSuccess, result.ErrorMessage);
        int second = events.Info.FindIndex(line => line.StartsWith("Established 2nd connection", StringComparison.Ordinal));
        Assert.IsGreaterThan(events.Info.IndexOf("Getting file with size: 5"), second);
    }

    /// <summary>A queued connector that reports each connection opened, as <c>TcpConnector</c> does.</summary>
    private sealed class ReportingConnector(params ConnectResult[] results) : IConnector
    {
        private int connects;

        public ValueTask<ConnectResult> ConnectAsync(ConnectTarget target, CancellationToken cancellationToken)
        {
            target.Events.ReportConnectionOpened(new ConnectionOpenedEvent
            {
                HostName = target.Host,
                RemoteEndPoint = new IPEndPoint(IPAddress.Loopback, target.Port),
                LocalEndPoint = new IPEndPoint(IPAddress.Loopback, 50000),
                ConnectionNumber = 0,
            });
            return ValueTask.FromResult(results[connects++]);
        }
    }

    private static ScriptedConnection Data(string data) =>
        data.Length == 0 ? new ScriptedConnection() : new ScriptedConnection(Encoding.Latin1.GetBytes(data));

    private Task<TransferResult> RunAsync(string replies, string data, Action<MutableContext>? adjust = null, string url = Url) =>
        StartAsync(
            new ReportingConnector(
                ConnectResult.Connected(new ScriptedConnection(Encoding.Latin1.GetBytes(replies))),
                ConnectResult.Connected(Data(data))),
            new QueuedTlsProvider(),
            adjust ?? (_ => { }),
            url);

    private Task<TransferResult> StartAsync(IConnector connector, ITlsProvider tls, Action<MutableContext> adjust, string url = Url)
    {
        TransferContext context = MutableContext.Build(
            new TransferContext { Url = CurlUrl.Parse(url), Output = new MemoryStream() },
            mutable =>
            {
                mutable.Events = events;
                mutable.TimeProvider = clock;
                mutable.ConnectTimeout = OneSecond;
                adjust(mutable);
            });
        return new FtpProtocolHandler(connector, new QueuedListener(), tls).ExecuteAsync(context).AsTask();
    }
}
