using System.Net;
using System.Text;
using Curl.Extended.Protocol.Syslog.Client;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Syslog.UnitTests.Transport.Tls;

/// <summary><c>syslogs://</c> (RFC 5425) through the handler, over a TLS connection that records the order of what happens and answers as a collector would.</summary>
[TestClass]
public sealed class SyslogTlsTransportTests
{
    private const string Url = "syslogs://collector/?host=web1&time=2026-12-25T10:00:00Z";
    private const string One = "46 <13>1 2026-12-25T10:00:00Z web1 curl - - - one";
    private const string Two = "46 <13>1 2026-12-25T10:00:00Z web1 curl - - - two";

    private static TransferContext Context(string url = Url, ProxyEndpoint? proxy = null, TimeSpan? maxTime = null, TimeProvider? time = null) =>
        new()
        {
            Url = CurlUrl.Parse(url),
            Output = new MemoryStream(),
            Upload = new MemoryStream(Encoding.UTF8.GetBytes("one\n\ntwo\n")),
            SslLevel = TransportSecurityLevel.Required,
            Proxy = proxy,
            MaxTime = maxTime,
            TimeProvider = time ?? TimeProvider.System,
        };

    private static ValueTask<TransferResult> ExecuteAsync(FakeSyslogNetwork network, ITransferContext context, SecureConnection? connection = null)
    {
        network.SecureConnection = connection ?? new SecureConnection(network);
        return new SyslogProtocolHandler(new(network, network, null!, null!), () => "box").ExecuteAsync(context);
    }

    [TestMethod]
    [DataRow(null)]
    [DataRow("udp")]
    [DataRow("tcp")]
    public async Task ExecuteAsync_Syslogs_SendsOverTlsEndsSendingAndReadsUntilTheCollectorCloses(string? transport)
    {
        FakeSyslogNetwork network = new();
        ITransferContext context = Context();

        TransferResult result = await ExecuteAsync(network, transport is null ? context : new SyslogContext(context, transport));

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        CollectionAssert.AreEqual(
            new[] { "tcp collector:6514", $"write {One}", $"write {Two}", "close_notify", "read", "close" },
            network.Actions);
        Assert.IsTrue(network.Target!.UseTls, "the connector runs the handshake, inside --connect-timeout");
        Assert.IsNull(network.Target.PoolScheme, "no application protocol and no reuse");
    }

    [TestMethod]
    public async Task ExecuteAsync_PortInUrl_Wins()
    {
        FakeSyslogNetwork network = new();

        await ExecuteAsync(network, Context("syslogs://collector:10514/"));

        Assert.AreEqual("tcp collector:10514", network.Actions[0]);
    }

    [TestMethod]
    public async Task ExecuteAsync_ProxyThatCarriesNoDatagram_StillSendsThroughIt()
    {
        FakeSyslogNetwork network = new();
        ProxyEndpoint proxy = new(ProxyKind.Socks4, "proxy", 1080, null);

        TransferResult result = await ExecuteAsync(network, Context(proxy: proxy));

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        Assert.AreSame(proxy, network.ConnectProxy);
    }

    [TestMethod]
    public async Task ExecuteAsync_HandshakeRefused_EndsWithItsExitCodeAndSendsNothing()
    {
        FakeSyslogNetwork network = new() { ConnectFailure = ConnectResult.Failed(CurlExitCode.PeerFailedVerification, "untrusted") };

        TransferResult result = await ExecuteAsync(network, Context());

        Assert.AreEqual(TransferResult.Failure(CurlExitCode.PeerFailedVerification, "untrusted"), result);
        CollectionAssert.AreEqual(new[] { "tcp collector:6514" }, network.Actions);
    }

    [TestMethod]
    public async Task ExecuteAsync_CollectorSendsBytesAndCloses_Succeeds()
    {
        FakeSyslogNetwork network = new();

        TransferResult result = await ExecuteAsync(network, Context(), new(network) { Reads = [() => 3, () => 0] });

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        Assert.HasCount(2, network.Actions.Where(action => action == "read").ToArray());
    }

    [TestMethod]
    public async Task ExecuteAsync_CollectorClosesWithoutCloseNotify_Succeeds()
    {
        FakeSyslogNetwork network = new();
        SecureConnection connection = new(network) { Reads = [() => throw new MissingCloseNotifyException("eof") { IsEndWithoutCloseNotify = true }] };

        TransferResult result = await ExecuteAsync(network, Context(), connection);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
    }

    [TestMethod]
    [DataRow(null, 1000)]
    [DataRow(0, 1000)]
    [DataRow(60_000, 1000)]
    [DataRow(500, 250)]
    public async Task ExecuteAsync_CollectorStaysSilent_SucceedsAfterOneSecondOrHalfOfMaxTime(int? maxTimeMilliseconds, int waitMilliseconds)
    {
        FakeSyslogNetwork network = new();
        ImmediateTimeProvider time = new();
        TimeSpan? maxTime = maxTimeMilliseconds is { } milliseconds ? TimeSpan.FromMilliseconds(milliseconds) : null;

        TransferResult result = await ExecuteAsync(network, Context(maxTime: maxTime, time: time), new(network) { IsSilent = true });

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        CollectionAssert.Contains(time.Waits, TimeSpan.FromMilliseconds(waitMilliseconds));
    }

    [TestMethod]
    public async Task ExecuteAsync_CollectorKeepsSending_SucceedsWhenTheWaitPasses()
    {
        FakeSyslogNetwork network = new();
        SecureConnection connection = new(network) { KeepsSending = true };

        TransferResult result = await ExecuteAsync(network, Context(time: new ImmediateTimeProvider()), connection);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
    }

    [TestMethod]
    public async Task ExecuteAsync_CancelledWhileWaitingForTheCollector_IsNotTakenForSilence()
    {
        FakeSyslogNetwork network = new();
        using CancellationTokenSource cancel = new();
        SecureConnection connection = new(network) { IsSilent = true, OnRead = cancel.Cancel };
        TransferContext context = new()
        {
            Url = CurlUrl.Parse(Url),
            Output = new MemoryStream(),
            PostData = "one"u8.ToArray(),
            CancellationToken = cancel.Token,
        };

        await Assert.ThrowsAsync<OperationCanceledException>(() => ExecuteAsync(network, context, connection).AsTask());
    }

    [TestMethod]
    public async Task ExecuteAsync_CollectorsAlert_EndsWithItsExitCodeAndText()
    {
        FakeSyslogNetwork network = new();
        SecureConnection connection = new(network) { Reads = [() => throw new MissingCloseNotifyException("alert certificate required")] };

        TransferResult result = await ExecuteAsync(network, Context(), connection);

        Assert.AreEqual(TransferResult.Failure(CurlExitCode.RecvError, "alert certificate required"), result);
    }

    [TestMethod]
    public async Task ExecuteAsync_ReadFailsWithoutAnAlertsText_EndsWithExit56()
    {
        FakeSyslogNetwork network = new();
        SecureConnection connection = new(network) { Reads = [() => throw new IOException("decryption failed")] };

        TransferResult result = await ExecuteAsync(network, Context(), connection);

        Assert.AreEqual(CurlExitCode.RecvError, result.ExitCode, result.ErrorMessage);
    }

    [TestMethod]
    [DataRow("write")]
    [DataRow("close_notify")]
    public async Task ExecuteAsync_SendFailsWithAnAlertWaiting_EndsWithTheAlert(string failing)
    {
        FakeSyslogNetwork network = new();
        SecureConnection connection = new(network) { Failing = failing, Reads = [() => throw new MissingCloseNotifyException("alert unknown ca")] };

        TransferResult result = await ExecuteAsync(network, Context(), connection);

        Assert.AreEqual(TransferResult.Failure(CurlExitCode.RecvError, "alert unknown ca"), result);
    }

    [TestMethod]
    [DataRow("write")]
    [DataRow("close_notify")]
    public async Task ExecuteAsync_SendFailsWithNoAlert_EndsWithExit55(string failing)
    {
        FakeSyslogNetwork network = new();

        TransferResult result = await ExecuteAsync(network, Context(), new(network) { Failing = failing });

        Assert.AreEqual(CurlExitCode.SendError, result.ExitCode, result.ErrorMessage);
    }

    [TestMethod]
    public async Task ExecuteAsync_ConnectionRefused_EndsWithExit7()
    {
        FakeSyslogNetwork network = new() { ConnectFailure = ConnectResult.Refused("Failed to connect") };

        TransferResult result = await ExecuteAsync(network, Context());

        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode);
        CollectionAssert.AreEqual(new[] { "tcp collector:6514" }, network.Actions);
    }

    /// <summary>A clock whose timers fire as soon as they are set, recording how long each was to wait.</summary>
    private sealed class ImmediateTimeProvider : TimeProvider
    {
        public List<TimeSpan> Waits { get; } = [];

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            Waits.Add(dueTime);
            return System.CreateTimer(callback, state, TimeSpan.Zero, period);
        }
    }

    /// <summary>A TLS connection, whose shutting down of its sending side is where <c>close_notify</c> goes out.</summary>
    private sealed class SecureConnection(FakeSyslogNetwork network) : IConnection
    {
        private int reads;

        public bool IsSecure => true;

        public EndPoint? RemoteEndPoint => null;

        /// <summary>Gets what each read does in turn; a read past the last returns 0, the collector's close.</summary>
        public Func<int>[] Reads { get; init; } = [];

        public bool IsSilent { get; init; }

        public bool KeepsSending { get; init; }

        public Action OnRead { get; init; } = () => { };

        public string? Failing { get; init; }

        public async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken)
        {
            network.Actions.Add("read");
            OnRead();
            if (IsSilent)
            {
                await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            }

            return KeepsSending ? 1 : reads < Reads.Length ? Reads[reads++]() : 0;
        }

        public ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken)
        {
            FailWhen("write");
            network.Actions.Add($"write {Encoding.UTF8.GetString(buffer.Span)}");
            return ValueTask.CompletedTask;
        }

        public ValueTask FlushAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask ShutDownSendingAsync(CancellationToken cancellationToken)
        {
            FailWhen("close_notify");
            network.Actions.Add("close_notify");
            return ValueTask.CompletedTask;
        }

        public ValueTask DisposeAsync()
        {
            network.Actions.Add("close");
            return ValueTask.CompletedTask;
        }

        private void FailWhen(string step)
        {
            if (Failing == step)
            {
                throw new IOException("broken");
            }
        }
    }
}
