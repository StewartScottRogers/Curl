using Curl.Api.Options.Http;

namespace Curl.Conformance.LibTest.UnitTests;

[TestClass]
public sealed class Lib1923Tests
{
    [TestMethod]
    public async Task Run_SetsTheReadOnlyHstsFileOnTheHandleAndDuplicatesIt()
    {
        var engine = new FakeCurlEngine();
        var run = new PortRun(engine, 1923, "log/hsts1923");

        LibTestResult result = await new Lib1923().RunAsync(run.Context, CancellationToken.None);

        Assert.AreEqual(0, result.ExitCode);
        Assert.AreEqual("lib1923", new Lib1923().ProgramName);
        Assert.AreEqual("log/hsts1923", engine.CreatedEasies[0].Options.Http.Hsts);
        Assert.AreEqual(HstsControl.Enable | HstsControl.ReadOnlyFile, engine.CreatedEasies[0].Options.Http.HstsControl);
        Assert.AreEqual(string.Empty, run.OutputText);
        Assert.AreEqual(string.Empty, run.Error.ToString());
        Assert.AreEqual(1, engine.CreatedEasies.Count);
        Assert.AreEqual(2, engine.DisposedEasyCount);
    }

    [TestMethod]
    public async Task Run_WithoutAContext_Throws()
    {
        await Assert.ThrowsExactlyAsync<ArgumentNullException>(() => new Lib1923().RunAsync(null!, CancellationToken.None));
    }

    [TestMethod]
    public async Task TestAsync_NoContextOrSteps_Throws()
    {
        var run = new PortRun(null, 1923, "x");
        var library = await PortRun.CleanedUpLibraryAsync();

        await Assert.ThrowsExactlyAsync<ArgumentNullException>(async () => await Lib1923.TestAsync(null!, run.Steps, library));
        await Assert.ThrowsExactlyAsync<ArgumentNullException>(async () => await Lib1923.TestAsync(run.Context, null!, library));
    }

    [TestMethod]
    public async Task TestAsync_OnACleanedUpLibrary_StopsAtTheEasyInit()
    {
        var run = new PortRun(new FakeCurlEngine(), 1923, "x");
        var library = await PortRun.CleanedUpLibraryAsync();

        await Lib1923.TestAsync(run.Context, run.Steps, library);

        Assert.AreEqual(LibTestErrorCodes.EasyInit, run.Steps.Result);
    }
}
