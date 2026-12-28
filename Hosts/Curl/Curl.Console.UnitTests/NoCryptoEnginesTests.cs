using System.Text;
using Curl.Core;
using Curl.Engine;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Console;

/// <summary>
/// Pins <c>--engine</c> and <c>--dump-ca-embed</c> end to end as ADR-0151 gives them: <c>--engine list</c>
/// prints no build-time engines and <c>--dump-ca-embed</c> prints nothing, each exiting 0 without a
/// transfer on every platform; a named engine does nothing to a transfer without TLS.
/// </summary>
[TestClass]
public sealed class NoCryptoEnginesTests
{
    private const string Url = "file:///dir/x";

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    private readonly MemoryStream standardOutput = new();
    private readonly MemoryStream standardError = new();
    private readonly MemoryStream standardInput = new();
    private readonly InMemoryFileSystem fileSystem = new();

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task RunAsync_EngineList_PrintsNoEnginesAndTransfersNothing(bool runsOnWindows)
    {
        RecordingProtocolHandler file = RecordingProtocolHandler.WritingPath("file");
        Diagnostics.Arrange("arguments", "-sS --engine list " + Url);
        Diagnostics.Arrange("runsOnWindows", runsOnWindows);

        int exitCode = await Runner(file, runsOnWindows).RunAsync(["-sS", "--engine", "list", Url]);
        string output = Encoding.UTF8.GetString(standardOutput.ToArray());
        Diagnostics.Act("exit code", exitCode);
        Diagnostics.Act("standard output", output.Replace("\r", string.Empty));
        Diagnostics.Act("standard error length", standardError.Length);
        Diagnostics.Act("transfer count", file.Contexts.Count);

        Diagnostics.Assert("exit code", 0, exitCode);
        Assert.AreEqual(0, exitCode);
        Diagnostics.Assert(
            "standard output",
            "Build-time engines:\n  <none>\n",
            output.Replace("\r", string.Empty));
        Assert.AreEqual(
            "Build-time engines:" + Environment.NewLine + "  <none>" + Environment.NewLine,
            Encoding.UTF8.GetString(standardOutput.ToArray()));
        Diagnostics.Assert("standard error length", 0L, standardError.Length);
        Assert.AreEqual(0, standardError.Length);
        Diagnostics.Assert("transfer count", 0, file.Contexts.Count);
        Assert.IsEmpty(file.Contexts);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task RunAsync_DumpCaEmbed_PrintsNothingAndTransfersNothing(bool runsOnWindows)
    {
        RecordingProtocolHandler file = RecordingProtocolHandler.WritingPath("file");

        Diagnostics.Arrange("arguments", "--dump-ca-embed " + Url);
        Diagnostics.Arrange("runsOnWindows", runsOnWindows);

        int exitCode = await Runner(file, runsOnWindows).RunAsync(["--dump-ca-embed", Url]);
        Diagnostics.Act("exit code", exitCode);
        Diagnostics.Act("standard output length", standardOutput.Length);
        Diagnostics.Act("standard error length", standardError.Length);
        Diagnostics.Act("transfer count", file.Contexts.Count);

        Diagnostics.Assert("exit code", 0, exitCode);
        Assert.AreEqual(0, exitCode);
        Diagnostics.Assert("standard output length", 0L, standardOutput.Length);
        Assert.AreEqual(0, standardOutput.Length);
        Diagnostics.Assert("standard error length", 0L, standardError.Length);
        Assert.AreEqual(0, standardError.Length);
        Diagnostics.Assert("transfer count", 0, file.Contexts.Count);
        Assert.IsEmpty(file.Contexts);
    }

    [TestMethod]
    [DataRow("bogus", true)]
    [DataRow("dynamic", true)]
    [DataRow("bogus", false)]
    [DataRow("dynamic", false)]
    public async Task RunAsync_NamedEngineWithoutTls_IsNeverLoaded(string engine, bool runsOnWindows)
    {
        RecordingProtocolHandler file = RecordingProtocolHandler.WritingPath("file");

        Diagnostics.Arrange("engine", engine);
        Diagnostics.Arrange("runsOnWindows", runsOnWindows);

        int exitCode = await Runner(file, runsOnWindows).RunAsync(["-sS", "--engine", engine, Url]);
        Diagnostics.Act("exit code", exitCode);
        Diagnostics.Act("transfer count", file.Contexts.Count);

        Diagnostics.Assert("exit code", 0, exitCode);
        Assert.AreEqual(0, exitCode);
        Diagnostics.Assert("transfer count", 1, file.Contexts.Count);
        Assert.HasCount(1, file.Contexts);
    }
    private CurlCommandRunner Runner(RecordingProtocolHandler handler, bool runsOnWindows) =>
        new(_ => new TransferDispatch(new ProtocolDispatcher([handler])), fileSystem, fileSystem, standardOutput, standardError, standardInput, runsOnWindows);
}
