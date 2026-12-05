using Curl.Api.Codes;
using Curl.Api.EngineContracts.Multi;
using Libcurl.Easy;
using Libcurl.Multi;
using Libcurl.Options;
using Libcurl.UnitTests.Easy;

namespace Libcurl.UnitTests.Multi.Settings;

/// <summary><c>CURLMOPT_NOTIFYFUNCTION</c> with Libcurl's <see cref="CurlMultiNotifyCallback"/> and the internal easy handle of <c>CURLMNOTIFY_INFO_READ</c> (upstream test3107, BL-6278).</summary>
[TestClass]
public sealed class CurlMultiNotifyTests
{
    [TestMethod]
    public async Task NotifyFunction_EasyDone_GivesTheApplicationsEasyHandleAndThisMultiHandle()
    {
        var engine = new SettingsFakeMultiTransfer();
        var transfer = new FakeEasyTransfer();
        await using var multi = new CurlMulti(engine, () => new FakeEasyTransfer());
        using var easy = new CurlEasy(transfer, EasyOptionDispatch.Default);
        multi.AddHandle(easy);
        var seen = new List<(CurlMulti Multi, CurlMultiNotification Notification, CurlEasy Easy)>();

        var code = multi.SetOption(CurlMultiOption.NotifyFunction, (CurlMultiNotifyCallback)((m, n, e) => seen.Add((m, n, e))));
        engine.Options.Notify!(CurlMultiNotification.EasyDone, transfer);

        Assert.AreEqual(CurlMultiCode.Ok, code);
        var notified = seen.Single();
        Assert.AreSame(multi, notified.Multi);
        Assert.AreEqual(CurlMultiNotification.EasyDone, notified.Notification);
        Assert.AreSame(easy, notified.Easy);
        Assert.IsFalse(notified.Easy.IsInternal);
    }

    [TestMethod]
    public async Task NotifyFunction_InfoReadOrATransferNoEasyHandleWasAddedFor_GivesTheOneInternalEasyHandle()
    {
        var engine = new SettingsFakeMultiTransfer();
        var transfer = new FakeEasyTransfer();
        var made = new List<FakeEasyTransfer>();
        await using var multi = new CurlMulti(engine, () => { var internalTransfer = new FakeEasyTransfer(); made.Add(internalTransfer); return internalTransfer; });
        using var easy = new CurlEasy(transfer, EasyOptionDispatch.Default);
        multi.AddHandle(easy);
        var seen = new List<CurlEasy>();
        multi.SetOption(CurlMultiOption.NotifyFunction, (CurlMultiNotifyCallback)((_, _, e) => seen.Add(e)));

        engine.Options.Notify!(CurlMultiNotification.InfoRead, transfer);
        engine.Options.Notify!(CurlMultiNotification.EasyDone, new FakeEasyTransfer());
        engine.Options.Notify!(CurlMultiNotification.InfoRead, transfer);

        Assert.HasCount(3, seen);
        Assert.IsTrue(seen[0].IsInternal);
        Assert.AreSame(seen[0], seen[1]);
        Assert.AreSame(seen[0], seen[2]);
        Assert.HasCount(1, made);
        Assert.AreEqual(0, made[0].DisposeCount);
    }

    [TestMethod]
    public async Task InternalEasyHandle_RefusesEverythingTheApplicationDoesWithAHandle()
    {
        var engine = new SettingsFakeMultiTransfer();
        var internalTransfer = new FakeEasyTransfer();
        var multi = new CurlMulti(engine, () => internalTransfer);
        CurlEasy? internalEasy = null;
        multi.SetOption(CurlMultiOption.NotifyFunction, (CurlMultiNotifyCallback)((_, _, e) => internalEasy = e));
        engine.Options.Notify!(CurlMultiNotification.InfoRead, new FakeEasyTransfer());

        Assert.AreEqual(CurlCode.BadFunctionArgument, internalEasy!.SetOption(CurlOption.Verbose, 1L));
        Assert.AreEqual(CurlMultiCode.BadEasyHandle, multi.AddHandle(internalEasy));
        Assert.AreEqual(CurlMultiCode.BadEasyHandle, multi.RemoveHandle(internalEasy));
        internalEasy.Dispose();
        await internalEasy.DisposeAsync();
        Assert.IsFalse(internalEasy.IsCleanedUp);
        Assert.AreEqual(0, internalTransfer.DisposeCount);

        await multi.DisposeAsync();

        Assert.IsTrue(internalEasy.IsCleanedUp);
        Assert.AreEqual(1, internalTransfer.DisposeCount);
    }

    [TestMethod]
    public async Task Cleanup_NoInternalEasyHandleWasMade_DisposesOnlyTheEngineMulti()
    {
        var made = 0;
        var multi = new CurlMulti(new SettingsFakeMultiTransfer(), () => { made++; return new FakeEasyTransfer(); });

        Assert.AreEqual(CurlMultiCode.Ok, await multi.CleanupAsync());

        Assert.AreEqual(0, made);
    }

    [TestMethod]
    public async Task InternalEasyHandle_ReleasedTwice_DisposesItsTransferOnce()
    {
        var transfer = new FakeEasyTransfer();
        var internalEasy = CurlEasy.ForInternalUse(transfer);

        await internalEasy.ReleaseInternalAsync();
        await internalEasy.ReleaseInternalAsync();

        Assert.AreEqual(1, transfer.DisposeCount);
    }
}
