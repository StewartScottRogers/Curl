using Curl.Api.Codes;
using Curl.Api.Options;
using Curl.Api.Options.Behaviour;
using Curl.Api.Options.Network;
using Curl.Console;
using Curl.Core;
using Curl.Protocol.Abstractions;

namespace Curl.Engine;

/// <summary>
/// Pins that <c>-Y</c>/<c>-y</c> checks no speed before the handler reports the transfer started (BL-7220,
/// ADR-1947): curl 8.24.0 under <c>-Y 100 -y 2</c> waits on a proxy that never answers a SOCKS or <c>CONNECT</c>
/// handshake until the proxy closes, after 9 seconds, and ends two seconds after a tunnel opened at 5 seconds.
/// The handler stands in for the connector's handshake, on a clock the test steps.
/// </summary>
[TestClass]
public sealed class LowSpeedBeforeTransferStartTests
{
    [TestMethod]
    [DataRow("http://h/x", "http", DisplayName = "http through a SOCKS or CONNECT proxy")]
    [DataRow("HTTPS://h/x", "https", DisplayName = "scheme in upper case")]
    [DataRow("h/x", "http", DisplayName = "no scheme")]
    public async Task PerformAsync_HandshakeLongerThanTheSpeedTime_EndsWithTheHandshakesFailure(string url, string scheme)
    {
        SteppingTimeProvider clock = new();
        ConnectingHandler handler = new(scheme);
        await using ManagedEasyTransfer easy = EasyOver(clock, handler, url);

        Task<CurlCode> perform = easy.PerformAsync(CancellationToken.None).AsTask();
        await handler.Connecting;
        Advance(clock, 9);
        handler.FailConnect();
        CurlCode code = await perform;

        Assert.AreEqual(CurlCode.RecvError, code);
    }

    [TestMethod]
    public async Task PerformAsync_SilenceAfterTheHandshake_EndsWithExit28TheSpeedTimeAfterIt()
    {
        SteppingTimeProvider clock = new();
        ConnectingHandler handler = new("http");
        await using ManagedEasyTransfer easy = EasyOver(clock, handler, "http://h/x");

        Task<CurlCode> perform = easy.PerformAsync(CancellationToken.None).AsTask();
        await handler.Connecting;
        Advance(clock, 5);
        clock.Advance(TimeSpan.FromMilliseconds(500));
        handler.Connect();
        await Task.WhenAny(handler.Started, perform);
        Advance(clock, 1);
        bool endedAfterOneSecond = perform.IsCompleted;
        Advance(clock, 1);
        // The real-time limit only stops a broken build from hanging the run.
        CurlCode code = await perform.WaitAsync(TimeSpan.FromSeconds(30));

        Assert.IsFalse(endedAfterOneSecond);
        Assert.AreEqual(CurlCode.OperationTimedOut, code);
    }

    [TestMethod]
    public async Task PerformAsync_SchemeWhoseHandlerReportsNoStart_IsCheckedFromTheAttemptsStart()
    {
        SteppingTimeProvider clock = new();
        ConnectingHandler handler = new("tftp");
        await using ManagedEasyTransfer easy = EasyOver(clock, handler, "tftp://h/x");

        Task<CurlCode> perform = easy.PerformAsync(CancellationToken.None).AsTask();
        await handler.Connecting;
        Advance(clock, 2);
        CurlCode code = await perform;

        Assert.AreEqual(CurlCode.OperationTimedOut, code);
    }

    [TestMethod]
    public void HoldSpeedCheckUntilTransferStarts_NoUrl_HoldsTheCheck()
    {
        SteppingTimeProvider clock = new();
        using LowSpeedWatchdog? watchdog = LowSpeedWatchdog.StartFromCommandLine(100, 2, clock);

        TransferPerformer.HoldSpeedCheckUntilTransferStarts(watchdog, url: null);
        Advance(clock, 3);

        Assert.IsFalse(watchdog!.Token.IsCancellationRequested);
    }

    private static void Advance(SteppingTimeProvider clock, int seconds)
    {
        for (int second = 0; second < seconds; second++)
        {
            clock.Advance(TimeSpan.FromSeconds(1));
        }
    }

    private static ManagedEasyTransfer EasyOver(SteppingTimeProvider clock, ConnectingHandler handler, string url)
    {
        ManagedEasyTransfer easy = (ManagedEasyTransfer)new ManagedCurlEngine(clock, (_, _, _) => new ProtocolDispatcher([handler])).CreateEasy();
        easy.Options = new EasyOptions
        {
            Network = new EasyNetworkOptions { Url = url },
            Behaviour = new EasyBehaviourOptions { NoProgress = true },
            Transfer = new EasyTransferOptions { LowSpeedLimit = 100, LowSpeedTime = TimeSpan.FromSeconds(2) },
        };
        return easy;
    }

    // Waits as a connect does until the test says how it ends; once connected, reports the start and stays silent.
    private sealed class ConnectingHandler(string scheme) : IProtocolHandler
    {
        private readonly TaskCompletionSource connecting = new(TaskCreationOptions.RunContinuationsAsynchronously);

        private readonly TaskCompletionSource<bool> outcome = new(TaskCreationOptions.RunContinuationsAsynchronously);

        private readonly TaskCompletionSource started = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task Connecting => connecting.Task;

        public Task Started => started.Task;

        public IReadOnlyCollection<string> SupportedSchemes { get; } = [scheme];

        public void Connect() => outcome.TrySetResult(true);

        public void FailConnect() => outcome.TrySetResult(false);

        public async ValueTask<TransferResult> ExecuteAsync(ITransferContext context)
        {
            connecting.TrySetResult();
            if (!await outcome.Task.WaitAsync(context.CancellationToken))
            {
                return TransferResult.Failure(CurlExitCode.RecvError, "Proxy CONNECT aborted", 0);
            }

            context.Progress.ReportTransferStarted();
            started.TrySetResult();
            await Task.Delay(Timeout.Infinite, context.CancellationToken);
            return TransferResult.Success(0);
        }
    }
}
