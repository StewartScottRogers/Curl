namespace Curl.Networking;

[TestClass]
public sealed class ZzStressTemp
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public async Task Race() => await RunAsync("race", 2000, () => new QuicAddressRaceTests().RunAsync_AFailureWhileAnotherRuns_WaitsForTheOther());

    [TestMethod]
    public async Task Silent() => await RunAsync("silent", 200, async () =>
    {
        var tests = new TcpConnectorQuicTests { TestContext = TestContext };
        try { await tests.ConnectMultiplexedAsync_WhenBothAddressesAreSilent_EachTimesOutAndFailedToConnectIsWrittenOnce(); }
        finally { tests.DisposeServers(); }
    });

    private async Task RunAsync(string name, int times, Func<Task> once)
    {
        var failures = new List<string>();
        for (var lane = 0; lane < 2; lane++)
        {
            var width = lane == 0 ? 1 : 32;
            var done = 0;
            while (done < times)
            {
                var batch = Enumerable.Range(0, width).Select(_ => Task.Run(async () =>
                {
                    try { await once().WaitAsync(TimeSpan.FromSeconds(60)); return null; }
                    catch (Exception e) { return e.GetType().Name + " " + e.Message.ReplaceLineEndings(" "); }
                }));
                failures.AddRange((await Task.WhenAll(batch)).OfType<string>());
                done += width;
            }

            TestContext.WriteLine($"{name} width {width}: {done} runs, {failures.Count} failures so far");
        }

        Assert.IsEmpty(failures, $"{name}: {failures.Count} failures, first: {failures.FirstOrDefault()}");
    }
}
