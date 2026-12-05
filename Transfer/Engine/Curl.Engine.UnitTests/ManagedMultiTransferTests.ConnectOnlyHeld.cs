using Curl.Api.Codes;
using Curl.Api.EngineContracts;
using Curl.Api.EngineContracts.Multi;
using Curl.Api.Info;
using Curl.Api.Options;

namespace Curl.Engine;

/// <summary>
/// A finished <c>CURLOPT_CONNECT_ONLY</c> transfer that still holds its connection keeps counting against the connection
/// limits until the application removes it, so a transfer that needs the slot waits (upstream test3231 and test3232, BL-6278).
/// </summary>
public sealed partial class ManagedMultiTransferTests
{
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task PerformAsync_AFinishedConnectOnlyTransferHoldsItsConnectionSlot_UntilTheApplicationRemovesIt(bool hostLimit)
    {
        await using ManagedCurlEngine engine = new();
        await using IMultiTransfer multi = engine.CreateMulti();
        multi.Options = hostLimit ? new MultiOptions { MaxHostConnections = 1 } : new MultiOptions { MaxTotalConnections = 1 };
        ControlledEasyTransfer connectOnly = To("http://a.example/"), http = To("http://a.example/");
        connectOnly.Info = new TransferInfo { ActiveSocket = 7 };
        multi.Add(connectOnly);
        await multi.PerformAsync(CancellationToken.None);
        connectOnly.Finish(CurlCode.Ok);
        await multi.PerformAsync(CancellationToken.None);
        multi.Add(http);

        await multi.PerformAsync(CancellationToken.None);
        int performsWhileHeld = http.PerformCount;
        (CurlMultiCode, long) pendingWhileHeld = multi.GetInfo(CurlMultiInfo.TransfersPending);
        multi.Remove(connectOnly);
        await multi.PerformAsync(CancellationToken.None);

        Assert.AreEqual(0, performsWhileHeld);
        Assert.AreEqual((CurlMultiCode.Ok, 1L), pendingWhileHeld);
        Assert.AreEqual(1, http.PerformCount);
        Assert.AreEqual((CurlMultiCode.Ok, 0L), multi.GetInfo(CurlMultiInfo.TransfersPending));
    }

    [TestMethod]
    public async Task PerformAsync_AFinishedConnectOnlyTransferThatClosedItsConnection_HoldsNoSlot()
    {
        await using ManagedCurlEngine engine = new();
        await using IMultiTransfer multi = engine.CreateMulti();
        multi.Options = new MultiOptions { MaxHostConnections = 1 };
        ControlledEasyTransfer closed = To("http://a.example/"), http = To("http://a.example/");
        multi.Add(closed);
        await multi.PerformAsync(CancellationToken.None);
        closed.Finish(CurlCode.Ok);
        await multi.PerformAsync(CancellationToken.None);
        multi.Add(http);

        await multi.PerformAsync(CancellationToken.None);

        Assert.AreEqual(1, http.PerformCount);
    }

    [TestMethod]
    public async Task PerformAsync_AFinishedConnectOnlyTransferOverTls_HoldsItsOwnConnectionNotAMultiplexedStream()
    {
        await using ManagedCurlEngine engine = new();
        await using IMultiTransfer multi = engine.CreateMulti();
        multi.Options = new MultiOptions { MaxHostConnections = 1, Pipelining = CurlPipelining.Multiplex };
        ControlledEasyTransfer connectOnly = To("https://a.example/"), second = To("https://a.example/");
        connectOnly.Info = new TransferInfo { ActiveSocket = 7 };
        multi.Add(connectOnly);
        await multi.PerformAsync(CancellationToken.None);
        connectOnly.Finish(CurlCode.Ok);
        await multi.PerformAsync(CancellationToken.None);
        multi.Add(second);

        await multi.PerformAsync(CancellationToken.None);

        Assert.AreEqual(0, second.PerformCount);
        Assert.AreEqual((CurlMultiCode.Ok, 1L), multi.GetInfo(CurlMultiInfo.TransfersPending));
    }
}
