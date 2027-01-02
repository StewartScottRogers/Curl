using Curl.Extended.Protocol.Coap.Client;
using Curl.Extended.Protocol.Coap.Dtls.Handshake;
using Curl.Extended.Protocol.Coap.Dtls.TestServer;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Coap.Secure;

/// <summary>Pins that a <c>coaps://</c> lookup or handshake that gets no answer ends at <c>--connect-timeout</c> (EXT-350, ADR-2055).</summary>
[TestClass]
public sealed class CoapsConnectTimeoutTests
{
    [TestMethod]
    [DataRow(2, 2)]
    [DataRow(0, 300)]
    [DataRow(null, 300)]
    public async Task ExecuteAsync_ASilentServer_EndsWithExit28AtTheConnectTimeoutOrAfterCurlsDefault(int? givenSeconds, int expectedSeconds)
    {
        using DtlsTestServer server = new(DtlsTestServerKeyKind.Ecdsa);
        DtlsTestServerChannel silent = new(server) { RewriteServerDatagram = _ => null };
        var connector = new ScriptedDatagramConnector(DatagramOpenResult.Opened(silent));

        TransferResult result = await ExecuteAsync(connector, givenSeconds, expectedSeconds, CancellationToken.None);

        Assert.AreEqual(CurlExitCode.OperationTimedOut, result.ExitCode);
        Assert.AreEqual($"Connection timed out after {expectedSeconds * 1000} milliseconds", result.ErrorMessage);
    }

    [TestMethod]
    public async Task ExecuteAsync_ALookupThatGetsNoAnswer_EndsWithExit28AtTheConnectTimeout()
    {
        TransferResult result = await ExecuteAsync(new UnansweredDatagramConnector(), 2, 2, CancellationToken.None);

        Assert.AreEqual(CurlExitCode.OperationTimedOut, result.ExitCode);
    }

    [TestMethod]
    public async Task ExecuteAsync_TheTransferIsCancelled_LeavesTheFailureToItsCanceller()
    {
        using CancellationTokenSource cancelled = new();
        await cancelled.CancelAsync();

        await Assert.ThrowsAsync<OperationCanceledException>(async () => await ExecuteAsync(new UnansweredDatagramConnector(), 2, 2, cancelled.Token));
    }

    private static async Task<TransferResult> ExecuteAsync(IDatagramConnector connector, int? givenSeconds, int firingSeconds, CancellationToken cancellationToken)
    {
        var handler = new CoapProtocolHandler(connector, length => new byte[length], new TrustSettingTlsProvider(insecure: true));
        return await handler.ExecuteAsync(new TransferContext
        {
            Url = CurlUrl.Parse("coaps://h/a"),
            Output = new MemoryStream(),
            ConnectTimeout = givenSeconds is { } seconds ? TimeSpan.FromSeconds(seconds) : null,
            TimeProvider = new OneTimerTimeProvider(TimeSpan.FromSeconds(firingSeconds)),
            CancellationToken = cancellationToken,
        });
    }

    private sealed class UnansweredDatagramConnector : IDatagramConnector
    {
        public async ValueTask<DatagramOpenResult> OpenAsync(string host, int port, CancellationToken cancellationToken)
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            throw new InvalidOperationException("The delay ends only by cancellation.");
        }
    }

    /// <summary>A clock that jumps to <paramref name="due" /> as soon as a timer is set for exactly that long, and fires no other timer.</summary>
    private sealed class OneTimerTimeProvider(TimeSpan due) : TimeProvider
    {
        private readonly SilentTimeProvider silent = new();

        private long now;

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override long GetTimestamp() => Interlocked.Read(ref now);

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            if (dueTime == due)
            {
                ThreadPool.QueueUserWorkItem(_ =>
                {
                    Interlocked.Exchange(ref now, due.Ticks);
                    callback(state);
                });
            }

            return silent.CreateTimer(callback, state, dueTime, period);
        }
    }
}
