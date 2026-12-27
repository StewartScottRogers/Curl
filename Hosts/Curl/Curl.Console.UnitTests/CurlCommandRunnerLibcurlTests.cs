using System.Globalization;
using System.Text;
using Curl.Cli;
using Curl.Core;
using Curl.Core.Multipart;
using Curl.Engine;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Console;

/// <summary>
/// Pins <c>--libcurl</c> through the runner against curl 8.21.0 (mingw, Schannel) measured on 2026-10-01
/// (BL-652 Notes): the transfers still run, the source follows their output on standard output for
/// <c>-</c>, a file gets it in CR LF on Windows and LF elsewhere, and a file that cannot be opened gets
/// curl's warning unless <c>-s</c> was given.
/// </summary>
[TestClass]
public sealed class CurlCommandRunnerLibcurlTests
{
    private const string SourceFile = "out.c";

    private const string Url = "http://localhost:47652/";

    private const string SourceEndWithoutPerform = "  curl_easy_cleanup(curl);\n  curl = NULL;\n\n  return (int)result;\n}\n/**** End of sample code ****/\n";

    private readonly MemoryStream standardOutput = new();
    private readonly MemoryStream standardError = new();
    private readonly InMemoryFileSystem files = new();

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    private string StandardOutputText => Encoding.Latin1.GetString(standardOutput.ToArray());

    private string StandardErrorText => Encoding.Latin1.GetString(standardError.ToArray());

    [TestMethod]
    public async Task RunAsync_LibcurlToStandardOutput_WritesTheSourceAfterTheTransfersBody()
    {
        int exitCode = await RunAsync(["-s", "--libcurl", "-", Url]);

        string expectedStandardOutput = "hello" + ExpectedSource();
        Diagnostics.Assert("exit code", 0, exitCode);
        Diagnostics.Diff("stdout", Lf(expectedStandardOutput), Lf(StandardOutputText));
        Assert.AreEqual(0, exitCode);
        Assert.AreEqual(expectedStandardOutput, StandardOutputText);
    }

    [TestMethod]
    public async Task RunAsync_LibcurlToAFileOnWindows_WritesItInCrLfAndPerformsTheTransfer()
    {
        int exitCode = await RunAsync(["-s", "--libcurl", SourceFile, Url]);

        string expectedSource = ExpectedSource().Replace("\n", "\r\n", StringComparison.Ordinal);
        Diagnostics.Assert("exit code", 0, exitCode);
        Diagnostics.Diff("stdout", "hello", StandardOutputText);
        Diagnostics.Assert("out.c CR LF count", CountCrLf(expectedSource), CountCrLf(WrittenSource()));
        Diagnostics.Diff("out.c", Lf(expectedSource), Lf(WrittenSource()));
        Assert.AreEqual(0, exitCode);
        Assert.AreEqual("hello", StandardOutputText);
        Assert.AreEqual(expectedSource, WrittenSource());
    }

    [TestMethod]
    public async Task RunAsync_LibcurlToAFileOffWindows_WritesItInLineFeeds()
    {
        int exitCode = await RunAsync(["-s", "--libcurl", SourceFile, Url], runsOnWindows: false);

        Diagnostics.Assert("exit code", 0, exitCode);
        Diagnostics.Assert("out.c CR LF count", 0, CountCrLf(WrittenSource()));
        Diagnostics.Diff("out.c", ExpectedSource(runsOnWindows: false), WrittenSource());
        Assert.AreEqual(0, exitCode);
        Assert.AreEqual(ExpectedSource(runsOnWindows: false), WrittenSource());
    }

    [TestMethod]
    public async Task RunAsync_FileThatCannotBeOpened_WarnsAsCurlDoes()
    {
        files.UnwritablePaths.Add(SourceFile);
        Diagnostics.Arrange("unwritable path", SourceFile);

        int exitCode = await RunAsync(["--no-progress-meter", "--libcurl", SourceFile, Url]);

        string expectedWarning = "Warning: Failed to open out.c to write libcurl code" + Environment.NewLine;
        Diagnostics.Assert("exit code", 0, exitCode);
        Diagnostics.Assert("stderr contains the warning", true, StandardErrorText.Contains(expectedWarning, StringComparison.Ordinal));
        Diagnostics.Assert("out.c written", false, files.Written.ContainsKey(SourceFile));
        Assert.AreEqual(0, exitCode);
        Assert.Contains(expectedWarning, StandardErrorText);
        Assert.IsFalse(files.Written.ContainsKey(SourceFile));
    }

    [TestMethod]
    public async Task RunAsync_FileThatCannotBeOpenedUnderSilent_SaysNothing()
    {
        files.UnwritablePaths.Add(SourceFile);
        Diagnostics.Arrange("unwritable path", SourceFile);

        int exitCode = await RunAsync(["-s", "--libcurl", SourceFile, Url]);

        Diagnostics.Assert("exit code", 0, exitCode);
        Diagnostics.Diff("stderr", string.Empty, Lf(StandardErrorText));
        Assert.AreEqual(0, exitCode);
        Assert.AreEqual(string.Empty, StandardErrorText);
    }

    [TestMethod]
    public async Task RunAsync_WithoutLibcurl_WritesNoSource()
    {
        int exitCode = await RunAsync(["-s", Url]);

        Diagnostics.Assert("exit code", 0, exitCode);
        Diagnostics.Diff("stdout", "hello", StandardOutputText);
        Diagnostics.Assert("files written", 0, files.Written.Count);
        Assert.AreEqual(0, exitCode);
        Assert.AreEqual("hello", StandardOutputText);
        Assert.IsEmpty(files.Written);
    }

    [TestMethod]
    public async Task RunAsync_LibcurlWithAnUploadFile_WritesItsUrlUploadAndSize()
    {
        files.ExistingContent["up.txt"] = Encoding.ASCII.GetBytes("abcde");
        Diagnostics.Arrange("existing up.txt", "abcde");

        await RunAsync(["-s", "--libcurl", "-", "-T", "up.txt", Url]);

        // curl 8.22.0's order: the URL, CURLOPT_NOPROGRESS, then the headers' CURLOPT_USERAGENT before the
        // transfer's CURLOPT_UPLOAD, and the size last.
        string expectedUrlLines =
            "  curl_easy_setopt(curl, CURLOPT_URL, \"http://localhost:47652/up.txt\");\n  curl_easy_setopt(curl, CURLOPT_NOPROGRESS, 1L);\n  curl_easy_setopt(curl, CURLOPT_USERAGENT, \"curl/";
        string expectedUploadLines = "\");\n  curl_easy_setopt(curl, CURLOPT_UPLOAD, 1L);\n  curl_easy_setopt(curl, CURLOPT_MAXREDIRS, 50L);\n";
        string expectedSizeLines = "  curl_easy_setopt(curl, CURLOPT_INFILESIZE_LARGE, (curl_off_t)5);\n\n  /* Here is a list";
        Diagnostics.Assert("stdout contains the URL lines", true, StandardOutputText.Contains(expectedUrlLines, StringComparison.Ordinal));
        Diagnostics.Assert("stdout contains the upload lines", true, StandardOutputText.Contains(expectedUploadLines, StringComparison.Ordinal));
        Diagnostics.Assert("stdout contains the size line", true, StandardOutputText.Contains(expectedSizeLines, StringComparison.Ordinal));
        Assert.Contains(expectedUrlLines, StandardOutputText);
        Assert.Contains(expectedUploadLines, StandardOutputText);
        Assert.Contains(expectedSizeLines, StandardOutputText);
    }

    [TestMethod]
    public async Task RunAsync_LibcurlWithAnUploadFileThatCannotBeOpened_WritesNoSize()
    {
        files.UnreadablePaths.Add("up.txt");
        Diagnostics.Arrange("unreadable path", "up.txt");

        await RunAsync(["-s", "--libcurl", "-", "-T", "up.txt", Url]);

        string expectedUploadLine = "  curl_easy_setopt(curl, CURLOPT_UPLOAD, 1L);\n";
        Diagnostics.Assert("stdout contains the upload line", true, StandardOutputText.Contains(expectedUploadLine, StringComparison.Ordinal));
        Diagnostics.Assert("stdout contains INFILESIZE", false, StandardOutputText.Contains("INFILESIZE", StringComparison.Ordinal));
        Assert.Contains(expectedUploadLine, StandardOutputText);
        Assert.DoesNotContain("INFILESIZE", StandardOutputText);
    }

    [TestMethod]
    public async Task RunAsync_LibcurlWithEtagCompare_AddsTheFilesHeader()
    {
        files.ExistingContent["etag.txt"] = Encoding.ASCII.GetBytes("\"x\"\r\nsecond\n");
        Diagnostics.Arrange("existing etag.txt", "\"x\"\\r\\nsecond\\n");

        await RunAsync(["-s", "--libcurl", "-", "--etag-compare", "etag.txt", Url]);

        string expectedHeaderLine = "  slist1 = curl_slist_append(slist1, \"If-None-Match: \\\"x\\\"second\");\n";
        Diagnostics.Assert("stdout contains the If-None-Match line", true, StandardOutputText.Contains(expectedHeaderLine, StringComparison.Ordinal));
        Assert.Contains(expectedHeaderLine, StandardOutputText);
    }

    [TestMethod]
    public async Task RunAsync_LibcurlResumingTheOutputFile_WritesItsSize()
    {
        files.ExistingContent["out.bin"] = Encoding.ASCII.GetBytes("1234567");
        Diagnostics.Arrange("existing out.bin", "1234567");

        await RunAsync(["-s", "--libcurl", "-", "-C", "-", "-o", "out.bin", Url]);

        string expectedResumeLine = "  curl_easy_setopt(curl, CURLOPT_RESUME_FROM_LARGE, (curl_off_t)7);\n";
        Diagnostics.Assert("stdout contains the resume line", true, Lf(StandardOutputText).Contains(expectedResumeLine, StringComparison.Ordinal));
        Assert.Contains(expectedResumeLine, Lf(StandardOutputText));
    }

    [TestMethod]
    [DataRow("f=@nofile.txt")]
    [DataRow("f=<nofile.txt")]
    [DataRow("f=x;encoder=bogus")]
    public async Task RunAsync_LibcurlWithAFormThatCannotBeBuilt_StopsTheSourceBeforeTheMimeCalls(string part)
    {
        files.UnreadablePaths.Add("nofile.txt");
        Diagnostics.Arrange("unreadable path", "nofile.txt");

        await RunAsync(["-s", "--libcurl", "-", "-F", part, Url]);

        string source = Lf(StandardOutputText);
        string expectedEnd = "  curl_easy_setopt(curl, CURLOPT_USERAGENT, \"curl/8.24.0\");\n" + SourceEndWithoutPerform;
        Diagnostics.Assert("source ends with", true, source.EndsWith(expectedEnd, StringComparison.Ordinal));
        Diagnostics.Assert("source mentions mime", false, source.Contains("mime", StringComparison.Ordinal));
        Assert.EndsWith(expectedEnd, source);
        Assert.DoesNotContain("mime", source);
    }

    [TestMethod]
    public async Task RunAsync_LibcurlWithAnUploadFileThatCannotBeOpened_WritesTheOptionsWithoutPerform()
    {
        files.UnreadablePaths.Add("nofile.txt");
        Diagnostics.Arrange("unreadable path", "nofile.txt");

        int exitCode = await RunAsync(["-s", "--libcurl", "-", "-T", "nofile.txt", Url]);

        string source = Lf(StandardOutputText);
        string expectedEnd = "  curl_easy_setopt(curl, CURLOPT_TCP_KEEPALIVE, 1L);\n" + SourceEndWithoutPerform;
        Diagnostics.Assert("exit code", 26, exitCode);
        Diagnostics.Assert("source ends with", true, source.EndsWith(expectedEnd, StringComparison.Ordinal));
        Diagnostics.Assert("source performs", false, source.Contains("curl_easy_perform", StringComparison.Ordinal));
        Assert.AreEqual(26, exitCode);
        Assert.EndsWith(expectedEnd, source);
        Assert.DoesNotContain("curl_easy_perform", source);
    }

    [TestMethod]
    [DataRow("-D|blocked|" + Url, 23)]
    [DataRow("--etag-save|blocked|" + Url, 26)]
    [DataRow("-C|5|-o|blocked|" + Url, 23)]
    [DataRow("-g|-T|up.txt|http://[/", 3)]
    public async Task RunAsync_LibcurlWithATransferThatEndsBeforeLibcurlIsSetUp_WritesNoOptionOfIt(string arguments, int expectedExitCode)
    {
        files.UnwritablePaths.Add("blocked");

        int exitCode = await RunAsync(["-s", "--libcurl", "-", .. arguments.Split('|')]);

        string source = Lf(StandardOutputText);
        string expectedEnd = "  curl = curl_easy_init();\n" + SourceEndWithoutPerform;
        Diagnostics.Assert("exit code", expectedExitCode, exitCode);
        Diagnostics.Assert("source ends with", true, source.EndsWith(expectedEnd, StringComparison.Ordinal));
        Assert.AreEqual(expectedExitCode, exitCode);
        Assert.EndsWith(expectedEnd, source);
    }

    [TestMethod]
    public async Task RunAsync_LibcurlInParallelWithAnUploadFileThatCannotBeOpened_WritesTheOptionsWithoutPerform()
    {
        files.UnreadablePaths.Add("nofile.txt");
        Diagnostics.Arrange("unreadable path", "nofile.txt");

        int exitCode = await RunAsync(["-s", "--libcurl", "-", "-Z", "-T", "nofile.txt", Url]);

        string source = Lf(StandardOutputText);
        string expectedEnd = "  curl_easy_setopt(curl, CURLOPT_TCP_KEEPALIVE, 1L);\n" + SourceEndWithoutPerform;
        Diagnostics.Assert("exit code", 26, exitCode);
        Diagnostics.Assert("source ends with", true, source.EndsWith(expectedEnd, StringComparison.Ordinal));
        Assert.AreEqual(26, exitCode);
        Assert.EndsWith(expectedEnd, source);
        Assert.Contains("  curl_easy_setopt(curl, CURLOPT_UPLOAD, 1L);\n", source);
        Assert.DoesNotContain("INFILESIZE", source);
        Assert.DoesNotContain("curl_easy_perform", source);
    }

    [TestMethod]
    public async Task RunAsync_LibcurlInParallelWithAFormFileThatCannotBeOpened_StopsTheSourceBeforeTheMimeCalls()
    {
        files.UnreadablePaths.Add("nofile.txt");
        Diagnostics.Arrange("unreadable path", "nofile.txt");

        int exitCode = await RunAsync(["-s", "--libcurl", "-", "-Z", "-F", "f=@nofile.txt", Url]);

        string source = Lf(StandardOutputText);
        string expectedEnd = "  curl_easy_setopt(curl, CURLOPT_USERAGENT, \"curl/8.24.0\");\n" + SourceEndWithoutPerform;
        Diagnostics.Assert("exit code", 26, exitCode);
        Diagnostics.Assert("source ends with", true, source.EndsWith(expectedEnd, StringComparison.Ordinal));
        Assert.AreEqual(26, exitCode);
        Assert.EndsWith(expectedEnd, source);
        Assert.Contains($"  curl_easy_setopt(curl, CURLOPT_URL, \"{Url}\");\n", source);
        Assert.DoesNotContain("mime", source);
    }

    [TestMethod]
    [DataRow("50", "up.txt", true)]
    [DataRow("1", "up.txt", true)]
    [DataRow("50", ".", false)]
    public async Task RunAsync_LibcurlInParallelWithALaterUploadFileThatCannotBeOpened_WritesEveryTransferSetUp(
        string parallelMax,
        string firstUpload,
        bool firstHasSize)
    {
        files.ExistingContent["up.txt"] = Encoding.ASCII.GetBytes("up\n");
        files.UnreadablePaths.Add("nofile.txt");
        Diagnostics.Arrange("existing up.txt and unreadable path", "nofile.txt");

        await RunAsync(["-s", "--libcurl", "-", "-Z", "--parallel-max", parallelMax, "-T", firstUpload, Url + "first", "-T", "nofile.txt", Url + "second"]);

        string source = Lf(StandardOutputText);
        int first = source.IndexOf($"CURLOPT_URL, \"{Url}first\"", StringComparison.Ordinal);
        int second = source.IndexOf($"CURLOPT_URL, \"{Url}second\"", StringComparison.Ordinal);
        string size = "  curl_easy_setopt(curl, CURLOPT_INFILESIZE_LARGE, (curl_off_t)3);\n";
        Diagnostics.Assert("both URLs, in order", true, first >= 0 && second > first);
        Diagnostics.Assert("first transfer's size", firstHasSize, source.Contains(size, StringComparison.Ordinal));
        Assert.IsGreaterThanOrEqualTo(0, first);
        Assert.IsGreaterThan(first, second);
        Assert.AreEqual(firstHasSize, source.Contains(size, StringComparison.Ordinal));
        Assert.EndsWith(SourceEndWithoutPerform, source);
        Assert.DoesNotContain("curl_easy_perform", source);
    }

    [TestMethod]
    public async Task RunAsync_LibcurlInParallelWithAFatalSetupFailureAbandoningTheFirstBatch_NotesEveryTransferInSetUpOrder()
    {
        int exitCode = await RunAsync(["-s", "--libcurl", "-", "-Z", Url, "--next", "-s", "-t", "BOGUS=1", "telnet://127.0.0.1:1"]);

        string source = Lf(StandardOutputText);
        AssertNotesHttpThenTelnet(source);
        Diagnostics.Assert("exit code", 48, exitCode);
        Assert.AreEqual(48, exitCode);
    }

    [TestMethod]
    [DataRow("telnet://127.0.0.1:1", "-t", "BOGUS=1", "CURLOPT_TELNETOPTIONS")]
    [DataRow("rtsp://127.0.0.1:1/", "-H", "Session: 1", "CURLOPT_HTTPHEADER")]
    public async Task RunAsync_LibcurlInParallelWithAFatalSetupTransferThatCannotConnect_ExitsSevenAndNotesEveryTransfer(
        string url,
        string option,
        string value,
        string setOption)
    {
        RecordingConnector refusing = new(CurlExitCode.CouldntConnect, "refused");
        CurlCommandRunner runner = new(
            _ => new TransferDispatch(new ProtocolDispatcher(EngineComposition.CreateProtocolHandlers(
                refusing,
                new RecordingDatagramConnector(CurlExitCode.CouldntConnect, "unused"),
                new PassThroughTlsProvider(),
                new LoopbackDnsResolver()))),
            files,
            files,
            standardOutput,
            standardError,
            new MemoryStream(),
            runsOnWindows: true);

        int exitCode = await runner.RunAsync(["-sS", "--libcurl", "-", "-Z", Url, "--next", "-sS", option, value, url]);

        string source = Lf(StandardOutputText);
        int first = source.IndexOf($"CURLOPT_URL, \"{Url}\"", StringComparison.Ordinal);
        int second = source.IndexOf($"CURLOPT_URL, \"{url}\"", StringComparison.Ordinal);
        Diagnostics.Assert("exit code", 7, exitCode);
        Diagnostics.Assert("stderr", "curl: (7) refused\ncurl: (7) refused\n", Lf(StandardErrorText));
        Diagnostics.Assert("source", "both URLs in order, no perform", source);
        Assert.AreEqual(7, exitCode);
        Assert.AreEqual("curl: (7) refused\ncurl: (7) refused\n", Lf(StandardErrorText));
        Assert.IsGreaterThanOrEqualTo(0, first);
        Assert.IsGreaterThan(first, second);
        Assert.AreEqual(2, source.Split("CURLOPT_URL, ").Length - 1);
        Assert.Contains(setOption, source);
        Assert.DoesNotContain("curl_easy_perform", source);
    }

    private static void AssertNotesHttpThenTelnet(string source)
    {
        int first = source.IndexOf($"CURLOPT_URL, \"{Url}\"", StringComparison.Ordinal);
        int second = source.IndexOf("CURLOPT_URL, \"telnet://127.0.0.1:1\"", StringComparison.Ordinal);
        Assert.IsGreaterThanOrEqualTo(0, first);
        Assert.IsGreaterThan(first, second);
        Assert.Contains("CURLOPT_TELNETOPTIONS", source);
        Assert.DoesNotContain("curl_easy_perform", source);
    }

    [TestMethod]
    [DataRow("-T", "nofile.txt")]
    [DataRow("-F", "f=@nofile.txt")]
    public async Task RunAsync_LibcurlInParallelWithEtagCompareAndASetupFailure_WritesTheIfNoneMatchHeader(
        string option,
        string value)
    {
        files.UnreadablePaths.Add("nofile.txt");
        files.UnreadablePaths.Add("noetag");
        Diagnostics.Arrange("unreadable paths", "nofile.txt, noetag");

        int exitCode = await RunAsync(["--libcurl", "-", "-Z", "--etag-compare", "noetag", option, value, Url]);

        string source = Lf(StandardOutputText);
        string error = Lf(StandardErrorText);
        string appended = "  slist1 = curl_slist_append(slist1, \"If-None-Match: \\\"\\\"\");\n";
        string used = "  curl_easy_setopt(curl, CURLOPT_HTTPHEADER, slist1);\n";
        Diagnostics.Assert("exit code", 26, exitCode);
        Diagnostics.Assert("source appends and sets the header", true, source.Contains(appended, StringComparison.Ordinal) && source.Contains(used, StringComparison.Ordinal));
        Diagnostics.Assert("stderr starts with the etag warning", true, error.StartsWith("Warning: Failed to open noetag: ", StringComparison.Ordinal));
        Assert.AreEqual(26, exitCode);
        Assert.Contains(appended, source);
        Assert.Contains(used, source);
        Assert.StartsWith("Warning: Failed to open noetag: ", error);
        Assert.AreEqual(1, error.Split("Failed to open noetag").Length - 1);
    }

    [TestMethod]
    public async Task RunAsync_LibcurlInParallelWithEtagCompareAndALaterUploadFileThatCannotBeOpened_PilesUpEachTransfersHeader()
    {
        files.ExistingContent["up.txt"] = Encoding.ASCII.GetBytes("up\n");
        files.ExistingContent["etag.txt"] = Encoding.ASCII.GetBytes("\"x\"\n");
        files.UnreadablePaths.Add("nofile.txt");
        Diagnostics.Arrange("existing up.txt and etag.txt, unreadable path", "nofile.txt");

        await RunAsync(["-s", "--libcurl", "-", "-Z", "--etag-compare", "etag.txt", "-T", "{up.txt,nofile.txt}", Url + "d/"]);

        string source = Lf(StandardOutputText);
        string line = "curl_slist_append(slist{0}, \"If-None-Match: \\\"x\\\"\");";
        int first = source.Split(string.Format(CultureInfo.InvariantCulture, line, 1)).Length - 1;
        int second = source.Split(string.Format(CultureInfo.InvariantCulture, line, 2)).Length - 1;
        Diagnostics.Assert("first transfer's header lines", 1, first);
        Diagnostics.Assert("second transfer's header lines", 2, second);
        Assert.AreEqual(1, first);
        Assert.AreEqual(2, second);
    }

    [TestMethod]
    public async Task RunAsync_LibcurlInParallelWithEtagCompare_SetsEachTransfersHeaderUpOnce()
    {
        files.UnreadablePaths.Add("noetag");
        Diagnostics.Arrange("unreadable path", "noetag");

        await RunAsync(["--libcurl", "-", "-Z", "--etag-compare", "noetag", Url + "{a,b}"]);

        string source = Lf(StandardOutputText);
        int warnings = StandardErrorText.Split("Failed to open noetag").Length - 1;
        int appended = source.Split("\"If-None-Match: \\\"\\\"\");").Length - 1;
        Diagnostics.Assert("warnings", 2, warnings);
        Diagnostics.Assert("header lines appended", 3, appended);
        Assert.AreEqual(2, warnings);
        Assert.AreEqual(3, appended);
    }

    [TestMethod]
    [DataRow("-O|ipfs://bafy")]
    [DataRow("--url-query|a=b|ipfs://bafy")]
    [DataRow("ipfs://bafy")]
    [DataRow("-T|up.txt|http://localhost:999999/")]
    [DataRow("-O|bogus://localhost/name")]
    public async Task RunAsync_InParallelWithATransferRefusedBeforeItsEtagFiles_ReadsNoEtagFile(string commandLine)
    {
        files.ExistingContent["up.txt"] = Encoding.ASCII.GetBytes("up\n");
        files.UnreadablePaths.Add("noetag");
        Diagnostics.Arrange("unreadable path", "noetag");

        await RunAsync(["-Z", "--etag-compare", "noetag", .. commandLine.Split('|')]);

        bool warned = StandardErrorText.Contains("noetag", StringComparison.Ordinal);
        Diagnostics.Assert("stderr names the etag file", false, warned);
        Assert.IsFalse(warned);
    }

    private static string Lf(string text) => text.Replace("\r\n", "\n", StringComparison.Ordinal);

    private static int CountCrLf(string text) => text.Split("\r\n").Length - 1;

    private static string ExpectedSource(bool runsOnWindows = true)
    {
        CommandLineOptions options = CommandLineParser.Parse(["-s", Url]).Options!;
        return LibcurlSourceCode.Generate([new LibcurlTransfer(options, Url) { SshKnownHostsFile = runsOnWindows ? @"\.ssh\known_hosts" : "/.ssh/known_hosts" }]);
    }

    private string WrittenSource() => Encoding.UTF8.GetString(files.Written[SourceFile].ToArray());

    private async Task<int> RunAsync(string[] arguments, bool runsOnWindows = true)
    {
        Diagnostics.Arrange("arguments", string.Join(' ', arguments));
        Diagnostics.Arrange("runs on Windows", runsOnWindows);
        Diagnostics.Arrange("server reply", "HTTP/1.1 200 OK, Content-Length: 5, body hello");
        int exitCode;
        using (Diagnostics.Phase("run"))
        {
            exitCode = await new CurlCommandRunner(
                    options => CreateTransferDispatch(),
                    files,
                    files,
                    standardOutput,
                    standardError,
                    new MemoryStream(),
                    runsOnWindows: runsOnWindows,
                    formBodyBuilder: new MultipartFormBodyBuilder(files, Encoding.UTF8, MultipartBoundary.CreateRandom, new MemoryStream()))
                .RunAsync(arguments);
        }

        Diagnostics.Act("exit code", exitCode);
        Diagnostics.Act("stdout", Lf(StandardOutputText));
        Diagnostics.Act("stderr", Lf(StandardErrorText));
        Diagnostics.Act("files written", string.Join(", ", files.Written.Keys));
        return exitCode;
    }

    private static TransferDispatch CreateTransferDispatch() =>
        new(new ProtocolDispatcher(EngineComposition.CreateProtocolHandlers(
            new ScriptedConnector([Encoding.Latin1.GetBytes("HTTP/1.1 200 OK\r\nContent-Length: 5\r\n\r\nhello")]),
            new RecordingDatagramConnector(CurlExitCode.CouldntConnect, "unused"),
            new PassThroughTlsProvider(),
            new LoopbackDnsResolver())));
}
