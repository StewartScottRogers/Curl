using System.Text;
using Curl.Core;
using Curl.Engine;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Console;

/// <summary>
/// Pins that a <c>-Z</c> run draws its progress meter's first lines after the failure lines of the transfers that
/// fail at once, as curl 8.22.0 does (measured 2026-11-29, BL-6172 Notes, BL-6183).
/// </summary>
[TestClass]
public sealed class CurlCommandRunnerParallelMeterFirstDrawTests
{
    private const string Base = "http://127.0.0.1:18683/";

    private const string NoUrlSetLine = "curl: (3) No URL set";

    private const string MeterHeader = "DL% UL%";

    private readonly MemoryStream standardOutput = new();
    private readonly MemoryStream standardError = new();
    private readonly InMemoryFileSystem files = new();

    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public async Task RunAsync_ParallelTransfersWithNoUrl_WritesTheirFailureLinesBeforeTheMeterHeader()
    {
        files.UnwritablePaths.Add("nodir/x");
        CurlCommandRunner runner = new(
            _ => new TransferDispatch(new ProtocolDispatcher([RecordingProtocolHandler.WritingPath("http")])),
            files,
            files,
            standardOutput,
            standardError,
            new MemoryStream(),
            writesProgressMeter: true,
            runsOnWindows: false,
            outputPaths: files);

        int exitCode = await runner.RunAsync([
            "-Z", "--etag-save", "nodir/x", Base + "{a,a2}",
            "--next", "-o", "o", Base + "b",
            "--next", Base + "d"]).WaitAsync(TimeSpan.FromSeconds(30), TestContext.CancellationToken);

        string text = Encoding.UTF8.GetString(standardError.ToArray()).Replace("\r\n", "\n", StringComparison.Ordinal);
        int lastFailure = text.LastIndexOf(NoUrlSetLine, StringComparison.Ordinal);
        Assert.AreEqual(3, exitCode);
        Assert.AreEqual(2, text.Split(NoUrlSetLine).Length - 1);
        Assert.IsLessThan(text.IndexOf(MeterHeader, StringComparison.Ordinal), lastFailure);
    }
}
