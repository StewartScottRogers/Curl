using Curl.Api.Codes;
using Curl.Api.Options;
using Curl.Api.Options.Behaviour;
using Curl.Api.Options.Network;
using Curl.Console;
using Curl.Core;
using Curl.Protocol.Abstractions;

namespace Curl.Engine;

/// <summary>
/// Pins STD-576: <c>-y</c>/<c>-Y</c> never end a <c>telnet</c> transfer, whose session curl 8.24.0 runs
/// without checking the speed (measured: under <c>-y 1 -Y 10 -m 3</c> it ran until <c>-m</c>).
/// </summary>
[TestClass]
public sealed class TelnetLowSpeedTests
{
    [TestMethod]
    public async Task PerformAsync_ASilentTelnetSessionPastTheSpeedTime_GoesOn()
    {
        SteppingTimeProvider clock = new();
        SilentTelnetProtocolHandler handler = new();
        await using ManagedEasyTransfer easy = (ManagedEasyTransfer)new ManagedCurlEngine(clock, (_, _, _) => new ProtocolDispatcher([handler])).CreateEasy();
        easy.Options = new EasyOptions
        {
            Network = new EasyNetworkOptions { Url = "TELNET://h/" },
            Transfer = new EasyTransferOptions { LowSpeedLimit = 10, LowSpeedTime = TimeSpan.FromSeconds(1) },
        };
        easy.ToolProgress = new EngineToolTransferProgress(NoTransferProgress.Instance, CancellationToken.None);

        Task<CurlCode> perform = easy.PerformAsync(CancellationToken.None).AsTask();
        await handler.Started;
        clock.Advance(TimeSpan.FromSeconds(2));
        clock.Advance(TimeSpan.FromSeconds(2));
        handler.ServerCloses();

        Assert.AreEqual(CurlCode.Ok, await perform);
    }

    // Waits until the server closes, or the transfer is cancelled.
    private sealed class SilentTelnetProtocolHandler : IProtocolHandler
    {
        private readonly TaskCompletionSource started = new(TaskCreationOptions.RunContinuationsAsynchronously);

        private readonly TaskCompletionSource closed = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task Started => started.Task;

        public IReadOnlyCollection<string> SupportedSchemes { get; } = ["telnet"];

        public void ServerCloses() => closed.TrySetResult();

        public async ValueTask<TransferResult> ExecuteAsync(ITransferContext context)
        {
            started.TrySetResult();
            await closed.Task.WaitAsync(context.CancellationToken);
            return TransferResult.Success(0);
        }
    }
}
