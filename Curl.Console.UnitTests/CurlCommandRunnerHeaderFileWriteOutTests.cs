using System.Text;

using Curl.Core;
using Curl.Engine;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Console;

/// <summary>
/// Pins the <c>-w</c> values after a <c>-D</c> file, or another file of a <c>-Z</c> first batch, that cannot be
/// opened, as curl 8.22.0 prints them (measured 2026-11-29, BL-6157).
/// </summary>
[TestClass]
public sealed class CurlCommandRunnerHeaderFileWriteOutTests
{
    private const string Template =
        "x=%{xfer_id} c=%{conn_id} n=%{urlnum} u=[%{url}] ue=[%{url_effective}] s=[%{scheme}] uh=[%{url.host}] "
        + "eh=[%{urle.host}] o=[%{filename_effective}] r=[%{referer}]\n";

    private const string Blank = "u=[] ue=[] s=[] uh=[] eh=[] o=[] r=[]\n";

    private readonly MemoryStream standardOutput = new();

    private readonly MemoryStream standardError = new();

    private readonly InMemoryFileSystem files = new();

    private readonly RecordingProtocolHandler http = new("http", _ => ValueTask.FromResult(TransferResult.Success(0)));

    private string StandardOutputText => Encoding.UTF8.GetString(standardOutput.ToArray()).Replace("\r\n", "\n", StringComparison.Ordinal);

    [TestInitialize]
    public void AddFiles()
    {
        files.UnwritablePaths.Add("nodir/h");
        files.UnreadablePaths.Add("nofile");
        files.DirectoryErrorNumbers["full"] = 28;
    }

    [TestMethod]
    [DataRow(new[] { "-D", "nodir/h" }, DisplayName = "serial")]
    [DataRow(new[] { "-Z", "-D", "nodir/h" }, DisplayName = "-Z")]
    [DataRow(new[] { "--create-dirs", "-D", "full/h" }, DisplayName = "--create-dirs")]
    [DataRow(new[] { "-G", "-d", "a=b", "-D", "nodir/h" }, DisplayName = "-G query")]
    public async Task RunAsync_HeaderFileCannotBeOpened_WriteOutHasNoUrlNumberOrConnection(string[] options)
    {
        int exitCode = await RunAsync(["-s", "-w", Template, "-o", "out", "-e", "ref", .. options, "http://h.test/a"]);

        Assert.AreEqual(23, exitCode);
        Assert.AreEqual("x=-1 c=-1 n=0 " + Blank, StandardOutputText);
    }

    [TestMethod]
    public async Task RunAsync_SecondTransferCannotOpenItsHeaderFile_OnlyThatOneIsBlank()
    {
        await RunAsync(["-s", "-w", Template, "http://h.test/1", "--next", "-s", "-w", Template, "-D", "nodir/h", "http://h.test/2"]);

        Assert.AreEqual(
            "x=0 c=0 n=0 u=[http://h.test/1] ue=[http://h.test/1] s=[http] uh=[h.test] eh=[h.test] o=[] r=[]\n"
            + "x=-1 c=-1 n=1 " + Blank,
            StandardOutputText);
    }

    [TestMethod]
    public async Task RunAsync_HeaderFileAbandonsTheFirstBatch_OtherTransfersKeepNumberUrlAndOutputName()
    {
        await RunAsync(
            ["-Z", "-s", "-w", Template, "-o", "out", "-e", "ref", "http://h.test/1", "--next", "-s", "-w", Template, "-D", "nodir/h", "http://h.test/2"]);

        Assert.AreEqual(
            "x=0 c=-1 n=0 u=[http://h.test/1] ue=[http://h.test/1] s=[] uh=[h.test] eh=[h.test] o=[out] r=[]\n"
            + "x=-1 c=-1 n=1 " + Blank,
            StandardOutputText);
    }

    [TestMethod]
    [DataRow("-T", "nofile", DisplayName = "-T")]
    [DataRow("-F", "a=@nofile", DisplayName = "-F")]
    public async Task RunAsync_UnopenedUploadAbandonsTheFirstBatch_OtherTransfersPrintNoReferer(string option, string value)
    {
        await RunAsync(
            ["-Z", "-s", "-w", Template, "-e", "ref", "http://h.test/1", "--next", "-s", option, value, "http://h.test/2"]);

        Assert.AreEqual(
            "x=0 c=-1 n=0 u=[http://h.test/1] ue=[http://h.test/1] s=[] uh=[h.test] eh=[h.test] o=[] r=[]\n",
            StandardOutputText);
    }

    [TestMethod]
    public async Task RunAsync_HeaderFileCannotBeOpened_JsonPrintsNullUrlAndScheme()
    {
        await RunAsync(["-s", "-w", "%{json}", "-D", "nodir/h", "http://h.test/a"]);

        Assert.Contains("\"conn_id\":-1,", StandardOutputText, StringComparison.Ordinal);
        Assert.Contains("\"scheme\":null,", StandardOutputText, StringComparison.Ordinal);
        Assert.Contains("\"url\":null,", StandardOutputText, StringComparison.Ordinal);
        Assert.Contains("\"url_effective\":\"\",", StandardOutputText, StringComparison.Ordinal);
    }

    private Task<int> RunAsync(string[] arguments) =>
        new CurlCommandRunner(
                _ => new TransferDispatch(new ProtocolDispatcher([http])),
                files,
                files,
                standardOutput,
                standardError,
                new MemoryStream(),
                runsOnWindows: true,
                outputPaths: files)
            .RunAsync(arguments);
}
