using System.Text;
using Curl.Core;
using Curl.Engine;
using Curl.Testing;

namespace Curl.Console;

/// <summary>
/// Pins STD-532 (BL-7004) in <see cref="CurlCommandRunner" />: a URL whose <c>-G</c> / <c>--url-query</c> query cannot
/// be set, or whose <c>-T</c> file name cannot be appended, ends the run with exit 3, and under <c>-Z</c> keeps the whole
/// first batch from starting. Measured on curl 8.23.0 Schannel and read in curl 8.24.0's <c>tool_operate.c</c>.
/// </summary>
[TestClass]
public sealed class RejectedUrlEndsTheRunTests
{
    private const string Good = "http://127.0.0.1:20200/e";

    private const string Bad = "http://a b/";

    private const string WriteOut = "[%{exitcode}]";

    private static readonly string QueryLine = "curl: (3) Could not parse the URL, failed to set query" + Environment.NewLine;

    private static readonly string UrlLine = "curl: (3) URL using bad/illegal format or missing URL" + Environment.NewLine;

    private readonly MemoryStream standardOutput = new();

    private readonly MemoryStream standardError = new();

    private readonly InMemoryFileSystem fileSystem = new() { ReadContent = [(byte)'h'] };

    private readonly InMemoryDataFileReader dataFiles = new();

    private readonly RecordingProtocolHandler http = RecordingProtocolHandler.WritingPath("http");

    [TestMethod]
    [DataRow("-G", "-d", "a")]
    [DataRow("--url-query", "a")]
    public async Task RunAsync_QueryRejected_SendsNoLaterUrlAndExits3(params string[] query)
    {
        int exitCode = await RunAsync(["-sS", .. query, Bad, Good, "-o", "x", "-o", "y", "-w", WriteOut]);

        Assert.AreEqual(3, exitCode);
        Assert.AreEqual(QueryLine, Text(standardError));
        Assert.AreEqual("[3]", Text(standardOutput));
        Assert.IsEmpty(http.Contexts);
    }

    [TestMethod]
    public async Task RunAsync_QueryRejected_WritesOutCurlsGenericMessageAndTheNamedOutputFile()
    {
        await RunAsync(["-sS", "--url-query", "a", Bad, "-o", "x", "-w", "[%{errormsg}|%{filename_effective}]"]);

        Assert.AreEqual("[URL using bad/illegal format or missing URL|x]", Text(standardOutput));
    }

    [TestMethod]
    public async Task RunAsync_QueryRejectedWithoutShowError_PrintsNoLine()
    {
        int exitCode = await RunAsync(["-s", "--url-query", "a", Bad]);

        Assert.AreEqual(3, exitCode);
        Assert.AreEqual(string.Empty, Text(standardError));
    }

    [TestMethod]
    [DataRow(Bad, Good, "[3]")]
    [DataRow(Good, Bad, "[3][3]")]
    public async Task RunAsync_QueryRejectedInAParallelFirstBatch_SendsNothing(string first, string second, string written)
    {
        int exitCode = await RunAsync(["-Z", "-sS", "--url-query", "a", first, second, "-o", "x", "-o", "y", "-w", WriteOut]);

        Assert.AreEqual(3, exitCode);
        Assert.AreEqual(QueryLine, Text(standardError));
        Assert.AreEqual(written, Text(standardOutput));
        Assert.IsEmpty(http.Contexts);
    }

    [TestMethod]
    public async Task RunAsync_UploadUrlRejected_SendsNothingOfALaterGroup()
    {
        int exitCode = await RunAsync(["-sS", "-T", "f", Bad, "--next", Good]);

        Assert.AreEqual(3, exitCode);
        Assert.AreEqual(UrlLine, Text(standardError));
        Assert.IsEmpty(http.Contexts);
    }

    [TestMethod]
    public async Task RunAsync_UploadUrlRejectedInAParallelFirstBatch_SendsNothing()
    {
        int exitCode = await RunAsync(["-Z", "-sS", Good, "-w", WriteOut, "--next", "-T", "f", Bad, "-w", WriteOut]);

        Assert.AreEqual(3, exitCode);
        Assert.AreEqual(UrlLine + UrlLine, Text(standardError));
        Assert.AreEqual("[3][3]", Text(standardOutput));
        Assert.IsEmpty(http.Contexts);
    }

    private static string Text(MemoryStream stream) => Encoding.UTF8.GetString(stream.ToArray());

    private Task<int> RunAsync(IReadOnlyList<string> arguments) =>
        new CurlCommandRunner(
            _ => new TransferDispatch(new ProtocolDispatcher([http])),
            fileSystem,
            fileSystem,
            standardOutput,
            standardError,
            new MemoryStream(),
            runsOnWindows: false,
            outputPaths: fileSystem,
            configFileReader: dataFiles,
            readEnvironmentVariable: _ => null).RunAsync(arguments);
}
