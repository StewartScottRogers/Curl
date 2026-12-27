namespace Curl.Extension.HttpCache.UnitTests;

/// <summary>
/// Fitness findings EXT-317 and EXT-336 (BL-7472): transfers sharing an entry never fail for it, and a hit reaches
/// <c>--har</c> and <c>--record</c>.
/// </summary>
[TestClass]
public sealed class FitnessExt317And336Tests
{
    private const string Url = "http://127.0.0.1:27317/st";

    private string _directory = null!;

    [TestInitialize]
    public void CreateDirectory() => _directory = Directory.CreateTempSubdirectory("httpcache-ext317-").FullName;

    [TestCleanup]
    public void DeleteDirectory() => Directory.Delete(_directory, recursive: true);

    [TestMethod]
    public async Task ExecuteAsync_ManyTransfersOfOneResourceAtOnce_AllSucceedAndLeaveNoTemporaryFile_Ext317()
    {
        var body = new string('x', 300_000);

        var results = await Task.WhenAll(Enumerable.Range(0, 60).Select(_ => Task.Run(async () =>
        {
            var origin = Origin();
            origin.Replies["/st"] = ["200", body, "Cache-Control: max-age=0", "ETag: \"s\""];
            return await origin.RunAsync(Url);
        })));

        Assert.IsTrue(results.All(run => run.Result.IsSuccess && run.Body.Length == body.Length));
        Assert.HasCount(0, Directory.GetFiles(Path.Combine(_directory, "cache"), "*.tmp"));
    }

    [TestMethod]
    public async Task ExecuteAsync_AnEntryThatCannotBeOpened_IsAMissAndLeavesTheTransferAsItWas_Ext317()
    {
        var origin = Origin();
        await origin.RunAsync(Url);
        var entry = Directory.GetFiles(Path.Combine(_directory, "cache"), "*.entry").Single();
        File.Delete(entry);
        Directory.CreateDirectory(entry);

        var (result, body) = await origin.RunAsync(Url);

        Assert.IsTrue(result.IsSuccess, result.ErrorMessage);
        Assert.AreEqual("/st", body);
        Assert.HasCount(2, origin.Requests);
        Assert.HasCount(0, Directory.GetFiles(Path.Combine(_directory, "cache"), "*.tmp"));
    }

    [TestMethod]
    public async Task ExecuteAsync_AHit_IsWrittenToTheHarFile_Ext336()
    {
        var origin = Origin();
        await origin.RunAsync(Url);
        var har = Path.Combine(_directory, "h.har");
        origin.Options["har"] = har;

        await origin.RunAsync(Url);

        StringAssert.Contains(await File.ReadAllTextAsync(har), Url);
        Assert.HasCount(1, origin.Requests);
    }

    [TestMethod]
    public async Task ExecuteAsync_AHitRecorded_CanBeReplayed_Ext336()
    {
        var origin = Origin();
        await origin.RunAsync(Url);
        var recording = Path.Combine(_directory, "rr");
        origin.Options["record"] = recording;
        await origin.RunAsync(Url);
        origin.Options.Remove("record");
        origin.Options.Remove(HttpCacheExtension.Option.Name);
        origin.Options["replay"] = recording;

        var (result, body) = await origin.RunAsync(Url);

        Assert.IsTrue(result.IsSuccess, result.ErrorMessage);
        Assert.AreEqual("/st", body);
        Assert.HasCount(1, origin.Requests);
    }

    private HookedCacheTransfer Origin() => new(Path.Combine(_directory, "cache"));
}
