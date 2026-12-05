using System.Text;
using Curl.Api.Codes;
using Curl.Api.EngineContracts;
using Curl.Api.EngineContracts.Share;
using Curl.Api.Options.Authentication;
using Libcurl.Global;

namespace Curl.Conformance.LibTest.UnitTests;

[TestClass]
public sealed class Lib1605Tests
{
    [TestMethod]
    public async Task RunAsync_NegativeLengths_AnswerNullAndPass()
    {
        var run = new PortRun(new FakeCurlEngine(), 1605, "-");

        LibTestResult result = await new Lib1605().RunAsync(run.Context, CancellationToken.None);

        Assert.AreEqual(0, result.ExitCode);
        Assert.AreEqual(string.Empty, run.Error.ToString());
        Assert.AreEqual("lib1605", new Lib1605().ProgramName);
    }

    [TestMethod]
    public async Task TestAsync_OnACleanedUpLibrary_StopsAtItsInit()
    {
        CurlLibrary library = await PortRun.CleanedUpLibraryAsync();
        var run = new PortRun(new FakeCurlEngine(), 1605, "-");

        await Lib1605.TestAsync(run.Context, run.Steps, library);

        Assert.AreEqual("curl_easy_init() failed\n", run.Error.ToString());
    }

    [TestMethod]
    public void CountIfAnswered_NullAnswer_CountsNothing()
    {
        var run = new PortRun(null, 1605);

        Assert.AreEqual(0, Lib1605.CountIfAnswered(run.Context, 43, null));
        Assert.AreEqual(string.Empty, run.Error.ToString());
    }

    [TestMethod]
    public void CountIfAnswered_AnAnswer_CountsOneAndWritesTheFailureLine()
    {
        var run = new PortRun(null, 1605);

        Assert.AreEqual(1, Lib1605.CountIfAnswered(run.Context, 46, "x"));
        Assert.AreEqual("lib1605.c:46 Assertion '!esc' FAILED: negative string length cannot work\n", run.Error.ToString());
    }

    [TestMethod]
    public void CountIfAnswered_NoContext_Throws()
    {
        Assert.ThrowsExactly<ArgumentNullException>(() => Lib1605.CountIfAnswered(null!, 1, null));
    }

    [TestMethod]
    public async Task TestAsync_NoContextOrSteps_Throws()
    {
        var run = new PortRun(null, 1605);
        CurlLibrary library = await PortRun.CleanedUpLibraryAsync();

        await Assert.ThrowsExactlyAsync<ArgumentNullException>(async () => await Lib1605.TestAsync(null!, run.Steps, library));
        await Assert.ThrowsExactlyAsync<ArgumentNullException>(async () => await Lib1605.TestAsync(run.Context, null!, library));
    }
}
