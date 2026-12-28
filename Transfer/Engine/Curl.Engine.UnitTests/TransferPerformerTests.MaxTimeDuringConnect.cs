using System.Net;
using Curl.Api.Options.Behaviour;
using Curl.Core;
using Curl.Networking;
using Curl.Original.Protocol.Gopher;
using Curl.Protocol.Abstractions;

namespace Curl.Engine;

/// <summary>
/// Pins BL-7548: two timers watch <c>-m</c> during a connect, the connector's own limit, counted from the connect's
/// start, and the attempt's <see cref="MaxTimeWatchdog" />, counted from the transfer's. Whichever ends the connect,
/// curl 8.24.0's two last <c>-v</c> lines are written once each. Gopher stands for every scheme that leaves its connect
/// to the connector.
/// </summary>
public sealed partial class TransferPerformerTests
{
    [TestMethod]
    [DataRow(0, 900, DisplayName = "the connector's own limit first")]
    [DataRow(0, 1000, DisplayName = "both at the same instant")]
    [DataRow(200, 1000, DisplayName = "the watchdog first, near the end of the connector's limit")]
    [DataRow(600, 1000, DisplayName = "the watchdog first, long before the connector's limit")]
    public async Task FollowWatchingSpeedAsync_MaxTimePassesDuringTheConnect_WritesTheTimedOutAndClosingLinesOnce(int millisecondsBeforeConnect, int connectLimitMilliseconds)
    {
        (TransferResult result, List<string> info) = await ConnectPastMaxTimeAsync(new LiteralResolver(), millisecondsBeforeConnect, connectLimitMilliseconds);

        Assert.AreEqual(CurlExitCode.OperationTimedOut, result.ExitCode);
        StringAssert.Matches(result.ErrorMessage, new("^Connection timed out after [0-9]+ milliseconds$"));
        string[] expected = ["  Trying 127.0.0.1:70...", result.ErrorMessage!, "closing connection #0"];
        CollectionAssert.AreEqual(expected, info);
    }

    [TestMethod]
    public async Task FollowWatchingSpeedAsync_MaxTimePassesDuringTheResolve_SaysResolvingTimedOut()
    {
        (TransferResult result, List<string> info) = await ConnectPastMaxTimeAsync(new StallingResolver(), 600, 1000);

        Assert.AreEqual("Resolving timed out after 1000 milliseconds", result.ErrorMessage);
        string[] expected = ["Resolving timed out after 1000 milliseconds", "closing connection #0"];
        CollectionAssert.AreEqual(expected, info);
    }

    private async Task<(TransferResult Result, List<string> Info)> ConnectPastMaxTimeAsync(IDnsResolver resolver, int millisecondsBeforeConnect, int connectLimitMilliseconds)
    {
        TransferPerformer performer = new(clock, EasyErrorText);
        EngineTransferState state = NewState();
        MaxTimeWatchdog watchdog = performer.StartMaxTimeWatchdog(state, new EasyTransferOptions { Timeout = TimeSpan.FromSeconds(1) }, NoDiagnosticLog.Instance)!;
        TcpConnector connector = new(resolver, new StallingDialer(), new PassThroughTlsProvider(), clock, connectTimeout: TimeSpan.FromMilliseconds(connectLimitMilliseconds)) { IsConnectLimitMaxTime = true };
        await using PoolingConnector pool = new(connector, clock);
        InfoRecordingEvents events = new();
        TransferContext context = new() { Url = CurlUrl.Parse("gopher://127.0.0.1/1x"), Output = Stream.Null, Events = events, TimeProvider = clock, CancellationToken = watchdog.Token };

        clock.Advance(TimeSpan.FromMilliseconds(millisecondsBeforeConnect));
        Task<TransferResult> attempt = TransferPerformer.FollowWatchingSpeedAsync(state, Follower(new GopherProtocolHandler(pool)), context, new RedirectPolicy());
        clock.Advance(TimeSpan.FromMilliseconds(1000 - millisecondsBeforeConnect));
        return (await attempt, events.Info);
    }

    private sealed class LiteralResolver : IDnsResolver
    {
        public ValueTask<IReadOnlyList<IPAddress>> ResolveAsync(string host, CancellationToken cancellationToken) =>
            ValueTask.FromResult<IReadOnlyList<IPAddress>>([IPAddress.Parse(host)]);
    }

    private sealed class StallingResolver : IDnsResolver
    {
        public async ValueTask<IReadOnlyList<IPAddress>> ResolveAsync(string host, CancellationToken cancellationToken)
        {
            await Task.Delay(Timeout.Infinite, cancellationToken);
            return [];
        }
    }

    private sealed class StallingDialer : ITcpDialer
    {
        public async ValueTask<DialedTcpConnection> DialAsync(IPEndPoint endPoint, CancellationToken cancellationToken)
        {
            await Task.Delay(Timeout.Infinite, cancellationToken);
            throw new InvalidOperationException("An infinite delay ended without being cancelled.");
        }

        public ValueTask<DialedTcpConnection> DialFromAsync(IPEndPoint endPoint, IPEndPoint localEndPoint, int localPortCount, CancellationToken cancellationToken) =>
            DialAsync(endPoint, cancellationToken);

        public ValueTask<IConnection> DialUnixSocketAsync(UnixSocketAddress address, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }
}
