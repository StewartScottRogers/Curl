using Curl.Api.Codes;
using Curl.Api.EngineContracts.Url;

namespace Curl.Conformance.LibTest.UnitTests;

[TestClass]
public sealed class Lib1989Tests
{
    [TestMethod]
    public async Task RunAsync_BothHandlesRejectTheGuessedScheme_Passes()
    {
        var engine = new FakeCurlEngine { CreatingUrl = () => new GuessedSchemeUrl(CurlUrlCode.NoScheme, duplicateGet: CurlUrlCode.NoScheme) };
        var run = new PortRun(engine, 1989);

        LibTestResult result = await new Lib1989().RunAsync(run.Context, CancellationToken.None);

        Assert.AreEqual(0, result.ExitCode);
        Assert.AreEqual(string.Empty, run.Error.ToString());
        Assert.AreEqual("lib1989", new Lib1989().ProgramName);
    }

    [TestMethod]
    public async Task RunAsync_ADuplicateThatForgotTheGuess_FailsWithItsLine()
    {
        var engine = new FakeCurlEngine { CreatingUrl = () => new GuessedSchemeUrl(CurlUrlCode.NoScheme, duplicateGet: CurlUrlCode.Ok) };
        var run = new PortRun(engine, 1989);

        LibTestResult result = await new Lib1989().RunAsync(run.Context, CancellationToken.None);

        Assert.AreEqual(1, result.ExitCode);
        StringAssert.Contains(run.Error.ToString(), "duplicated handle did not reject guessed scheme");
    }

    [TestMethod]
    public async Task RunAsync_AnOriginalThatAcceptsTheGuessAndASetThatFails_CountsEach()
    {
        var engine = new FakeCurlEngine { CreatingUrl = () => new GuessedSchemeUrl(CurlUrlCode.Ok, duplicateGet: CurlUrlCode.NoScheme, setResult: CurlUrlCode.OutOfMemory) };
        var run = new PortRun(engine, 1989);

        LibTestResult result = await new Lib1989().RunAsync(run.Context, CancellationToken.None);

        Assert.AreEqual(2, result.ExitCode);
        StringAssert.Contains(run.Error.ToString(), "curl_url_set with CURLU_GUESS_SCHEME failed");
        StringAssert.Contains(run.Error.ToString(), "original handle did not reject guessed scheme");
    }

    [TestMethod]
    public async Task TestAsync_OnACleanedUpLibrary_StopsAtCurlUrl()
    {
        var library = await PortRun.CleanedUpLibraryAsync();
        var run = new PortRun(new FakeCurlEngine(), 1989);

        await Lib1989.TestAsync(run.Context, run.Steps, library);

        Assert.AreEqual("curl_url() failed\n", run.Error.ToString());
    }

    [TestMethod]
    public async Task TestAsync_NoContextOrSteps_Throws()
    {
        var run = new PortRun(null, 1989);
        var library = await PortRun.CleanedUpLibraryAsync();

        await Assert.ThrowsExactlyAsync<ArgumentNullException>(async () => await Lib1989.TestAsync(null!, run.Steps, library));
        await Assert.ThrowsExactlyAsync<ArgumentNullException>(async () => await Lib1989.TestAsync(run.Context, null!, library));
    }

    // A handle answering what curl_url_get gives for a scheme that was only guessed, and a duplicate that answers duplicateGet.
    private sealed class GuessedSchemeUrl(CurlUrlCode get, CurlUrlCode duplicateGet, CurlUrlCode setResult = CurlUrlCode.Ok) : ICurlUrlHandle
    {
        public CurlUrlCode Get(CurlUrlPart part, CurlUrlFlags flags, out string? value)
        {
            value = null;
            return get;
        }

        public CurlUrlCode Set(CurlUrlPart part, string? value, CurlUrlFlags flags) => setResult;

        public ICurlUrlHandle Duplicate() => new GuessedSchemeUrl(duplicateGet, duplicateGet);

        public void Dispose()
        {
        }
    }
}
