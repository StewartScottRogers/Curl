using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Plugin;

/// <summary>EXT-293: the helper protocol cannot ask for part of a resource, so <c>-r</c> and <c>-C</c> are refused before a helper runs.</summary>
[TestClass]
public sealed class FitnessExt293Tests
{
    private static readonly IReadOnlyDictionary<string, string> Programs = new Dictionary<string, string> { ["demo"] = "/bin/curl-proto-demo" };

    [TestMethod]
    public async Task Execute_WithAResumeOrARange_FailsWithExit4NamingTheOptionAndStartsNothing()
    {
        (TransferContext Context, string Option)[] partial =
        [
            (new() { Url = CurlUrl.Parse(Address), Output = new MemoryStream(), ResumeFrom = 2 }, "-C/--continue-at"),
            (new() { Url = CurlUrl.Parse(Address), Output = new MemoryStream(), ResumeUploadFromUnknownOffset = true }, "-C/--continue-at"),
            (new() { Url = CurlUrl.Parse(Address), Output = new MemoryStream(), Range = ByteRange.Bounded(0, 1) }, "-r/--range"),
            (new() { Url = CurlUrl.Parse(Address), Output = new MemoryStream(), RangeText = "0-1" }, "-r/--range"),
        ];

        foreach (var (context, option) in partial)
        {
            ScriptedHelperProcessStarter starter = new(new ScriptedHelperProcess("get\n\nok\nBODY"));
            var result = await new HelperProtocolHandler(Programs, starter).ExecuteAsync(context);

            Assert.AreEqual(CurlExitCode.NotBuiltIn, result.ExitCode);
            StringAssert.Contains(result.ErrorMessage, option);
            Assert.IsNull(starter.StartedProgram);
            Assert.AreEqual(0, context.Output.Length);
        }
    }

    [TestMethod]
    public async Task Execute_WithAResumeFromOffsetZero_TransfersTheWholeResource()
    {
        ScriptedHelperProcessStarter starter = new(new ScriptedHelperProcess("get\n\nok\nBODY"));

        var result = await new HelperProtocolHandler(Programs, starter).ExecuteAsync(new TransferContext { Url = CurlUrl.Parse(Address), Output = new MemoryStream(), ResumeFrom = 0 });

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
    }

    private const string Address = "demo://host/x";
}
