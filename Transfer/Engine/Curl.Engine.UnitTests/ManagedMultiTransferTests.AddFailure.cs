using Curl.Api.Codes;
using Curl.Api.EngineContracts;
using Curl.Api.EngineContracts.Multi;
using Curl.Api.Info;
using Curl.Api.Options;
using Curl.Api.Options.Network;
using Curl.Protocol.Abstractions;

namespace Curl.Engine;

/// <summary>
/// <c>curl_multi_add_handle</c> as curl 8.24.0: an add the timer callback aborts counts nothing and leaves the handle out
/// (upstream unit3230, BL-6826), and a handle still holding a connect-only connection has it closed by the add.
/// </summary>
public sealed partial class ManagedMultiTransferTests
{
    [TestMethod]
    public async Task Add_TimerCallbackAborts_CountsNothingAndTheSameTransferCanBeAddedAgain()
    {
        int timerCalls = 0;
        await using ManagedMultiTransfer multi = NewMulti(new TimerManualTimeProvider());
        multi.Options = new MultiOptions { Timer = _ => ++timerCalls == 1 ? -1 : 0 };
        ControlledEasyTransfer transfer = new();

        CurlMultiCode failed = multi.Add(transfer);
        (CurlMultiCode, long) runningAfterFailure = multi.GetInfo(CurlMultiInfo.TransfersRunning);
        (CurlMultiCode, long) currentAfterFailure = multi.GetInfo(CurlMultiInfo.TransfersCurrent);
        CurlMultiCode addedAgain = multi.Add(transfer);

        Assert.AreEqual(CurlMultiCode.AbortedByCallback, failed);
        Assert.AreEqual((CurlMultiCode.Ok, 0L), runningAfterFailure);
        Assert.AreEqual((CurlMultiCode.Ok, 0L), currentAfterFailure);
        Assert.AreEqual(CurlMultiCode.Ok, addedAgain);
        Assert.AreEqual((CurlMultiCode.Ok, 1L), multi.GetInfo(CurlMultiInfo.TransfersRunning));
    }

    [TestMethod]
    public async Task Add_AfterTheHandleWasKilledWhileItHoldsATransfer_AbortsAndAddsNothing()
    {
        int timerCalls = 0;
        await using ManagedMultiTransfer multi = NewMulti(new TimerManualTimeProvider());
        multi.Options = new MultiOptions { Timer = _ => ++timerCalls == 2 ? -1 : 0 };
        ControlledEasyTransfer held = new(), killer = new(), refused = new();
        multi.Add(held);
        CurlMultiCode killed = multi.Add(killer);

        CurlMultiCode whileHolding = multi.Add(refused);
        multi.Remove(held);
        CurlMultiCode afterRemoving = multi.Add(refused);

        Assert.AreEqual(CurlMultiCode.AbortedByCallback, killed);
        Assert.AreEqual(CurlMultiCode.AbortedByCallback, whileHolding);
        Assert.AreEqual(CurlMultiCode.Ok, afterRemoving);
        Assert.AreEqual((CurlMultiCode.Ok, 1L), multi.GetInfo(CurlMultiInfo.TransfersCurrent));
    }

    [TestMethod]
    public async Task Add_HandleHoldingAConnectOnlyConnection_ClosesItBeforeAnyPerform()
    {
        ControlledConnection peer = new();
        await using ManagedCurlEngine engine = new();
        await using ManagedMultiTransfer multi = NewMulti(new TimerManualTimeProvider());
        ManagedEasyTransfer easy = (ManagedEasyTransfer)engine.CreateEasy();
        easy.CreateConnectOnlyConnector = (_, _) => new OneConnectionConnector(peer);
        easy.Options = new EasyOptions { Network = new EasyNetworkOptions { Url = "http://h:8080/x", ConnectOnly = ConnectOnly.Connect } };
        await easy.PerformAsync(CancellationToken.None);
        long socketBeforeAdd = easy.Info.ActiveSocket;

        CurlMultiCode added = multi.Add(easy);

        Assert.AreEqual(CurlMultiCode.Ok, added);
        Assert.AreNotEqual(-1L, socketBeforeAdd);
        Assert.AreEqual(-1L, easy.Info.ActiveSocket);
        Assert.IsTrue(peer.IsDisposed);
    }

    private sealed class OneConnectionConnector(IConnection connection) : IConnector
    {
        public ValueTask<ConnectResult> ConnectAsync(ConnectTarget target, CancellationToken cancellationToken) =>
            ValueTask.FromResult(ConnectResult.Connected(connection));
    }
}
