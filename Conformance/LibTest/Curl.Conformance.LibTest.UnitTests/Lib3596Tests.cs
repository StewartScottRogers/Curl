using Curl.Api.Codes;
using Libcurl.Options;

namespace Curl.Conformance.LibTest.UnitTests;

[TestClass]
public sealed class Lib3596Tests
{
    [TestMethod]
    public async Task RunAsync_NestedPastTheLimit_FailsGracefullyAndFreesTheCallbackOnce()
    {
        var engine = new FakeCurlEngine { CreatingMime = () => new FakeMimeBuilder() };
        var run = new PortRun(engine, 3596, "http://127.0.0.1:9/3596");

        LibTestResult result = await new Lib3596().RunAsync(run.Context, CancellationToken.None);

        Assert.AreEqual(0, result.ExitCode);
        Assert.AreEqual(string.Empty, run.Error.ToString());
        Assert.AreEqual("lib3596", new Lib3596().ProgramName);
    }

    [TestMethod]
    public async Task RunAsync_AnEngineThatRefusesTheDataCallbackAndSubparts_CountsEachFailure()
    {
        var engine = new FakeCurlEngine { CreatingMime = () => new FakeMimeBuilder(CurlCode.BadFunctionArgument) };
        var run = new PortRun(engine, 3596, "http://127.0.0.1:9/3596");

        LibTestResult result = await new Lib3596().RunAsync(run.Context, CancellationToken.None);

        string error = run.Error.ToString();
        StringAssert.Contains(error, "curl_mime_data_cb failed");
        StringAssert.Contains(error, "curl_mime_subparts failed");
        StringAssert.Contains(error, "deeply nested mime did not fail with CURLE_TOO_LARGE");
        StringAssert.Contains(error, "free callback not invoked during root cleanup");
        Assert.AreNotEqual(0, result.ExitCode);
    }

    [TestMethod]
    public async Task TestAsync_OnACleanedUpLibrary_StopsAtItsEasyInit()
    {
        var library = await PortRun.CleanedUpLibraryAsync();
        var run = new PortRun(new FakeCurlEngine(), 3596);

        await Lib3596.TestAsync(run.Context, run.Steps, library);

        Assert.AreEqual("curl_easy_init() failed\n", run.Error.ToString());
    }

    [TestMethod]
    public async Task SetOptionsWhileOk_AnOptionThatFails_StopsSettingAndReportsEachMessage()
    {
        var run = new PortRun(new FakeCurlEngine(), 3596);
        var check = new LibTestAssertions(run.Error);
        await using var library = Libcurl.Global.CurlGlobal.Init(new FakeCurlEngine());
        await using var easy = library.EasyInit();

        CurlCode result = Lib3596.SetOptionsWhileOk(check, easy, [((CurlOption)999_999, null, "first failed"), (CurlOption.Url, "http://x/", "second skipped")]);

        Assert.AreEqual(CurlCode.UnknownOption, result);
        Assert.AreEqual(2, check.Failures);
        StringAssert.Contains(run.Error.ToString(), "first failed");
        StringAssert.Contains(run.Error.ToString(), "second skipped");
    }

    [TestMethod]
    public void ReadNothing_GivesNoBytes()
    {
        Assert.AreEqual(0, Lib3596.ReadNothing(new byte[8]));
    }

    [TestMethod]
    public async Task NoArguments_Throw()
    {
        var run = new PortRun(null, 3596);
        var check = new LibTestAssertions(run.Error);
        var library = await PortRun.CleanedUpLibraryAsync();
        await using var live = Libcurl.Global.CurlGlobal.Init(new FakeCurlEngine());
        await using var easy = live.EasyInit();

        await Assert.ThrowsExactlyAsync<ArgumentNullException>(async () => await Lib3596.TestAsync(null!, run.Steps, library));
        await Assert.ThrowsExactlyAsync<ArgumentNullException>(async () => await Lib3596.TestAsync(run.Context, null!, library));
        await Assert.ThrowsExactlyAsync<ArgumentNullException>(async () => await Lib3596.TestAsync(run.Context, run.Steps, null!));
        Assert.ThrowsExactly<ArgumentNullException>(() => Lib3596.SetOptionsWhileOk(null!, easy, []));
        Assert.ThrowsExactly<ArgumentNullException>(() => Lib3596.SetOptionsWhileOk(check, null!, []));
        Assert.ThrowsExactly<ArgumentNullException>(() => Lib3596.SetOptionsWhileOk(check, easy, null!));
    }
}
