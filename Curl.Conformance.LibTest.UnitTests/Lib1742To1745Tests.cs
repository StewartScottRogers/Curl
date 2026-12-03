using Curl.Api.Codes;
using Curl.Api.Options;
using Curl.Api.Options.Proxy;
using Libcurl.Global;

namespace Curl.Conformance.LibTest.UnitTests;

[TestClass]
public sealed class Lib1742To1745Tests
{
    private const Socks5Authentication BasicOnly = Socks5Authentication.Basic | Socks5Authentication.Only;

    [TestMethod]
    public async Task Lib1742_OfferingBasicOnly_RefusesOnlyAloneThenTransfersThroughTheSocks5Proxy()
    {
        var seen = new List<EasyOptions>();
        var run = new PortRun(Recording(seen, CurlCode.Ok), 1742, "http://x/1742", "127.0.0.1:1080");

        LibTestResult result = await new Lib1742().RunAsync(run.Context, CancellationToken.None);

        Assert.AreEqual(0, result.ExitCode);
        Assert.AreEqual("lib1742", new Lib1742().ProgramName);
        Assert.AreEqual(string.Empty, run.Error.ToString());
        AssertSocks5Transfer(seen.Single(), "http://x/1742", BasicOnly);
        Assert.IsTrue(seen.Single().Behaviour.Verbose);
    }

    [TestMethod]
    public async Task Lib1742_WhenTheTransferFails_ReturnsItsCode()
    {
        var run = new PortRun(Recording([], CurlCode.Proxy), 1743, "http://x/1743", "127.0.0.1:1080");

        LibTestResult result = await new Lib1742().RunAsync(run.Context, CancellationToken.None);

        Assert.AreEqual((int)CurlCode.Proxy, result.ExitCode);
    }

    [TestMethod]
    public async Task Lib1742_WhenTheOnlyAloneIsAccepted_FailsBeforeAnyTransfer()
    {
        var seen = new List<EasyOptions>();
        CurlLibrary library = CurlGlobal.Init(Recording(seen, CurlCode.Ok));
        var run = new PortRun(null, 1742, "http://x/1742", "127.0.0.1:1080");

        await Lib1742.TestAsync(run.Context, run.Steps, library, _ => CurlCode.Ok, CancellationToken.None);

        Assert.AreEqual(LibTestErrorCodes.Failure, run.Steps.Result);
        Assert.AreEqual("CURLAUTH_ONLY without a method was accepted\n", run.Error.ToString());
        Assert.AreEqual(0, seen.Count);
    }

    [TestMethod]
    public async Task Lib1742_TestAsync_WithoutAContextOrSteps_Throws()
    {
        CurlLibrary library = await PortRun.CleanedUpLibraryAsync();
        var run = new PortRun(null, 1742);

        await Assert.ThrowsExactlyAsync<ArgumentNullException>(async () => await Lib1742.TestAsync(null!, run.Steps, library, _ => CurlCode.Ok, CancellationToken.None));
        await Assert.ThrowsExactlyAsync<ArgumentNullException>(async () => await Lib1742.TestAsync(run.Context, null!, library, _ => CurlCode.Ok, CancellationToken.None));
    }

    [TestMethod]
    public void SetOnlyWithoutAMethod_NoHandle_Throws()
    {
        Assert.ThrowsExactly<ArgumentNullException>(() => Lib1742.SetOnlyWithoutAMethod(null!));
    }

    [TestMethod]
    public void CheckRefusal_BadFunctionArgument_GoesOnWithoutAMessage()
    {
        var run = new PortRun(null, 1742);

        Assert.IsTrue(Lib1742.CheckRefusal(run.Context, run.Steps, CurlCode.BadFunctionArgument));
        Assert.AreEqual(string.Empty, run.Error.ToString());
    }

    [TestMethod]
    [DataRow(CurlCode.Ok)]
    [DataRow(CurlCode.NotBuiltIn)]
    public void CheckRefusal_AnyOtherAnswer_WritesTheMessageAndFails(CurlCode answer)
    {
        var run = new PortRun(null, 1742);

        Assert.IsFalse(Lib1742.CheckRefusal(run.Context, run.Steps, answer));
        Assert.AreEqual("CURLAUTH_ONLY without a method was accepted\n", run.Error.ToString());
        Assert.AreEqual(LibTestErrorCodes.Failure, run.Steps.Result);
    }

    [TestMethod]
    public void CheckRefusal_NoArguments_Throws()
    {
        var run = new PortRun(null, 1742);

        Assert.ThrowsExactly<ArgumentNullException>(() => Lib1742.CheckRefusal(null!, run.Steps, CurlCode.Ok));
        Assert.ThrowsExactly<ArgumentNullException>(() => Lib1742.CheckRefusal(run.Context, null!, CurlCode.Ok));
    }

    [TestMethod]
    public async Task Lib1744_TransfersTwiceTheSecondTimeOfferingBasicOnly()
    {
        var seen = new List<EasyOptions>();
        var run = new PortRun(Recording(seen, CurlCode.Ok), 1744, "http://x/1744", "127.0.0.1:1080");

        LibTestResult result = await new Lib1744().RunAsync(run.Context, CancellationToken.None);

        Assert.AreEqual(0, result.ExitCode);
        Assert.AreEqual("lib1744", new Lib1744().ProgramName);
        Assert.AreEqual(2, seen.Count);
        AssertSocks5Transfer(seen[0], "http://x/1744", Socks5Authentication.Basic | Socks5Authentication.GssApi);
        AssertSocks5Transfer(seen[1], "http://x/1744", BasicOnly);
        Assert.IsTrue(seen[0].Behaviour.Verbose);
    }

    [TestMethod]
    public async Task Lib1745_TransfersTwiceTheSecondTimeOfferingBasicOnly()
    {
        var seen = new List<EasyOptions>();
        var run = new PortRun(Recording(seen, CurlCode.Ok), 1745, "ftp://x/1745", "127.0.0.1:1080");

        LibTestResult result = await new Lib1745().RunAsync(run.Context, CancellationToken.None);

        Assert.AreEqual(0, result.ExitCode);
        Assert.AreEqual("lib1745", new Lib1745().ProgramName);
        Assert.AreEqual(2, seen.Count);
        AssertSocks5Transfer(seen[0], "ftp://x/1745", Socks5Authentication.Basic | Socks5Authentication.GssApi);
        AssertSocks5Transfer(seen[1], "ftp://x/1745", BasicOnly);
        Assert.IsFalse(seen[0].Behaviour.Verbose);
    }

    [TestMethod]
    public async Task Lib1744_WhenTheFirstTransferFails_ReturnsItsCodeWithoutASecond()
    {
        var seen = new List<EasyOptions>();
        var run = new PortRun(Recording(seen, CurlCode.Proxy), 1744, "http://x/1744", "127.0.0.1:1080");

        LibTestResult result = await new Lib1744().RunAsync(run.Context, CancellationToken.None);

        Assert.AreEqual((int)CurlCode.Proxy, result.ExitCode);
        Assert.AreEqual(1, seen.Count);
    }

    [TestMethod]
    public async Task Lib1745_WhenTheSecondTransferFails_ReturnsItsCode()
    {
        var seen = new List<EasyOptions>();
        int performs = 0;
        var run = new PortRun(
            new FakeCurlEngine { Performing = o => { seen.Add(o); return ++performs == 1 ? CurlCode.Ok : CurlCode.Proxy; } },
            1745,
            "ftp://x/1745",
            "127.0.0.1:1080");

        LibTestResult result = await new Lib1745().RunAsync(run.Context, CancellationToken.None);

        Assert.AreEqual((int)CurlCode.Proxy, result.ExitCode);
        Assert.AreEqual(2, seen.Count);
    }

    [TestMethod]
    public async Task EveryProgram_WithoutAProxyArgument_AnswersMajorBadAtOnce()
    {
        var seen = new List<EasyOptions>();
        var run = new PortRun(Recording(seen, CurlCode.Ok), 1742, "http://x/1742");

        Assert.AreEqual((int)LibTestErrorCodes.MajorBad, (await new Lib1742().RunAsync(run.Context, CancellationToken.None)).ExitCode);
        Assert.AreEqual((int)LibTestErrorCodes.MajorBad, (await new Lib1744().RunAsync(run.Context, CancellationToken.None)).ExitCode);
        Assert.AreEqual((int)LibTestErrorCodes.MajorBad, (await new Lib1745().RunAsync(run.Context, CancellationToken.None)).ExitCode);
        Assert.AreEqual(0, seen.Count);
    }

    [TestMethod]
    public async Task EveryProgram_OnACleanedUpLibrary_StopsAtEasyInit()
    {
        CurlLibrary library = await PortRun.CleanedUpLibraryAsync();
        var run = new PortRun(new FakeCurlEngine(), 1742, "http://x/1742", "127.0.0.1:1080");

        await Lib1742.TestAsync(run.Context, run.Steps, library, Lib1742.SetOnlyWithoutAMethod, CancellationToken.None);
        await Lib1744.TestAsync(run.Context, run.Steps, library, CancellationToken.None);
        await Lib1745.TestAsync(run.Context, run.Steps, library, CancellationToken.None);

        Assert.AreEqual(LibTestErrorCodes.MajorBad, run.Steps.Result);
        Assert.AreEqual(3, run.Error.ToString().Split("curl_easy_init() failed").Length - 1);
    }

    [TestMethod]
    public void TooFewArguments_AndProxyOptions_RejectANullContext()
    {
        Assert.ThrowsExactly<ArgumentNullException>(() => LibSocks5AuthOnly.TooFewArguments(null!));
        Assert.ThrowsExactly<ArgumentNullException>(() => LibSocks5AuthOnly.ProxyOptions(null!));
    }

    private static FakeCurlEngine Recording(List<EasyOptions> seen, CurlCode answer) =>
        new() { Performing = o => { seen.Add(o); return answer; } };

    private static void AssertSocks5Transfer(EasyOptions options, string url, Socks5Authentication methods)
    {
        Assert.AreEqual(url, options.Network.Url);
        Assert.AreEqual("127.0.0.1:1080", options.Proxy.Proxy);
        Assert.AreEqual(ProxyType.Socks5, options.Proxy.ProxyType);
        Assert.AreEqual("silly:person", options.Authentication.ProxyUserPassword);
        Assert.AreEqual(methods, options.Proxy.Socks5Authentication);
    }
}
