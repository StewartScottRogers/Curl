using System.Net;
using System.Text;

using Curl.Original.Protocol.Ftp.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Ftp;

/// <summary>
/// STD-627: a passive data connection was dialled on the URL's host at the data port, for which no <c>--resolve</c> or
/// <c>--connect-to</c> entry is given, so an upload could go to another server than the control connection's. curl 8.24.0
/// dials the control connection's own peer address, and names the control connection's host and port for
/// <c>--connect-to</c> (measured on Windows and Linux).
/// </summary>
[TestClass]
public sealed class FitnessStd627PassiveDataTargetTests
{
    private const string Epsv = "229 Entering Extended Passive Mode (|||40000|)\r\n";

    private const string Pasv = "227 Entering Passive Mode (192,0,2,3,156,64)\r\n";

    private const string LoggedIn = "220 ready\r\n331 Password required\r\n230 Logged in\r\n257 \"/\" is current directory\r\n";

    private readonly RecordingTransferEvents events = new();

    [TestMethod]
    [DataRow(false, true, "192.0.2.7", DisplayName = "EPSV")]
    [DataRow(true, true, "192.0.2.7", DisplayName = "PASV")]
    [DataRow(true, false, "192.0.2.3", DisplayName = "PASV with --no-ftp-skip-pasv-ip")]
    public async Task ExecuteAsync_PassiveDataConnection_IsDialledOnAnAddressAndMatchedByTheControlConnection(bool disableEpsv, bool skipsPasvIp, string dialled)
    {
        QueuedConnector connector = Connector(disableEpsv ? Pasv : Epsv, ConnectResult.Connected(ScriptedConnection.FromReplies("hello")));

        TransferResult result = await RunAsync(connector, disableEpsv, skipsPasvIp);

        Assert.IsTrue(result.IsSuccess, result.ErrorMessage);
        Assert.AreEqual(dialled, connector.Targets[1].Host);
        Assert.AreEqual(40000, connector.Targets[1].Port);
        Assert.AreEqual(("ftp.example.com", 2121), connector.ConnectToMatches[1]);
        Assert.IsNull(connector.ConnectToMatches[0]);
        CollectionAssert.Contains(events.Info, $"Connecting to {dialled} port 40000");
    }

    [TestMethod]
    public async Task ExecuteAsync_ThroughAProxy_AsksItForTheUrlsHost()
    {
        QueuedConnector connector = Connector(Epsv, ConnectResult.Connected(ScriptedConnection.FromReplies("hello")));

        TransferResult result = await RunAsync(connector, proxy: new ProxyEndpoint(ProxyKind.Socks5Hostname, "127.0.0.1", 1080, null));

        Assert.IsTrue(result.IsSuccess, result.ErrorMessage);
        Assert.AreEqual("ftp.example.com", connector.Targets[1].Host);
        Assert.AreEqual(("ftp.example.com", 2121), connector.ConnectToMatches[1]);
    }

    [TestMethod]
    [DataRow("after 5 ms: Could not connect to server", "via 192.0.2.7:40000 after 5 ms: Could not connect to server", DisplayName = "the peer")]
    [DataRow("via mapped:40000 after 5 ms: Could not connect to server", "via mapped:40000 after 5 ms: Could not connect to server", DisplayName = "a --connect-to host")]
    public async Task ExecuteAsync_DataDialFails_NamesTheControlConnectionAndTheDialledHost(string reason, string expected)
    {
        QueuedConnector connector = Connector(Pasv, ConnectResult.Failed(CurlExitCode.CouldntConnect, "Failed to connect to 192.0.2.7:40000 " + reason));

        TransferResult result = await RunAsync(connector, disableEpsv: true);

        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode);
        Assert.AreEqual("Failed to connect to ftp.example.com:2121 " + expected, result.ErrorMessage);
    }

    [TestMethod]
    public void Rewrite_OfAScopedAddress_LeavesTheZoneOut()
    {
        var failure = new FtpDataConnectFailure("fe80::1%4", 40000, new FtpControlConnectionName(0, "h", 21));

        Assert.AreEqual("Failed to connect to h:21 via fe80::1:40000 after 5 ms: no", failure.Rewrite("Failed to connect to fe80::1:40000 after 5 ms: no"));
        Assert.AreEqual("Could not resolve host: h", failure.Rewrite("Could not resolve host: h"));
    }

    [TestMethod]
    public async Task ExecuteAsync_ControlConnectionMappedToAnotherHost_NamesThatHostForTheSecondConnectionOnAReuseToo()
    {
        ScriptedConnection control = Control(Epsv + "200 Type set\r\n213 5\r\n150 go\r\n226 done\r\n" + Epsv + "213 5\r\n150 go\r\n226 done\r\n");
        var keeping = new KeepingConnection(control);
        var connector = new MappedConnector(keeping);
        var handler = new FtpProtocolHandler(connector, new QueuedListener(), new QueuedTlsProvider());

        TransferResult first = await handler.ExecuteAsync(Context());
        TransferResult second = await handler.ExecuteAsync(Context());

        Assert.IsTrue(first.IsSuccess, first.ErrorMessage);
        Assert.IsTrue(second.IsSuccess, second.ErrorMessage);
        CollectionAssert.AreEqual(
            new[] { "mapped.example", "mapped.example" },
            events.ConnectionsOpened.Where(opened => opened.IsSecondConnection).Select(opened => opened.HostName).ToArray());
    }

    [TestMethod]
    public async Task ExecuteAsync_DataConnectionThroughASocksProxy_SaysTheSecondSocksConnectionOpened()
    {
        var connector = new QueuedConnector(
            ConnectResult.Connected(Control(Epsv + "200 Type set\r\n213 5\r\n150 go\r\n226 done\r\n")),
            ConnectResult.Connected(ScriptedConnection.FromReplies("hello")))
        {
            DataConnectReports = data => data.ReportInfo("Opened SOCKS connection from 127.0.0.1 port 5 to h port 40000 (via 127.0.0.1 port 1080)"),
        };

        await RunAsync(connector, proxy: new ProxyEndpoint(ProxyKind.Socks5Hostname, "127.0.0.1", 1080, null));

        CollectionAssert.Contains(events.Info, "Opened 2nd SOCKS connection from 127.0.0.1 port 5 to h port 40000 (via 127.0.0.1 port 1080)");
    }

    private static ScriptedConnection Control(string replies) =>
        new(Encoding.Latin1.GetBytes(LoggedIn + replies)) { RemoteEndPoint = new IPEndPoint(IPAddress.Parse("192.0.2.7"), 2121) };

    private static QueuedConnector Connector(string passiveReply, ConnectResult data) =>
        new(ConnectResult.Connected(Control(passiveReply + "200 Type set\r\n213 5\r\n150 go\r\n226 done\r\n")), data);

    private TransferContext Context(bool disableEpsv = false, bool skipsPasvIp = true, ProxyEndpoint? proxy = null) => new()
    {
        Url = CurlUrl.Parse("ftp://ftp.example.com:2121/a.txt"),
        Output = new MemoryStream(),
        Events = events,
        FtpDisableEpsv = disableEpsv,
        FtpSkipPasvIp = skipsPasvIp,
        Proxy = proxy,
    };

    private Task<TransferResult> RunAsync(QueuedConnector connector, bool disableEpsv = false, bool skipsPasvIp = true, ProxyEndpoint? proxy = null) =>
        new FtpProtocolHandler(connector, new QueuedListener(), new QueuedTlsProvider()).ExecuteAsync(Context(disableEpsv, skipsPasvIp, proxy)).AsTask();

    /// <summary>Serves the kept control connection, named by the host <c>--connect-to</c> gave it when it is new, and a fresh data connection for each other target.</summary>
    private sealed class MappedConnector(KeepingConnection control) : IConnector
    {
        private bool opened;

        public ValueTask<ConnectResult> ConnectAsync(ConnectTarget target, CancellationToken cancellationToken)
        {
            bool isControl = target.Port == 2121;
            if (isControl && opened)
            {
                return ValueTask.FromResult(ConnectResult.Connected(control, null, isReused: true));
            }

            opened = true;
            target.Events.ReportConnectionOpened(new ConnectionOpenedEvent
            {
                HostName = isControl ? "mapped.example" : target.Host,
                RemoteEndPoint = new IPEndPoint(IPAddress.Loopback, target.Port),
                LocalEndPoint = new IPEndPoint(IPAddress.Loopback, 50000),
                ConnectionNumber = 0,
            });
            return ValueTask.FromResult(ConnectResult.Connected(isControl ? control : ScriptedConnection.FromReplies("hello")));
        }
    }
}
