using Curl.Api.Codes;
using Curl.Api.EngineContracts;
using Curl.Api.EngineContracts.ConnectOnly;
using Curl.Api.EngineContracts.Headers;
using Curl.Api.EngineContracts.Multi;
using Curl.Api.EngineContracts.WebSocket;
using Curl.Api.Info;
using Curl.Api.Options;
using Curl.Engine;
using Libcurl.Easy;
using Libcurl.Multi;
using Libcurl.Options;

namespace Libcurl.UnitTests.Multi.Sockets;

/// <summary>
/// <c>curl_multi_socket_all</c> and the deprecated <c>curl_multi_socket</c> (ADR-1649) run over the socket action,
/// so a perform error from a callback, such as the timer callback failing, is the call's answer (curl 8.24.0,
/// upstream unit3230).
/// </summary>
[TestClass]
public sealed class CurlMultiSocketAllTests
{
    [TestMethod]
    public async Task SocketAllAsync_TheTimerCallbackReturnsMinusOne_AnswersAbortedByCallbackWithTheRunningCount()
    {
        await using ManagedCurlEngine engine = new();
        await using CurlMulti multi = new(engine.CreateMulti(), () => new Libcurl.UnitTests.Easy.FakeEasyTransfer());
        using CurlEasy easy = new(new NeverEndingTransfer(), EasyOptionDispatch.Default);
        int timerCalls = 0;
        multi.SetTimerFunction((_, _) => ++timerCalls == 2 ? -1 : 0);
        multi.AddHandle(easy);

        var (code, running) = await multi.SocketAllAsync();

        Assert.AreEqual(CurlMultiCode.AbortedByCallback, code);
        Assert.AreEqual(1, running);
    }

    [TestMethod]
    public async Task SocketAllAsync_TheTimerCallbackReturnsZero_AnswersOkWithTheRunningCountAndTellsTheTimerCallback()
    {
        await using ManagedCurlEngine engine = new();
        await using CurlMulti multi = new(engine.CreateMulti(), () => new Libcurl.UnitTests.Easy.FakeEasyTransfer());
        using CurlEasy easy = new(new NeverEndingTransfer(), EasyOptionDispatch.Default);
        int timerCalls = 0;
        multi.SetTimerFunction((_, _) =>
        {
            timerCalls++;
            return 0;
        });
        multi.AddHandle(easy);

        var (code, running) = await multi.SocketAllAsync();

        Assert.AreEqual(CurlMultiCode.Ok, code);
        Assert.AreEqual(1, running);
        Assert.AreEqual(2, timerCalls);
    }

    [TestMethod]
    public async Task SocketAsync_AnySocket_RunsTheHandlesLikeASocketActionWithNoEvents()
    {
        await using ManagedCurlEngine engine = new();
        await using CurlMulti multi = new(engine.CreateMulti(), () => new Libcurl.UnitTests.Easy.FakeEasyTransfer());
        using CurlEasy easy = new(new NeverEndingTransfer(), EasyOptionDispatch.Default);
        int timerCalls = 0;
        multi.SetTimerFunction((_, _) => ++timerCalls == 2 ? -1 : 0);
        multi.AddHandle(easy);

        var (code, running) = await multi.SocketAsync(CurlMultiSockets.Timeout);

        Assert.AreEqual(CurlMultiCode.AbortedByCallback, code);
        Assert.AreEqual(1, running);
    }

    [TestMethod]
    public async Task SocketAllAndSocketAsync_PassTheTokenAndTheTimeoutOrGivenSocketWithNoEventsToTheEngine()
    {
        var engine = new FakeSocketMultiTransfer { SocketActionResult = (CurlMultiCode.Ok, 2) };
        await using var multi = new CurlMulti(engine, () => new Libcurl.UnitTests.Easy.FakeEasyTransfer());
        using var source = new CancellationTokenSource();

        var all = await multi.SocketAllAsync(source.Token);
        var allAction = engine.SocketAction;
        var one = await multi.SocketAsync(new CurlSocket(5), source.Token);

        Assert.AreEqual((CurlMultiCode.Ok, 2), all);
        Assert.AreEqual((CurlSocket.Bad, CurlSocketSelect.None, source.Token), allAction);
        Assert.AreEqual((CurlMultiCode.Ok, 2), one);
        Assert.AreEqual((new CurlSocket(5), CurlSocketSelect.None, source.Token), engine.SocketAction);
    }

    [TestMethod]
    public async Task SocketAllAndSocketAsync_TheEngineHandleDisposed_AnswerBadHandle()
    {
        await using ManagedCurlEngine engine = new();
        var engineMulti = engine.CreateMulti();
        await using CurlMulti multi = new(engineMulti, () => new Libcurl.UnitTests.Easy.FakeEasyTransfer());
        await engineMulti.DisposeAsync();

        Assert.AreEqual((CurlMultiCode.BadHandle, 0), await multi.SocketAllAsync());
        Assert.AreEqual((CurlMultiCode.BadHandle, 0), await multi.SocketAsync(new CurlSocket(1)));
    }

    [TestMethod]
    public async Task SocketAllAndSocketAsync_AfterCleanup_ThrowObjectDisposedException()
    {
        var multi = new CurlMulti(new FakeSocketMultiTransfer(), () => new Libcurl.UnitTests.Easy.FakeEasyTransfer());
        await multi.DisposeAsync();

        await Assert.ThrowsExactlyAsync<ObjectDisposedException>(async () => await multi.SocketAllAsync());
        await Assert.ThrowsExactlyAsync<ObjectDisposedException>(async () => await multi.SocketAsync(new CurlSocket(1)));
    }

    [TestMethod]
    public async Task SocketAllAndSocketAsync_FromInsideATransferCallback_AnswerRecursiveApiCall()
    {
        await using ManagedCurlEngine engine = new();
        await using CurlMulti multi = new(engine.CreateMulti(), () => new Libcurl.UnitTests.Easy.FakeEasyTransfer());
        CallingBackEasyTransfer transfer = new();
        using CurlEasy easy = new(transfer, EasyOptionDispatch.Default);
        transfer.Callback = () => (multi.SocketAllAsync(), multi.SocketAsync(new CurlSocket(1)));
        multi.AddHandle(easy);

        await multi.PerformAsync();
        var (all, one) = await transfer.Answers.WaitAsync(TimeSpan.FromSeconds(30));

        Assert.AreEqual((CurlMultiCode.RecursiveApiCall, 0), await all);
        Assert.AreEqual((CurlMultiCode.RecursiveApiCall, 0), await one);
    }

    /// <summary>A fake transfer whose perform ends only when it is cancelled, like one waiting on a slow body.</summary>
    private class NeverEndingTransfer : IEasyTransfer
    {
        public EasyOptions Options { get; set; } = new();

        public TransferInfo Info { get; } = new();

        public string ErrorText => string.Empty;

        public ITransferHeaders Headers => throw new NotSupportedException();

        public IEasyWebSocket WebSocket => throw new NotSupportedException();

        public IConnectOnlyConnection Connection => throw new NotSupportedException();

        public virtual async ValueTask<CurlCode> PerformAsync(CancellationToken cancellationToken)
        {
            await Task.Delay(Timeout.Infinite, cancellationToken);
            return CurlCode.Ok;
        }

        public IEasyTransfer Duplicate() => throw new NotSupportedException();

        public void Reset() => throw new NotSupportedException();

        public CurlCode Pause(CurlPause directions) => throw new NotSupportedException();

        public ValueTask<CurlCode> UpkeepAsync(CancellationToken cancellationToken) => throw new NotSupportedException();

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    /// <summary>A fake transfer whose perform, as a write callback would, runs <see cref="Callback"/> and ends.</summary>
    private sealed class CallingBackEasyTransfer : NeverEndingTransfer
    {
        private readonly TaskCompletionSource<(ValueTask<(CurlMultiCode Code, int RunningHandles)>, ValueTask<(CurlMultiCode Code, int RunningHandles)>)> answers = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Func<(ValueTask<(CurlMultiCode Code, int RunningHandles)>, ValueTask<(CurlMultiCode Code, int RunningHandles)>)> Callback { get; set; } = () => default;

        public Task<(ValueTask<(CurlMultiCode Code, int RunningHandles)>, ValueTask<(CurlMultiCode Code, int RunningHandles)>)> Answers => answers.Task;

        public override async ValueTask<CurlCode> PerformAsync(CancellationToken cancellationToken)
        {
            await Task.Yield();
            answers.SetResult(Callback());
            return CurlCode.Ok;
        }
    }
}
