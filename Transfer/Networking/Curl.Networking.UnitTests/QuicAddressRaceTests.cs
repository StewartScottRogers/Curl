using System.Net;

using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// Pins <see cref="QuicAddressRace" />: curl 8.24.0 dials the next address beside a silent one after
/// <c>--happy-eyeballs-timeout-ms</c>, at once when nothing is left running, keeps the first to
/// connect and closes the rest (measured, BL-7298).
/// </summary>
[TestClass]
public sealed class QuicAddressRaceTests
{
    private readonly ManualTimeProvider _time = new();
    private readonly List<TaskCompletionSource<MultiplexedConnectResult>> _attempts = [];
    private readonly List<CancellationToken> _tokens = [];

    // Released as each attempt is made, after it is in the lists, so a test on another thread reads them whole.
    private readonly SemaphoreSlim _dialled = new(0);

    [TestMethod]
    public async Task RunAsync_SilentFirstAddress_StartsTheNextAfterTheDelayAndNotBefore()
    {
        var running = Race(2, 1000).RunAsync(CancellationToken.None).AsTask();

        _time.Advance(999);
        Assert.HasCount(1, _attempts);
        _time.Advance(1);
        await DialledAsync(2);
        var winner = new ClosableConnection();
        _attempts[1].SetResult(Connected(winner));
        var result = await running;

        Assert.AreSame(winner, result.Connection);
        Assert.IsTrue(_tokens[0].IsCancellationRequested);
        Assert.IsFalse(winner.IsDisposed);
    }

    [TestMethod]
    public async Task RunAsync_FirstAddressWinsAfterTheSecondStarted_ClosesALaterConnection()
    {
        var running = Race(2, 200).RunAsync(CancellationToken.None).AsTask();
        _time.Advance(200);
        await DialledAsync(2);
        var winner = new ClosableConnection();
        var late = new ClosableConnection();

        _tokens[1].Register(() => _attempts[1].TrySetResult(Connected(late)));
        _attempts[0].SetResult(Connected(winner));
        var result = await running;

        Assert.AreSame(winner, result.Connection);
        Assert.IsTrue(late.IsDisposed);
    }

    [TestMethod]
    public async Task RunAsync_FailureWithNothingElseRunning_StartsTheNextAtOnce_AndTheLastFailureIsTheResult()
    {
        var running = Race(2, 200).RunAsync(CancellationToken.None).AsTask();

        _attempts[0].SetResult(Failed(CurlExitCode.CouldntConnect));
        await DialledAsync(2);
        _attempts[1].SetResult(Failed(CurlExitCode.PeerFailedVerification));
        var result = await running;

        Assert.AreEqual(CurlExitCode.PeerFailedVerification, result.ExitCode);
    }

    [TestMethod]
    public async Task RunAsync_AFailureWhileAnotherRuns_WaitsForTheOther()
    {
        var running = Race(2, 200).RunAsync(CancellationToken.None).AsTask();
        _time.Advance(200);
        await DialledAsync(2);

        // The first started fails first: the race may not be waiting yet, and then looks at ended attempts in the
        // order they started, so only this order gives the same last failure however the threads run (BL-7390).
        _attempts[0].SetResult(Failed(CurlExitCode.SslPinnedPubKeyNotMatch));
        Assert.IsFalse(running.IsCompleted);
        _attempts[1].SetResult(Failed(CurlExitCode.SendError));
        var result = await running;

        Assert.AreEqual(CurlExitCode.SendError, result.ExitCode);
    }

    [TestMethod]
    public async Task RunAsync_ATimeout_EndsTheRaceAndCancelsTheRest()
    {
        var running = Race(3, 200).RunAsync(CancellationToken.None).AsTask();
        _time.Advance(200);
        await DialledAsync(2);

        _attempts[1].SetResult(Failed(CurlExitCode.OperationTimedOut));
        var result = await running;

        Assert.AreEqual(CurlExitCode.OperationTimedOut, result.ExitCode);
        Assert.HasCount(2, _attempts);
    }

    [TestMethod]
    public async Task RunAsync_Cancelled_Throws()
    {
        using var cancellation = new CancellationTokenSource();
        var running = Race(2, 200).RunAsync(cancellation.Token).AsTask();

        await cancellation.CancelAsync();

        await Assert.ThrowsAsync<OperationCanceledException>(() => running);
        Assert.HasCount(1, _attempts);
    }

    private static MultiplexedConnectResult Connected(IMultiplexedConnection connection) =>
        MultiplexedConnectResult.Connected(connection, new ConnectTimings(0, 0, 0, 0), []);

    private static MultiplexedConnectResult Failed(CurlExitCode exitCode) => MultiplexedConnectResult.Failed(exitCode, "failed");

    private async Task DialledAsync(int attempts)
    {
        for (var attempt = 0; attempt < attempts; attempt++)
        {
            await _dialled.WaitAsync();
        }
    }

    // An attempt's result comes from the test, through the source added for it; a cancelled one ends cancelled, as a dial does.
    private QuicAddressRace Race(int addressCount, int delayMilliseconds) =>
        new(addressCount, TimeSpan.FromMilliseconds(delayMilliseconds), _time, (_, token) =>
        {
            var attempt = new TaskCompletionSource<MultiplexedConnectResult>();
            token.Register(() => attempt.TrySetCanceled(token));
            _tokens.Add(token);
            _attempts.Add(attempt);
            _dialled.Release();
            return new ValueTask<MultiplexedConnectResult>(attempt.Task);
        });

    /// <summary>A QUIC connection that only records that it was closed.</summary>
    private sealed class ClosableConnection : IMultiplexedConnection
    {
        public bool IsDisposed { get; private set; }

        public EndPoint? RemoteEndPoint => null;

        public EndPoint? LocalEndPoint => null;

        public string ApplicationProtocol => "h3";

        public ValueTask<IMultiplexedStream> OpenBidirectionalStreamAsync(CancellationToken cancellationToken) => throw new NotSupportedException();

        public ValueTask<IMultiplexedStream> OpenUnidirectionalStreamAsync(CancellationToken cancellationToken) => throw new NotSupportedException();

        public ValueTask<IMultiplexedStream> AcceptUnidirectionalStreamAsync(CancellationToken cancellationToken) => throw new NotSupportedException();

        public ValueTask CloseAsync(long applicationErrorCode, CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask DisposeAsync()
        {
            IsDisposed = true;
            return ValueTask.CompletedTask;
        }
    }
}
