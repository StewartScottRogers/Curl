using System.Net;
using System.Text;
using Curl.Original.Protocol.Ssh.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Ssh;

/// <summary>
/// Pins STD-269 (BL-6229): a transfer that fails before its first byte reports curl 8.23.0's
/// libssh2 <c>-w</c> times - pretransfer and starttransfer at the moment it failed, so they
/// equal the total - and a refused login still has appconnect at the connect, as curl sets
/// it when the connection is up and a successful login moves it on. Measured against
/// OpenSSH on 127.0.0.1 with the reference curl 8.23.0.
/// </summary>
[TestClass]
public sealed class SshTransferTimingFailureTests
{
    private const string User = "tester";

    private const string Password = "secret";

    [TestMethod]
    [DataRow("sftp", DisplayName = "sftp")]
    [DataRow("scp", DisplayName = "scp")]
    public async Task ExecuteAsync_MissingFile_ReportsPretransferAndStarttransferAtTheTotal(string scheme)
    {
        TransferResult result = await RunAsync(new InMemorySshServer(User, Password), Password, $"{scheme}://files.example/data/missing.txt");

        Assert.IsFalse(result.IsSuccess);
        TransferTimings timings = result.Report!.Timings!;
        Assert.AreEqual(timings.Completed, timings.RequestReady);
        Assert.AreEqual(timings.Completed, timings.FirstByteReceived);
    }

    [TestMethod]
    public async Task ExecuteAsync_RefusedLogin_ReportsAppConnectAtTheConnectAndPretransferAtTheTotal()
    {
        TransferResult result = await RunAsync(new InMemorySshServer(User, Password), "wrong", "sftp://files.example/data/hello.txt");

        Assert.AreEqual(CurlExitCode.LoginDenied, result.ExitCode);
        TransferTimings timings = result.Report!.Timings!;
        Assert.AreEqual(timings.Connect!.Connected, timings.Connect.TlsHandshakeCompleted);
        Assert.IsNotNull(timings.Connect.TlsHandshakeCompleted);
        Assert.AreEqual(timings.Completed, timings.RequestReady);
        Assert.AreEqual(timings.Completed, timings.FirstByteReceived);
    }

    [TestMethod]
    public async Task ExecuteAsync_ConnectRefused_ReportsPretransferAndStarttransferAtTheTotal()
    {
        InMemorySshServer server = new(User, Password);

        TransferResult result = await RunAsync(server, new RefusingConnector(), Password, "sftp://files.example/data/hello.txt");

        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode);
        TransferTimings timings = result.Report!.Timings!;
        Assert.IsNull(timings.Connect!.TlsHandshakeCompleted);
        Assert.AreEqual(timings.Completed, timings.RequestReady);
        Assert.AreEqual(timings.Completed, timings.FirstByteReceived);
    }

    private static Task<TransferResult> RunAsync(InMemorySshServer server, string password, string url)
    {
        TickingClock clock = new();
        return RunAsync(server, new TimedConnector(server, clock), password, url, clock);
    }

    private static Task<TransferResult> RunAsync(InMemorySshServer server, IConnector connector, string password, string url) =>
        RunAsync(server, connector, password, url, new TickingClock());

    private static async Task<TransferResult> RunAsync(InMemorySshServer server, IConnector connector, string password, string url, TimeProvider clock)
    {
        SshProtocolHandler handler = new(
            connector,
            new InMemoryKeyFileSystem(new Dictionary<string, string>()),
            SshAlgorithmPreferences.OpenSslReference,
            Encoding.UTF8,
            new SystemSshRandomSource(),
            new SystemSshEphemeralKeySource(),
            Environment.GetEnvironmentVariable,
            new UnreachableSshAgent());
        TransferResult result = await handler.ExecuteAsync(new TransferContext
        {
            Url = CurlUrl.Parse(url),
            Output = new MemoryStream(),
            Credentials = new NetworkCredential(User, password),
            TimeProvider = clock,
        });
        await server.WhenSessionsEndAsync();
        return result;
    }

    // A clock one millisecond further on at every reading.
    private sealed class TickingClock : TimeProvider
    {
        private long now;

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override long GetTimestamp() => Interlocked.Add(ref now, TimeSpan.TicksPerMillisecond);
    }

    // The server's connection, with the name lookup and connect times a socket connector records.
    private sealed class TimedConnector(InMemorySshServer server, TimeProvider clock) : IConnector
    {
        public async ValueTask<ConnectResult> ConnectAsync(ConnectTarget target, CancellationToken cancellationToken)
        {
            long started = clock.GetTimestamp();
            long resolved = clock.GetTimestamp();
            ConnectResult connected = await server.ConnectAsync(target, cancellationToken);
            return ConnectResult.Connected(connected.Connection!, new ConnectTimings(started, resolved, clock.GetTimestamp(), null));
        }
    }

    // A connector whose every connect is refused, with no times recorded.
    private sealed class RefusingConnector : IConnector
    {
        public ValueTask<ConnectResult> ConnectAsync(ConnectTarget target, CancellationToken cancellationToken) =>
            ValueTask.FromResult(ConnectResult.Refused("Failed to connect", null));
    }
}
