using System.Text;
using Curl.Authentication;
using Curl.Core;
using Curl.Engine;
using Curl.Original.Protocol.Http;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Console;

/// <summary>
/// Pins that <c>-O</c> and <c>--remote-name-all</c> end the whole run, with curl's "Failed to extract a
/// filename" line, when the URL yields no file name: exit 3 for a URL the URL API rejects and exit 1 for a
/// scheme it does not support (BL-5016, measured on curl 8.22.0 by the 2026-11-12 fitness review).
/// </summary>
[TestClass]
public sealed class CurlCommandRunnerRemoteNameExtractionFailureTests
{
    private const string ExtractionLine = "curl: Failed to extract a filename from the URL to use for storage";

    private static readonly string NewLine = Environment.NewLine;

    private readonly MemoryStream standardOutput = new();
    private readonly MemoryStream standardError = new();
    private readonly InMemoryFileSystem fileSystem = new();
    private readonly RecordingProtocolHandler http = RecordingProtocolHandler.WritingPath("http");

    private string StandardErrorText => Encoding.UTF8.GetString(standardError.ToArray());

    [TestMethod]
    [DataRow("-O")]
    [DataRow("--remote-name-all")]
    public async Task RunAsync_RemoteNameOnUrlWithASpaceBeforeAGoodUrl_StopsWithExit3AndFetchesNothing(string option)
    {
        int exitCode = await RunAsync([option, "http://h/f/a b", "http://h/f/good.txt"]);

        Assert.AreEqual(3, exitCode);
        Assert.AreEqual(
            ExtractionLine + NewLine + "curl: (3) URL using bad/illegal format or missing URL" + NewLine,
            StandardErrorText);
        Assert.IsEmpty(http.Contexts);
        Assert.IsEmpty(fileSystem.Written);
    }

    [TestMethod]
    public async Task RunAsync_SingleRemoteNameOnUrlWithASpace_PrintsTheSameTwoLinesAndExit3()
    {
        int exitCode = await RunAsync(["-O", "http://h/f/a b"]);

        Assert.AreEqual(3, exitCode);
        Assert.AreEqual(
            ExtractionLine + NewLine + "curl: (3) URL using bad/illegal format or missing URL" + NewLine,
            StandardErrorText);
        Assert.IsEmpty(fileSystem.Written);
    }

    [TestMethod]
    public async Task RunAsync_RemoteNameOnUnsupportedSchemeBeforeAGoodUrl_StopsWithExit1()
    {
        int exitCode = await RunAsync(["-O", "foo://x/z", "-O", "http://h/f/good.txt"]);

        Assert.AreEqual(1, exitCode);
        Assert.AreEqual(ExtractionLine + NewLine + "curl: (1) Unsupported protocol" + NewLine, StandardErrorText);
        Assert.IsEmpty(http.Contexts);
        Assert.IsEmpty(fileSystem.Written);
    }

    [TestMethod]
    public async Task RunAsync_SilentRemoteNameOnUrlWithASpace_PrintsNothingAndExits3()
    {
        int exitCode = await RunAsync(["-s", "-O", "http://h/f/a b"]);

        Assert.AreEqual(3, exitCode);
        Assert.AreEqual(string.Empty, StandardErrorText);
    }

    [TestMethod]
    public async Task RunAsync_RemoteNameOnSeveralGoodUrls_SavesEachFileAndExits0()
    {
        int exitCode = await RunAsync(["-O", "http://h/f/good.txt", "-O", "http://h/f/other.txt"]);

        Assert.AreEqual(0, exitCode);
        Assert.IsTrue(fileSystem.Written.ContainsKey("good.txt"));
        Assert.IsTrue(fileSystem.Written.ContainsKey("other.txt"));
        Assert.AreEqual(string.Empty, StandardErrorText);
    }

    [TestMethod]
    [DataRow("\" \"")]
    [DataRow("\"  \"")]
    public async Task RunAsync_RemoteHeaderNameOfOnlyBlanksOnWindows_KeepsTheUrlNameAndExits0(string filenameValue)
    {
        int exitCode = await RunBlankHeaderNameAsync(filenameValue, runsOnWindows: true);

        Assert.AreEqual(0, exitCode);
        Assert.AreEqual(string.Empty, StandardErrorText);
        Assert.HasCount(1, fileSystem.Written);
        Assert.AreEqual("hello", Encoding.ASCII.GetString(fileSystem.Written["u.txt"].ToArray()));
    }

    [TestMethod]
    [DataRow("\" \"", " ")]
    [DataRow("\"  \"", "  ")]
    public async Task RunAsync_RemoteHeaderNameOfOnlyBlanksOffWindows_SavesTheBodyUnderTheBlankName(string filenameValue, string expectedName)
    {
        int exitCode = await RunBlankHeaderNameAsync(filenameValue, runsOnWindows: false);

        Assert.AreEqual(0, exitCode);
        Assert.AreEqual(string.Empty, StandardErrorText);
        Assert.HasCount(1, fileSystem.Written);
        Assert.AreEqual("hello", Encoding.ASCII.GetString(fileSystem.Written[expectedName].ToArray()));
    }

    private async Task<int> RunBlankHeaderNameAsync(string filenameValue, bool runsOnWindows)
    {
        string response = "HTTP/1.1 200 OK\r\nContent-Disposition: attachment; filename=" + filenameValue + "\r\nContent-Length: 5\r\n\r\nhello";

        return await RunScriptedAsync(new ScriptedConnector([Encoding.Latin1.GetBytes(response)]), ["-OJ", "http://127.0.0.1:18239/u.txt"], runsOnWindows);
    }
    private async Task<int> RunScriptedAsync(IConnector server, IReadOnlyList<string> arguments, bool runsOnWindows)
    {
        HttpProtocolHandler scripted = new(server, new BasicAndBearerAuthenticator(CredentialEncoding.CommandLineText));
        CurlCommandRunner runner = new(
            _ => new TransferDispatch(new ProtocolDispatcher([scripted])),
            fileSystem,
            fileSystem,
            standardOutput,
            standardError,
            new MemoryStream(),
            runsOnWindows,
            outputPaths: fileSystem);

        return await runner.RunAsync(arguments);
    }

    private async Task<int> RunAsync(IReadOnlyList<string> arguments)
    {
        CurlCommandRunner runner = new(
            _ => new TransferDispatch(new ProtocolDispatcher([http])),
            fileSystem,
            fileSystem,
            standardOutput,
            standardError,
            new MemoryStream(),
            false,
            outputPaths: fileSystem,
            configFileReader: new InMemoryDataFileReader());

        return await runner.RunAsync(arguments);
    }
}
