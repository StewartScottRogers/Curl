using Curl.Api.Codes;
using Curl.Api.EngineContracts.Mime;
using Curl.Api.Options;
using Libcurl.Global;

namespace Curl.Conformance.LibTest.UnitTests;

[TestClass]
public sealed class Lib1616To2924Tests
{
    private static readonly string[] Lib1616Arguments = ["http://test.remote.example.com/16160001", "127.0.0.1", "8990", "1616"];

    [TestMethod]
    public async Task Lib1616_FivePerforms_GoThroughTheProxyThenDirectThenTunneled()
    {
        var performed = new List<(string? Url, bool Tunnel, string? Proxy, string? NoProxy)>();
        var engine = new FakeCurlEngine { Performing = options => Record(performed, options) };
        var run = new PortRun(engine, 1616, Lib1616Arguments);

        LibTestResult result = await new Lib1616().RunAsync(run.Context, CancellationToken.None);

        Assert.AreEqual(0, result.ExitCode);
        Assert.AreEqual("lib1616", new Lib1616().ProgramName);
        CollectionAssert.AreEqual(
            new (string?, bool, string?, string?)[]
            {
                ("http://test.remote.example.com/16160001", false, "http://127.0.0.1:8990", "127.0.0.1"),
                ("http://127.0.0.1:8990/16160002", false, "http://127.0.0.1:8990", "127.0.0.1"),
                ("http://test.remote.example.com/16160001", false, "http://127.0.0.1:8990", "127.0.0.1"),
                ("http://test.remote.example.com:8990/16160004", true, "http://127.0.0.1:8990", "127.0.0.1"),
                ("http://test.remote.example.com/16160001", false, "http://127.0.0.1:8990", "127.0.0.1"),
            },
            performed);
    }

    [TestMethod]
    [DataRow(1)]
    [DataRow(2)]
    [DataRow(3)]
    [DataRow(4)]
    [DataRow(5)]
    public async Task Lib1616_FailingPerform_EndsThere(int failing)
    {
        int performs = 0;
        var engine = new FakeCurlEngine { Performing = _ => ++performs == failing ? CurlCode.CouldntConnect : CurlCode.Ok };
        var run = new PortRun(engine, 1616, Lib1616Arguments);

        LibTestResult result = await new Lib1616().RunAsync(run.Context, CancellationToken.None);

        Assert.AreEqual(failing, performs);
        Assert.AreEqual((int)CurlCode.CouldntConnect, result.ExitCode);
    }

    [TestMethod]
    public async Task Lib1616_FewerThanFourArguments_ReturnsMajorBad()
    {
        var run = new PortRun(new FakeCurlEngine(), 1616, "http://x/", "127.0.0.1", "8990");

        LibTestResult result = await new Lib1616().RunAsync(run.Context, CancellationToken.None);

        Assert.AreEqual((int)LibTestErrorCodes.MajorBad, result.ExitCode);
        Assert.ThrowsExactly<ArgumentNullException>(() => _ = new Lib1616().RunAsync(null!, CancellationToken.None));
    }

    [TestMethod]
    public async Task Lib1616_OnACleanedUpLibraryOrWithoutContextOrSteps_StopsOrThrows()
    {
        CurlLibrary library = await PortRun.CleanedUpLibraryAsync();
        var run = new PortRun(new FakeCurlEngine(), 1616, Lib1616Arguments);

        await Lib1616.TestAsync(run.Context, run.Steps, library, CancellationToken.None);

        Assert.AreEqual("curl_easy_init() failed\n", run.Error.ToString());
        await Assert.ThrowsExactlyAsync<ArgumentNullException>(async () => await Lib1616.TestAsync(null!, run.Steps, library, CancellationToken.None));
        await Assert.ThrowsExactlyAsync<ArgumentNullException>(async () => await Lib1616.TestAsync(run.Context, null!, library, CancellationToken.None));
    }

    [TestMethod]
    public async Task Lib1791_BlankCopyPostFieldsThenDuphandle_CleansUpBothHandles()
    {
        var engine = new FakeCurlEngine();
        var run = new PortRun(engine, 1791, "localhost");

        LibTestResult result = await new Lib1791().RunAsync(run.Context, CancellationToken.None);

        Assert.AreEqual(0, result.ExitCode);
        Assert.AreEqual(2, engine.DisposedEasyCount);
        Assert.AreEqual("lib1791", new Lib1791().ProgramName);
    }

    [TestMethod]
    public async Task Lib1791_OnACleanedUpLibraryOrWithoutSteps_StopsOrThrows()
    {
        CurlLibrary library = await PortRun.CleanedUpLibraryAsync();
        var run = new PortRun(new FakeCurlEngine(), 1791, "localhost");

        await Lib1791.TestAsync(run.Steps, library);

        Assert.AreEqual("curl_easy_init() failed\n", run.Error.ToString());
        await Assert.ThrowsExactlyAsync<ArgumentNullException>(async () => await Lib1791.TestAsync(null!, library));
    }

    [TestMethod]
    public async Task Lib2270_BothResumesRefused_Passes()
    {
        var engine = RefusingResumeEngine();
        var run = new PortRun(engine, 2270, "http://127.0.0.1:8990/2270");

        LibTestResult result = await new Lib2270().RunAsync(run.Context, CancellationToken.None);

        Assert.AreEqual(0, result.ExitCode);
        Assert.AreEqual(string.Empty, run.Error.ToString());
        Assert.AreEqual("lib2270", new Lib2270().ProgramName);
    }

    [TestMethod]
    public async Task Lib2270_PerformsWithTheMimeThenTheFormAndTheirOffsets()
    {
        var offsets = new List<(long Offset, bool Mime, bool Form)>();
        var engine = new FakeCurlEngine
        {
            CreatingMime = () => new FakeMimeBuilder(),
            CreatingForm = () => new FakeFormBuilder(),
            Performing = options =>
            {
                offsets.Add((options.Transfer.ResumeFrom, options.Http.MimePost is not null, options.Http.HttpPost is not null));
                return CurlCode.BadFunctionArgument;
            },
        };
        var run = new PortRun(engine, 2270, "http://127.0.0.1:8990/2270");

        await new Lib2270().RunAsync(run.Context, CancellationToken.None);

        CollectionAssert.AreEqual(new (long, bool, bool)[] { (1, true, false), (-1, false, true) }, offsets);
    }

    [TestMethod]
    public async Task Lib2270_MimeResumeNotRefused_ReportsItAndFails()
    {
        var engine = new FakeCurlEngine { CreatingMime = () => new FakeMimeBuilder(), CreatingForm = () => new FakeFormBuilder() };
        var run = new PortRun(engine, 2270, "http://127.0.0.1:8990/2270");

        LibTestResult result = await new Lib2270().RunAsync(run.Context, CancellationToken.None);

        Assert.AreEqual("MIME resume returned 0, expected 43\n", run.Error.ToString());
        Assert.AreEqual((int)LibTestErrorCodes.Failure, result.ExitCode);
    }

    [TestMethod]
    public async Task Lib2270_FormResumeNotRefused_ReportsItAndFails()
    {
        int performs = 0;
        var engine = new FakeCurlEngine
        {
            CreatingMime = () => new FakeMimeBuilder(),
            CreatingForm = () => new FakeFormBuilder(),
            Performing = _ => ++performs == 1 ? CurlCode.BadFunctionArgument : CurlCode.Ok,
        };
        var run = new PortRun(engine, 2270, "http://127.0.0.1:8990/2270");

        LibTestResult result = await new Lib2270().RunAsync(run.Context, CancellationToken.None);

        Assert.AreEqual("form resume returned 0, expected 43\n", run.Error.ToString());
        Assert.AreEqual((int)LibTestErrorCodes.Failure, result.ExitCode);
    }

    [TestMethod]
    public async Task Lib2270_FormAddFails_ReportsItAndFails()
    {
        var engine = new FakeCurlEngine
        {
            CreatingMime = () => new FakeMimeBuilder(),
            CreatingForm = () => new FakeFormBuilder { AddResult = CurlFormAddCode.Memory },
            Performing = _ => CurlCode.BadFunctionArgument,
        };
        var run = new PortRun(engine, 2270, "http://127.0.0.1:8990/2270");

        LibTestResult result = await new Lib2270().RunAsync(run.Context, CancellationToken.None);

        Assert.AreEqual($"curl_formadd() failed with code {(int)CurlFormAddCode.Memory}\n", run.Error.ToString());
        Assert.AreEqual((int)LibTestErrorCodes.Failure, result.ExitCode);
    }

    [TestMethod]
    public async Task Lib2270_MimePartCallFails_EndsWithItsCodeBeforeAnyTransfer()
    {
        int performs = 0;
        var engine = new FakeCurlEngine { CreatingMime = () => new FakeMimeBuilder(CurlCode.OutOfMemory), Performing = _ => { performs++; return CurlCode.Ok; } };
        var run = new PortRun(engine, 2270, "http://127.0.0.1:8990/2270");

        LibTestResult result = await new Lib2270().RunAsync(run.Context, CancellationToken.None);

        Assert.AreEqual(0, performs);
        Assert.AreEqual((int)CurlCode.OutOfMemory, result.ExitCode);
    }

    [TestMethod]
    public async Task Lib2270_OnACleanedUpLibraryOrWithoutContextOrSteps_StopsOrThrows()
    {
        CurlLibrary library = await PortRun.CleanedUpLibraryAsync();
        var run = new PortRun(new FakeCurlEngine(), 2270, "http://x/");

        await Lib2270.TestAsync(run.Context, run.Steps, library, CancellationToken.None);

        Assert.AreEqual("curl_easy_init() failed\n", run.Error.ToString());
        Assert.AreEqual(LibTestErrorCodes.MajorBad, run.Steps.Result);
        await Assert.ThrowsExactlyAsync<ArgumentNullException>(async () => await Lib2270.TestAsync(null!, run.Steps, library, CancellationToken.None));
        await Assert.ThrowsExactlyAsync<ArgumentNullException>(async () => await Lib2270.TestAsync(run.Context, null!, library, CancellationToken.None));
    }

    [TestMethod]
    public async Task Lib2924_TransfersWithHeadersAndWithoutTransferDecoding()
    {
        var seen = new List<(string? Url, bool Header, bool Decoding)>();
        var engine = new FakeCurlEngine { Performing = options => Record(seen, options) };
        var run = new PortRun(engine, 2924, "http://127.0.0.1:8990/2924");

        LibTestResult result = await new Lib2924().RunAsync(run.Context, CancellationToken.None);

        Assert.AreEqual(0, result.ExitCode);
        Assert.AreEqual("lib2924", new Lib2924().ProgramName);
        CollectionAssert.AreEqual(new (string?, bool, bool)[] { ("http://127.0.0.1:8990/2924", true, false) }, seen);
    }

    [TestMethod]
    public async Task Lib2924_FailingPerform_IsTheResult()
    {
        var run = new PortRun(new FakeCurlEngine { PerformResult = CurlCode.CouldntConnect }, 2924, "http://127.0.0.1:8990/2924");

        LibTestResult result = await new Lib2924().RunAsync(run.Context, CancellationToken.None);

        Assert.AreEqual((int)CurlCode.CouldntConnect, result.ExitCode);
    }

    [TestMethod]
    public async Task Lib2924_OnACleanedUpLibraryOrWithoutContextOrSteps_StopsOrThrows()
    {
        CurlLibrary library = await PortRun.CleanedUpLibraryAsync();
        var run = new PortRun(new FakeCurlEngine(), 2924, "http://x/");

        await Lib2924.TestAsync(run.Context, run.Steps, library, CancellationToken.None);

        Assert.AreEqual(LibTestErrorCodes.EasyInit, run.Steps.Result);
        await Assert.ThrowsExactlyAsync<ArgumentNullException>(async () => await Lib2924.TestAsync(null!, run.Steps, library, CancellationToken.None));
        await Assert.ThrowsExactlyAsync<ArgumentNullException>(async () => await Lib2924.TestAsync(run.Context, null!, library, CancellationToken.None));
        Assert.ThrowsExactly<ArgumentNullException>(() => _ = new Lib2924().RunAsync(null!, CancellationToken.None));
    }

    private static FakeCurlEngine RefusingResumeEngine()
    {
        return new FakeCurlEngine { CreatingMime = () => new FakeMimeBuilder(), CreatingForm = () => new FakeFormBuilder(), Performing = _ => CurlCode.BadFunctionArgument };
    }

    private static CurlCode Record(List<(string? Url, bool Tunnel, string? Proxy, string? NoProxy)> performed, EasyOptions options)
    {
        performed.Add((options.Network.Url, options.Proxy.HttpProxyTunnel, options.Proxy.Proxy, options.Proxy.NoProxy));
        return CurlCode.Ok;
    }

    private static CurlCode Record(List<(string? Url, bool Header, bool Decoding)> performed, EasyOptions options)
    {
        performed.Add((options.Network.Url, options.Behaviour.IncludeHeader, options.Http.HttpTransferDecoding));
        return CurlCode.Ok;
    }
}
