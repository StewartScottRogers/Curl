using Curl.Api.Codes;
using Curl.Api.Info;

namespace Curl.Conformance.LibTest.UnitTests;

[TestClass]
public sealed class Lib1990Tests
{
    [TestMethod]
    public async Task Run_PrintsTheEffectiveUrlBeforeAndAfterTheInvalidUrlTransfer()
    {
        int reads = 0;
        var engine = new FakeCurlEngine
        {
            PerformResult = CurlCode.UrlMalformat,
            Informing = () => new TransferInfo { EffectiveUrl = reads++ == 0 ? "" : "http://example.com/" },
        };
        var run = new PortRun(engine, 1990, "-");

        LibTestResult result = await new Lib1990().RunAsync(run.Context, CancellationToken.None);

        Assert.AreEqual(0, result.ExitCode);
        Assert.AreEqual("lib1990", new Lib1990().ProgramName);
        Assert.AreEqual("getinfo: 0, url: ''\nperform: 3\ngetinfo: 0, url: 'http://example.com/'\n", run.OutputText);
        Assert.AreEqual(Lib1990.InvalidUrl, engine.CreatedEasies[0].Options.Network.Url);
        Assert.AreEqual(1, engine.DisposedEasyCount);
    }

    [TestMethod]
    public async Task Run_AnEffectiveUrlThatDoesNotParse_PrintsTheCodeAndNoUrl()
    {
        var engine = new FakeCurlEngine { PerformResult = CurlCode.UrlMalformat, Info = new TransferInfo { EffectiveUrl = Lib1990.InvalidUrl } };
        var run = new PortRun(engine, 1990, "-");

        await new Lib1990().RunAsync(run.Context, CancellationToken.None);

        StringAssert.EndsWith(run.OutputText, "perform: 3\ngetinfo: 3, url: (NULL)\n");
    }

    [TestMethod]
    public async Task TestAsync_OnACleanedUpLibrary_EndsWithTheEasyInitCode()
    {
        var run = new PortRun(new FakeCurlEngine(), 1990, "-");
        var library = await PortRun.CleanedUpLibraryAsync();

        await Lib1990.TestAsync(run.Context, run.Steps, library, CancellationToken.None);

        Assert.AreEqual(LibTestErrorCodes.EasyInit, run.Steps.Result);
        Assert.AreEqual(string.Empty, run.OutputText);
    }

    [TestMethod]
    public async Task TestAsync_NoArguments_Throws()
    {
        var run = new PortRun(null, 1990, "-");
        var library = await PortRun.CleanedUpLibraryAsync();

        await Assert.ThrowsExactlyAsync<ArgumentNullException>(async () => await Lib1990.TestAsync(null!, run.Steps, library, CancellationToken.None));
        await Assert.ThrowsExactlyAsync<ArgumentNullException>(async () => await Lib1990.TestAsync(run.Context, null!, library, CancellationToken.None));
        await Assert.ThrowsExactlyAsync<ArgumentNullException>(async () => await Lib1990.TestAsync(run.Context, run.Steps, null!, CancellationToken.None));
    }
}
