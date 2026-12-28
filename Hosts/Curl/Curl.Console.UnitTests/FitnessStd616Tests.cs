using System.Text;
using Curl.Authentication;
using Curl.Cookies;
using Curl.Core;
using Curl.Engine;
using Curl.Original.Protocol.Http;
using Curl.Protocol.Abstractions;

namespace Curl.Console;

/// <summary>
/// Pins STD-616 (BL-7194), small command line differences. Measured with curl 8.24.0 on Windows and Linux on
/// 2026-12-27.
/// </summary>
[TestClass]
public sealed class FitnessStd616Tests
{
    private const string Url = "http://127.0.0.1:18616/f";

    private const string Chunked = "HTTP/1.1 200 OK\r\nTransfer-Encoding: chunked\r\n\r\n2\r\nhi\r\n0\r\nX-T: 1\r\n\r\n";

    private const string ChunkedEmpty = "HTTP/1.1 200 OK\r\nTransfer-Encoding: chunked\r\n\r\n0\r\nX-T: 1\r\n\r\n";

    private const string Ok = "HTTP/1.1 200 OK\r\nContent-Length: 2\r\n\r\nok";

    private readonly MemoryStream standardOutput = new();

    private readonly MemoryStream standardError = new();

    private readonly InMemoryFileSystem files = new();

    private ScriptedConnector? server;

    private string ErrorLines => Encoding.UTF8.GetString(standardError.ToArray()).ReplaceLineEndings("\n").Trim();

    private string Written(string path) => Encoding.Latin1.GetString(files.Written[path].ToArray());

    [TestMethod]
    public async Task RunAsync_IncludeRemoteHeaderNameWithNoFileName_LeavesTheTrailerOutOfTheFile()
    {
        int exitCode = await RunAsync(Chunked, "-iOJ", Url);

        Assert.AreEqual(0, exitCode, ErrorLines);
        Assert.AreEqual("HTTP/1.1 200 OK\r\nTransfer-Encoding: chunked\r\n\r\nhi", Written("f"));
    }

    [TestMethod]
    public async Task RunAsync_IncludeRemoteHeaderNameWithNoBody_WritesTheTrailer()
    {
        int exitCode = await RunAsync(ChunkedEmpty, "-iOJ", Url);

        Assert.AreEqual(0, exitCode, ErrorLines);
        Assert.AreEqual("HTTP/1.1 200 OK\r\nTransfer-Encoding: chunked\r\n\r\nX-T: 1\r\n", Written("f"));
    }

    [TestMethod]
    public async Task RunAsync_IncludeRemoteHeaderNameWithAFileName_WritesTheTrailer()
    {
        int exitCode = await RunAsync(Chunked.Replace("\r\n\r\n2", "\r\nContent-Disposition: attachment; filename=n\r\n\r\n2", StringComparison.Ordinal), "-iOJ", Url);

        Assert.AreEqual(0, exitCode, ErrorLines);
        StringAssert.EndsWith(Written("n"), "hiX-T: 1\r\n");
    }

    [TestMethod]
    [DataRow("\n")]
    [DataRow("\r\n\n")]
    public async Task RunAsync_EtagCompareFileOfLineEndsAlone_SendsNoHeader(string content)
    {
        files.ExistingContent["c.txt"] = Encoding.ASCII.GetBytes(content);

        int exitCode = await RunAsync(Ok, "-s", "--etag-compare", "c.txt", Url);

        Assert.AreEqual(0, exitCode, ErrorLines);
        Assert.DoesNotContain("If-None-Match", Encoding.Latin1.GetString(server!.Written));
    }

    [TestMethod]
    public async Task RunAsync_EtagCompareFileThatFailsToRead_SendsTheEmptyEtag()
    {
        files.ReadFailingPaths.Add("c.txt");

        int exitCode = await RunAsync(Ok, "-s", "--etag-compare", "c.txt", Url);

        Assert.AreEqual(0, exitCode, ErrorLines);
        StringAssert.Contains(Encoding.Latin1.GetString(server!.Written), "If-None-Match: \"\"\r\n");
    }

    [TestMethod]
    [DataRow("-b")]
    [DataRow("--hsts")]
    [DataRow("--alt-svc")]
    public async Task RunAsync_StateFileThatFailsToRead_EndsWithExit26AndSendsNothing(string option)
    {
        files.ReadFailingPaths.Add("state.txt");

        int exitCode = await RunAsync(Ok, "-sS", option, "state.txt", Url);

        Assert.AreEqual(26, exitCode);
        Assert.AreEqual("curl: (26) Failed to open/read local data from file/application", ErrorLines);
        Assert.IsEmpty(server!.Written);
    }

    [TestMethod]
    public async Task RunAsync_LibcurlFileThatFailsToWrite_SaysNothingAndKeepsTheExitCode()
    {
        files.WriteFailingPaths.Add("c.c");

        int exitCode = await RunAsync(Ok, "-sS", "--libcurl", "c.c", Url);

        Assert.AreEqual(0, exitCode);
        Assert.AreEqual(string.Empty, ErrorLines);
    }

    [TestMethod]
    [DataRow(FileAccessStatus.IsDirectory)]
    [DataRow(FileAccessStatus.AccessDenied)]
    public async Task RunAsync_ContinueAtOutputThatCannotBeOpenedOffWindows_EndsWithExit23AndSendsNothing(FileAccessStatus status)
    {
        InMemoryFileSystem unopenable = new() { UnwritableStatus = status };
        unopenable.UnopenablePaths["x"] = status;
        unopenable.UnwritablePaths.Add("x");

        int exitCode = await RunAsync(unopenable, Ok, "-sS", "-C", "-", "-o", "x", Url);

        Assert.AreEqual(23, exitCode);
        Assert.AreEqual("curl: cannot open 'x'\ncurl: (23) Failed writing received data to disk/application", ErrorLines);
        Assert.IsEmpty(server!.Written);
    }

    [TestMethod]
    public async Task RunAsync_ContinueAtOutputThatOnlyCannotBeReadOffWindows_TransfersTheWholeResource()
    {
        files.UnopenablePaths["x"] = FileAccessStatus.AccessDenied;

        int exitCode = await RunAsync(Ok, "-sS", "-C", "-", "-o", "x", Url);

        Assert.AreEqual(0, exitCode, ErrorLines);
        Assert.DoesNotContain("Range:", Encoding.Latin1.GetString(server!.Written));
    }

    [TestMethod]
    public async Task RunAsync_IgnoreContentLengthPastMaxFileSize_WritesUpToTheLimitAndEndsWithExit63()
    {
        int exitCode = await RunAsync("HTTP/1.1 200 OK\r\nContent-Length: 10\r\n\r\n0123456789", "-s", "--ignore-content-length", "--max-filesize", "6", Url);

        Assert.AreEqual(63, exitCode);
        Assert.AreEqual("012345", Encoding.Latin1.GetString(standardOutput.ToArray()));
    }

    private Task<int> RunAsync(string response, params string[] arguments) => RunAsync(files, response, arguments);

    private Task<int> RunAsync(InMemoryFileSystem fileSystem, string response, params string[] arguments)
    {
        server = new ScriptedConnector([Encoding.Latin1.GetBytes(response)]);
        HttpProtocolHandler http = new(server, new BasicAndBearerAuthenticator(CredentialEncoding.CommandLineText));
        return new CurlCommandRunner(
                options => new TransferDispatch(new ProtocolDispatcher([http]), [], CookieEngine.FromHttpOptions(EasyOptionsFromCommandLine.HttpOf(options), new CookieStore(), CredentialEncoding.CommandLineText)),
                fileSystem,
                fileSystem,
                standardOutput,
                standardError,
                new MemoryStream(),
                false,
                outputPaths: fileSystem)
            .RunAsync(["--no-progress-meter", .. arguments]);
    }
}
