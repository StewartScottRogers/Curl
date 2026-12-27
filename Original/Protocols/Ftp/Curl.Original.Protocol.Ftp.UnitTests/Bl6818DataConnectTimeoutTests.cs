using System.Text;

using Curl.Original.Protocol.Ftp.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Ftp;

/// <summary>
/// Pins how an FTPS passive transfer ends when its data connection's TLS handshake stalls:
/// curl 8.24.0 holds the data connect, the wait for <c>150</c> and the handshake to
/// <c>--connect-timeout</c> counted from the start of that data connection, so exit 28 and
/// <c>connect timeout</c> (upstream test 1792, commit ae993d2404; BL-6818). The clock is a
/// <see cref="SteppingTimeProvider" />, so no second is real.
/// </summary>
[TestClass]
public sealed class Bl6818DataConnectTimeoutTests
{
    private const string LogInAndProtect =
        "331 Password required\r\n230 Logged in\r\n200 PBSZ=0\r\n200 Protection level set to P\r\n" +
        "257 \"/\" is current directory\r\n229 Entering Extended Passive Mode (|||64396|)\r\n200 Type set\r\n213 5\r\n";

    private readonly SteppingTimeProvider clock = new();

    [TestMethod]
    public async Task ExecuteAsync_DataHandshakeStallsAfterA1SecondWaitForThe150_EndsAtTheConnectTimeoutFromTheDataDial()
    {
        var tls = new StallingDataTlsProvider();
        Task<TransferResult> run = StartAsync(tls, TimeSpan.FromSeconds(2));
        await tls.DataHandshakeStarted;

        clock.Advance(TimeSpan.FromMilliseconds(999));
        Assert.IsFalse(run.IsCompleted);
        clock.Advance(TimeSpan.FromMilliseconds(1));

        TransferResult result = await run;
        Assert.AreEqual(CurlExitCode.OperationTimedOut, result.ExitCode);
        Assert.AreEqual("connect timeout", result.ErrorMessage);
    }

    [TestMethod]
    public async Task ExecuteAsync_HandshakeAnswersWithAFailureWhenTheLimitCancelsIt_StillEndsWithTheConnectTimeout()
    {
        var tls = new StallingDataTlsProvider { FailsWhenCancelled = true };
        Task<TransferResult> run = StartAsync(tls, TimeSpan.FromSeconds(2));
        await tls.DataHandshakeStarted;

        clock.Advance(TimeSpan.FromSeconds(1));

        TransferResult result = await run;
        Assert.AreEqual(CurlExitCode.OperationTimedOut, result.ExitCode);
        Assert.AreEqual("connect timeout", result.ErrorMessage);
    }

    [TestMethod]
    public async Task ExecuteAsync_TransferCancelledWhileTheDataHandshakeStalls_IsNotReportedAsAConnectTimeout()
    {
        var tls = new StallingDataTlsProvider();
        using var cancellation = new CancellationTokenSource();
        Task<TransferResult> run = StartAsync(tls, TimeSpan.FromSeconds(2), cancellation.Token);
        await tls.DataHandshakeStarted;

        await cancellation.CancelAsync();

        await Assert.ThrowsAsync<OperationCanceledException>(async () => await run);
    }

    [TestMethod]
    public async Task ExecuteAsync_DataHandshakeRefusedInsideTheLimit_KeepsItsOwnExitCode()
    {
        var tls = new StallingDataTlsProvider { RefusesAtOnce = true };

        TransferResult result = await StartAsync(tls, TimeSpan.FromSeconds(2));

        Assert.AreEqual(CurlExitCode.SslConnectError, result.ExitCode);
        Assert.AreEqual("refused", result.ErrorMessage);
    }

    [TestMethod]
    public async Task ExecuteAsync_DataHandshakeThatCompletesInsideTheLimit_DownloadsTheFile()
    {
        var tls = new StallingDataTlsProvider { SecuredData = ScriptedConnection.FromReplies("hello") };

        TransferResult result = await StartAsync(tls, TimeSpan.FromSeconds(2));

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
    }

    private Task<TransferResult> StartAsync(StallingDataTlsProvider tls, TimeSpan connectTimeout, CancellationToken cancellationToken = default)
    {
        var plaintextControl = ScriptedConnection.FromReplies("220 ready\r\n234 Proceed\r\n");
        int reads = 0;
        var securedControl = new ScriptedConnection(
            Encoding.Latin1.GetBytes(LogInAndProtect),
            Encoding.Latin1.GetBytes("150 Opening BINARY mode data connection\r\n"),
            Encoding.Latin1.GetBytes("226 Transfer complete\r\n"))
        {
            // The 150 comes a second after the data connect began.
            OnRead = () =>
            {
                if (++reads == 2)
                {
                    clock.Advance(TimeSpan.FromSeconds(1));
                }
            },
        };
        tls.SecuredControl = securedControl;
        var context = new TransferContext
        {
            Url = CurlUrl.Parse("ftp://127.0.0.1/a.txt"),
            Output = new MemoryStream(),
            SslLevel = TransportSecurityLevel.Required,
            ConnectTimeout = connectTimeout,
            TimeProvider = clock,
            CancellationToken = cancellationToken,
        };
        var handler = new FtpProtocolHandler(new QueuedConnector(ConnectResult.Connected(plaintextControl), ConnectResult.Connected(new ScriptedConnection())), new QueuedListener(), tls);
        return handler.ExecuteAsync(context).AsTask();
    }

    /// <summary>
    /// A TLS provider that secures the control connection at once and leaves the data
    /// connection's handshake waiting for its token, or answers it as asked.
    /// </summary>
    private sealed class StallingDataTlsProvider : ITlsProvider
    {
        private readonly TaskCompletionSource dataHandshakeStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);

        private int handshakes;

        public IConnection SecuredControl { get; set; } = null!;

        public IConnection? SecuredData { get; init; }

        public bool FailsWhenCancelled { get; init; }

        public bool RefusesAtOnce { get; init; }

        public Task DataHandshakeStarted => dataHandshakeStarted.Task;

        public ValueTask<ConnectResult> AuthenticateAsClientAsync(IConnection plaintext, string targetHost, CancellationToken cancellationToken) =>
            AnswerAsync(cancellationToken);

        public ValueTask<ConnectResult> AuthenticateAsClientAsync(IConnection plaintext, string targetHost, ITransferEvents events, CancellationToken cancellationToken) =>
            AnswerAsync(cancellationToken);

        public ValueTask<ConnectResult> AuthenticateAsClientResumingSessionOfAsync(IConnection plaintext, IConnection sessionSource, string targetHost, ITransferEvents events, CancellationToken cancellationToken) =>
            AnswerAsync(cancellationToken);

        private async ValueTask<ConnectResult> AnswerAsync(CancellationToken cancellationToken)
        {
            if (Interlocked.Increment(ref handshakes) == 1)
            {
                return ConnectResult.Connected(SecuredControl);
            }

            if (SecuredData is not null)
            {
                return ConnectResult.Connected(SecuredData);
            }

            if (RefusesAtOnce)
            {
                return ConnectResult.Failed(CurlExitCode.SslConnectError, "refused");
            }

            dataHandshakeStarted.TrySetResult();
            try
            {
                await Task.Delay(Timeout.Infinite, cancellationToken);
            }
            catch (OperationCanceledException) when (FailsWhenCancelled)
            {
                return ConnectResult.Failed(CurlExitCode.SslConnectError, "cancelled");
            }

            throw new InvalidOperationException("An infinite delay ended without being cancelled.");
        }
    }
}
