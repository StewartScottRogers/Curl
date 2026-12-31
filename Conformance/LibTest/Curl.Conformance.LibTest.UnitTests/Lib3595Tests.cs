using Curl.Api.Codes;
using Libcurl.Global;
using Libcurl.Mime;

namespace Curl.Conformance.LibTest.UnitTests;

[TestClass]
public sealed class Lib3595Tests
{
    [TestMethod]
    public async Task RunAsync_FiftyNestedLevels_AreBuiltAndFreed()
    {
        var builders = new List<FakeMimeBuilder>();
        var engine = new FakeCurlEngine { CreatingMime = () => Track(builders) };
        var run = new PortRun(engine, 3595);

        var handles = new List<CurlMime>();
        await using CurlLibrary library = CurlGlobal.Init(engine);

        await Lib3595.TestAsync(run.Context, run.Steps, library, handles.Add);

        Assert.AreEqual(0, run.Steps.ToLibTestResult().ExitCode);
        Assert.AreEqual(string.Empty, run.Error.ToString());
        Assert.AreEqual("lib3595", new Lib3595().ProgramName);
        Assert.AreEqual(51, builders.Count);
        Assert.IsTrue(builders.Take(50).All(builder => builder.Parts.Count == 1));
        Assert.HasCount(51, handles);
        Assert.IsTrue(handles.All(handle => handle.IsFreed), "freeing the root frees every nested handle");
    }

    [TestMethod]
    public async Task RunAsync_SubpartsTheEngineRefuses_CountEachFailure()
    {
        var engine = new FakeCurlEngine { CreatingMime = () => new FakeMimeBuilder(CurlCode.BadFunctionArgument) };
        var run = new PortRun(engine, 3595);

        LibTestResult result = await new Lib3595().RunAsync(run.Context, CancellationToken.None);

        Assert.AreEqual(50, result.ExitCode);
        StringAssert.Contains(run.Error.ToString(), "curl_mime_subparts failed");
    }

    [TestMethod]
    public async Task TestAsync_NoArguments_Throws()
    {
        var run = new PortRun(null, 3595);
        var library = await PortRun.CleanedUpLibraryAsync();

        await Assert.ThrowsExactlyAsync<ArgumentNullException>(async () => await Lib3595.TestAsync(null!, run.Steps, library));
        await Assert.ThrowsExactlyAsync<ArgumentNullException>(async () => await Lib3595.TestAsync(run.Context, null!, library));
        await Assert.ThrowsExactlyAsync<ArgumentNullException>(async () => await Lib3595.TestAsync(run.Context, run.Steps, null!));
    }

    private static FakeMimeBuilder Track(List<FakeMimeBuilder> builders)
    {
        var builder = new FakeMimeBuilder();
        builders.Add(builder);
        return builder;
    }
}
