using System.Net;
using System.Text;

using Curl.Original.Protocol.Ftp.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Ftp;

/// <summary>
/// STD-626: an active transfer under <c>PROT P</c> against a server that connects back only after its <c>150</c>, which
/// ended in a null reference because nobody started the data connection's TLS handshake. curl 8.24.0 writes
/// <c>Data conn was not available immediately</c>, the two accept lines, the handshake's lines and then
/// <c>Established 2nd connection</c> (measured on Windows and Linux with <c>-P - --ssl-reqd</c>, <c>--ssl</c> and
/// <c>ftps://</c>). Every test runs the whole session over stand-in connections.
/// </summary>
[TestClass]
public sealed class FitnessStd626ActiveDataHandshakeTests
{
    private const string LoggedIn =
        "220 ready\r\n331 Password required\r\n230 Logged in\r\n200 PBSZ=0\r\n200 Protection level set to P\r\n257 \"/\" is current directory\r\n";

    private const string NotAvailable = "Data conn was not available immediately";

    private const string Ready = "Ready to accept data connection from server";

    private const string Accepted = "Connection accepted from server";

    private const string Second = "Established 2nd connection to h (127.0.0.1 port 37685) from 127.0.0.1 port 39725 ";

    private const string HandshakeLine = "TLS handshake";

    private static readonly IPEndPoint Listening = new(IPAddress.Loopback, 39725);

    private readonly SteppingTimeProvider clock = new();

    private readonly RecordingTransferEvents events = new();

    private readonly ScriptedConnection plaintext = new() { RemoteEndPoint = new IPEndPoint(IPAddress.Loopback, 37685) };

    [TestMethod]
    public async Task ExecuteAsync_DownloadWhoseServerConnectsAfterThe150_WritesTheHandshakeBetweenTheAcceptAndEstablishedLines()
    {
        var output = new MemoryStream();
        var tls = Handshake(ConnectResult.Connected(ScriptedConnection.FromReplies("hello")));

        TransferResult result = await RunAsync(
            "200 EPRT ok\r\n200 Type set\r\n213 5\r\n150 go\r\n226 done\r\n", tls, new LatePendingConnection(ConnectResult.Connected(plaintext)), output: output);

        Assert.IsTrue(result.IsSuccess, result.ErrorMessage);
        Assert.AreEqual("hello", Encoding.Latin1.GetString(output.ToArray()));
        Assert.AreSame(plaintext, tls.Handshakes.Single().Plaintext);
        CollectionAssert.AreEqual(new[] { NotAvailable, Ready, Accepted, HandshakeLine, Second }, DataLines());
    }

    [TestMethod]
    public async Task ExecuteAsync_ListingWhoseServerConnectsAfterThe150_Succeeds()
    {
        var output = new MemoryStream();

        TransferResult result = await RunAsync(
            "200 EPRT ok\r\n200 Type set\r\n150 go\r\n226 done\r\n",
            Handshake(ConnectResult.Connected(ScriptedConnection.FromReplies("a.txt\r\n"))),
            new LatePendingConnection(ConnectResult.Connected(plaintext)),
            url: "ftps://h/",
            output: output);

        Assert.IsTrue(result.IsSuccess, result.ErrorMessage);
        Assert.AreEqual("a.txt\r\n", Encoding.Latin1.GetString(output.ToArray()));
    }

    [TestMethod]
    public async Task ExecuteAsync_UploadWhoseServerConnectsAfterThe150_WritesTheFileOverTls()
    {
        var secured = new ScriptedConnection();

        TransferResult result = await RunAsync(
            "200 EPRT ok\r\n200 Type set\r\n150 go\r\n226 done\r\n",
            Handshake(ConnectResult.Connected(secured)),
            new LatePendingConnection(ConnectResult.Connected(plaintext)),
            upload: new MemoryStream("hello"u8.ToArray()));

        Assert.IsTrue(result.IsSuccess, result.ErrorMessage);
        Assert.AreEqual("hello", Encoding.Latin1.GetString(secured.Sent));
        Assert.IsEmpty(plaintext.Sent);
    }

    [TestMethod]
    public async Task ExecuteAsync_EprtRefusedAndServerConnectsAfterThe150_SucceedsWithPort()
    {
        TransferResult result = await RunAsync(
            "500 no\r\n200 PORT ok\r\n200 Type set\r\n213 5\r\n150 go\r\n226 done\r\n",
            Handshake(ConnectResult.Connected(ScriptedConnection.FromReplies("hello"))),
            new LatePendingConnection(ConnectResult.Connected(plaintext)));

        Assert.IsTrue(result.IsSuccess, result.ErrorMessage);
        CollectionAssert.Contains(events.Info, Second);
    }

    [TestMethod]
    public async Task ExecuteAsync_DataHandshakeRefused_EndsWithItsExitCodeAndNoEstablishedLine()
    {
        TransferResult result = await RunAsync(
            "200 EPRT ok\r\n200 Type set\r\n213 5\r\n150 go\r\n",
            Handshake(ConnectResult.Failed(CurlExitCode.PeerFailedVerification, "refused certificate")),
            new LatePendingConnection(ConnectResult.Connected(plaintext)));

        Assert.AreEqual(CurlExitCode.PeerFailedVerification, result.ExitCode);
        Assert.AreEqual("refused certificate", result.ErrorMessage);
        Assert.AreEqual("shutting down connection #0", events.Info[^1]);
        CollectionAssert.AreEqual(new[] { NotAvailable, Ready, Accepted, HandshakeLine }, DataLines());
    }

    [TestMethod]
    public async Task ExecuteAsync_HandshakeDoneBeforeThe150_WritesTheEstablishedLineBeforeGettingFile()
    {
        TransferResult result = await RunAsync(
            "200 EPRT ok\r\n200 Type set\r\n213 5\r\n150 go\r\n226 done\r\n",
            Handshake(ConnectResult.Connected(ScriptedConnection.FromReplies("hello"))),
            new ScriptedPendingConnection(Listening, ConnectResult.Connected(plaintext)));

        Assert.IsTrue(result.IsSuccess, result.ErrorMessage);
        CollectionAssert.AreEqual(new[] { Ready, Accepted, HandshakeLine, Second }, DataLines());
        Assert.IsLessThan(events.Info.IndexOf("Getting file with size: 5"), events.Info.IndexOf(Second));
    }

    [TestMethod]
    [DataRow(true, null, DisplayName = "-m")]
    [DataRow(false, null, DisplayName = "--connect-timeout")]
    [DataRow(true, "upload", DisplayName = "-m, upload")]
    public async Task ExecuteAsync_DataHandshakeStallsPastTheLimit_IsAnOperationTimeoutThatClosesTheConnection(bool isMaxTime, string? upload)
    {
        var tls = new StallingTlsProvider();
        string replies = "200 EPRT ok\r\n200 Type set\r\n" + (upload is null ? "213 5\r\n" : string.Empty) + "150 go\r\n";
        Task<TransferResult> run = RunAsync(
            replies,
            tls,
            new LatePendingConnection(ConnectResult.Connected(plaintext)),
            upload: upload is null ? null : new MemoryStream([1]),
            maxTime: isMaxTime ? TimeSpan.FromSeconds(3) : null,
            connectTimeout: isMaxTime ? null : TimeSpan.FromSeconds(3));
        await tls.Started;

        clock.Advance(TimeSpan.FromSeconds(3));
        TransferResult result = await run;

        string message = "Operation timed out after 3000 milliseconds with 0 " + (upload is null ? "out of 5 " : string.Empty) + "bytes received";
        Assert.AreEqual(CurlExitCode.OperationTimedOut, result.ExitCode);
        Assert.AreEqual(message, result.ErrorMessage);
        CollectionAssert.AreEqual(new[] { message, "closing connection #0" }, events.Info[^2..]);
    }

    [TestMethod]
    public async Task ExecuteAsync_HandshakeStillRunningWhenThe150Comes_SaysTheDataConnectionIsNotAvailable()
    {
        var tls = new StallingTlsProvider();
        Task<TransferResult> run = RunAsync(
            "200 EPRT ok\r\n200 Type set\r\n213 5\r\n150 go\r\n",
            tls,
            new ScriptedPendingConnection(Listening, ConnectResult.Connected(plaintext)),
            maxTime: TimeSpan.FromSeconds(3));
        await tls.Started;

        clock.Advance(TimeSpan.FromSeconds(3));
        await run;

        CollectionAssert.AreEqual(new[] { Ready, Accepted, NotAvailable }, DataLines());
    }

    private QueuedTlsProvider Handshake(ConnectResult result) => new(result) { BeforeEachHandshake = () => events.ReportInfo(HandshakeLine) };

    private string[] DataLines() =>
        [.. events.Info.Where(line => line is NotAvailable or Ready or Accepted or HandshakeLine || line.StartsWith("Established 2nd", StringComparison.Ordinal))];

    private Task<TransferResult> RunAsync(
        string replies,
        ITlsProvider tls,
        IPendingConnection pending,
        string url = "ftps://h/a.txt",
        Stream? output = null,
        Stream? upload = null,
        TimeSpan? maxTime = null,
        TimeSpan? connectTimeout = null)
    {
        ScriptedConnection control = new(Encoding.Latin1.GetBytes(LoggedIn + replies)) { LocalEndPoint = new IPEndPoint(IPAddress.Loopback, 55129) };
        var context = new TransferContext
        {
            Url = CurlUrl.Parse(url),
            Output = output ?? new MemoryStream(),
            Upload = upload,
            Events = events,
            FtpPort = "-",
            MaxTime = maxTime,
            ConnectTimeout = connectTimeout,
            // The clock stands still but where a test moves it.
            TimeProvider = clock,
        };
        ListenResult[] listening = [ListenResult.Listening(pending), ListenResult.Listening(pending)];
        return new FtpProtocolHandler(new QueuedConnector(ConnectResult.Connected(control)), new QueuedListener(listening), tls).ExecuteAsync(context).AsTask();
    }

    /// <summary>A pending connection whose server connects only once the transfer command is answered: the accept made before that is cancelled.</summary>
    private sealed class LatePendingConnection(ConnectResult accepted) : IPendingConnection
    {
        private bool replied;

        public EndPoint LocalEndPoint => Listening;

        public bool HasConnectionWaiting => false;

        public async ValueTask<ConnectResult> AcceptAsync(CancellationToken cancellationToken)
        {
            if (!replied)
            {
                replied = true;
                await Task.Delay(Timeout.Infinite, cancellationToken);
            }

            return accepted;
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
