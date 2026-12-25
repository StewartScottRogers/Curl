using Curl.Api.Callbacks;
using Curl.Api.Codes;
using Curl.Api.EngineContracts.Multi;

namespace Curl.Engine;

/// <summary>
/// A transfer whose read passed its signal and waits for the connection's data, ended by a reply timer of its own,
/// as the FTP server response timeout ends upstream test2330 (BL-6548): the socket action that let the read go on
/// settles at once rather than holding the calling thread for the settle limit, the timer callback is told to come
/// back within that limit rather than at once, and the transfer ends with <see cref="CurlCode.OperationTimedOut" />.
/// </summary>
public sealed partial class ManagedMultiTransferTests
{
    [TestMethod]
    public async Task SocketActionAsync_ReadAwaitingDataEndedByItsReplyTimer_SettlesAtOnceAndFinishesWithOperationTimedOut()
    {
        List<string> calls = [];
        TimerManualTimeProvider time = new();
        await using ManagedCurlEngine engine = new(time, null);
        await using ManagedMultiTransfer multi = NewMulti(time);
        multi.Options = RecordingOptions(calls);
        multi.SocketWaitSettleLimit = SocketWaitPatience.Limit;
        ControlledConnection server = new();
        TransferSocketWait? socketWait = null;
        await using WrappingEasyTransfer transfer = new((ManagedEasyTransfer)engine.CreateEasy(), async (wait, token) =>
        {
            socketWait = wait;
            wait.TakeSocket(null);
            SocketActionGatedConnection control = new(server, wait);
            Task<int> reply = control.ReadAsync(new byte[64], token).AsTask();
            Task replyTimeout = Task.Delay(TimeSpan.FromSeconds(1), time, token);
            return await Task.WhenAny(reply, replyTimeout) == reply ? CurlCode.Ok : CurlCode.OperationTimedOut;
        });
        multi.Add(transfer);
        await multi.SocketActionAsync(CurlMultiSockets.Timeout, CurlSocketSelect.None, CancellationToken.None);
        CurlSocket socket = new(socketWait!.Socket!.Value);

        await multi.SocketActionAsync(socket, CurlSocketSelect.In, CancellationToken.None);
        string toldAfterTheSignal = calls[^1];
        bool awaitingData = socketWait.IsAwaitingData;
        time.Advance(1000);
        await multi.WaitAsync(Memory<CurlWaitSocket>.Empty, TimeSpan.FromSeconds(30), CancellationToken.None);
        (CurlMultiCode Code, int RunningTransfers) finished = await multi.SocketActionAsync(socket, CurlSocketSelect.In, CancellationToken.None);

        Assert.IsTrue(awaitingData);
        Assert.AreEqual($"timer {(long)SocketWaitPatience.Limit.TotalMilliseconds}", toldAfterTheSignal, string.Join(" | ", calls));
        Assert.AreEqual((CurlMultiCode.Ok, 0), finished);
        Assert.IsTrue(multi.TryReadInfo(out CurlMultiMessage? message, out _));
        Assert.AreEqual(new CurlMultiMessage(CurlMultiMessageType.Done, transfer, CurlCode.OperationTimedOut), message);
        Assert.AreEqual(28, (int)message.Result);
    }

    [TestMethod]
    public async Task SocketActionAsync_ReadAwaitingDataWithAnEarlierDeadline_TellsTheDeadline()
    {
        List<string> calls = [];
        TimerManualTimeProvider time = new();
        await using ManagedCurlEngine engine = new(time, null);
        await using ManagedMultiTransfer multi = NewMulti(time);
        multi.Options = RecordingOptions(calls);
        multi.SocketWaitSettleLimit = SocketWaitPatience.Limit;
        ControlledConnection server = new();
        TransferSocketWait? socketWait = null;
        await using WrappingEasyTransfer transfer = new((ManagedEasyTransfer)engine.CreateEasy(), async (wait, token) =>
        {
            socketWait = wait;
            wait.TakeSocket(null);
            wait.BeginExpectContinueWait(TimeSpan.FromMilliseconds(500));
            return await new SocketActionGatedConnection(server, wait).ReadAsync(new byte[64], token) > 0 ? CurlCode.Ok : CurlCode.RecvError;
        });
        multi.Add(transfer);
        await multi.SocketActionAsync(CurlMultiSockets.Timeout, CurlSocketSelect.None, CancellationToken.None);

        await multi.SocketActionAsync(new CurlSocket(socketWait!.Socket!.Value), CurlSocketSelect.In, CancellationToken.None);

        Assert.IsTrue(socketWait.IsAwaitingData);
        StringAssert.StartsWith(calls[^1], "timer ", string.Join(" | ", calls));
        Assert.IsLessThanOrEqualTo(500L, long.Parse(calls[^1]["timer ".Length..], System.Globalization.CultureInfo.InvariantCulture), string.Join(" | ", calls));
        server.Deliver([1]);
    }
}
