using System.Text;
using Curl.Core;
using Curl.Engine;
using Curl.Protocol.Abstractions;

namespace Curl.Console;

/// <summary>
/// Pins AF-0623 (BL-4796) in <see cref="CurlCommandRunner" />: <c>%{url}</c> on a <c>-T</c> upload prints the URL
/// with the uploaded file name appended when the URL's path names no file, as curl 8.22.0 does
/// (<c>-w %{url} -T sub/f.txt http://127.0.0.1:50700/</c> prints <c>http://127.0.0.1:50700/f.txt</c>, whether the
/// file exists or not), and the URL as given when nothing is appended.
/// </summary>
[TestClass]
public sealed class Af0623UploadWriteOutUrlTests
{
    private readonly MemoryStream standardOutput = new();

    private readonly InMemoryFileSystem fileSystem = new();

    private readonly RecordingProtocolHandler http = RecordingProtocolHandler.WritingPath("http");

    [TestMethod]
    public async Task RunAsync_UploadToUrlNamingNoFile_PrintsUrlWithFileNameAppended()
    {
        int exitCode = await RunAsync(["-s", "-o", "out", "-w", "%{url}", "-T", "sub/f.txt", "http://h/"]);

        Assert.AreEqual(0, exitCode);
        Assert.AreEqual("http://h/f.txt", StandardOutput);
    }

    [TestMethod]
    public async Task RunAsync_UploadToUrlWithTypedDefaultPort_KeepsThePortInUrl()
    {
        int exitCode = await RunAsync(["-s", "-o", "out", "-w", "%{url}", "-T", "sub/f.txt", "http://127.0.0.1:80/"]);

        Assert.AreEqual(0, exitCode);
        Assert.AreEqual("http://127.0.0.1:80/f.txt", StandardOutput);
    }

    [TestMethod]
    public async Task RunAsync_UnreadableUploadToUrlNamingNoFile_PrintsUrlWithFileNameAppended()
    {
        fileSystem.UnreadablePaths.Add("sub/f.txt");

        int exitCode = await RunAsync(["-s", "-o", "out", "-w", "%{url}", "-T", "sub/f.txt", "http://h/"]);

        Assert.AreEqual(26, exitCode);
        Assert.AreEqual("http://h/f.txt", StandardOutput);
    }

    [TestMethod]
    public async Task RunAsync_UploadToUrlNamingAFile_PrintsUrlAsGiven()
    {
        int exitCode = await RunAsync(["-s", "-o", "out", "-w", "%{url}", "-T", "sub/f.txt", "h/x"]);

        Assert.AreEqual(0, exitCode);
        Assert.AreEqual("h/x", StandardOutput);
    }

    [TestMethod]
    public async Task RunAsync_UploadFromStandardInput_PrintsUrlAsGiven()
    {
        int exitCode = await RunAsync(["-s", "-o", "out", "-w", "%{url}", "-T", "-", "http://h/"]);

        Assert.AreEqual(0, exitCode);
        Assert.AreEqual("http://h/", StandardOutput);
    }

    [TestMethod]
    public async Task RunAsync_UploadToUrlCurlCannotParse_PrintsUrlAsGiven()
    {
        int exitCode = await RunAsync(["-s", "-o", "out", "-w", "%{url}", "-T", "f.txt", "http://h/d ir/"]);

        Assert.AreEqual(3, exitCode);
        Assert.AreEqual("http://h/d ir/", StandardOutput);
    }

    // BL-7685, measured with curl 8.24.0: a URL typed without a scheme gets no guessed one in %{url}.
    [TestMethod]
    [DataRow(new[] { "127.0.0.1:1/" }, "127.0.0.1:1/f.txt", DisplayName = "no scheme")]
    [DataRow(new[] { "u:p@h/a/../b/" }, "u:p@h/b/f.txt", DisplayName = "no scheme, userinfo and dot segments")]
    [DataRow(new[] { "--url-query", "a=b", "h/" }, "h/f.txt?a=b", DisplayName = "no scheme, --url-query")]
    [DataRow(new[] { "--proto-default", "http", "h/" }, "h/f.txt", DisplayName = "no scheme, --proto-default")]
    [DataRow(new[] { "HTTP://h/" }, "http://h/f.txt", DisplayName = "scheme typed")]
    public async Task RunAsync_UploadToUrlNamingNoFile_PrintsNoGuessedSchemeInUrl(string[] arguments, string expected)
    {
        int exitCode = await RunAsync(["-s", "-o", "out", "-w", "%{url}", "-T", "sub/f.txt", .. arguments]);

        Assert.AreEqual(0, exitCode);
        Assert.AreEqual(expected, StandardOutput);
    }

    [TestMethod]
    [DataRow("127.0.0.1:1/", "127.0.0.1:1/f.txt", DisplayName = "no scheme")]
    [DataRow("http://h/", "http://h/f.txt", DisplayName = "scheme typed")]
    public async Task RunAsync_SkippedUploadToUrlNamingNoFile_PrintsNoGuessedSchemeInUrl(string url, string expected)
    {
        fileSystem.ExistingPaths.Add("out");

        int exitCode = await RunAsync(["-s", "--skip-existing", "-o", "out", "-w", "%{url}", "-T", "sub/f.txt", url]);

        Assert.AreEqual(0, exitCode);
        Assert.AreEqual(expected, StandardOutput);
    }

    // BL-7687, measured with curl 8.24.0: a transfer never performed has no URL to parse without a scheme typed.
    [TestMethod]
    [DataRow(new[] { "-T", "sub/f.txt", "127.0.0.1:1/" }, "[]", DisplayName = "-T, no scheme")]
    [DataRow(new[] { "-T", "sub/f.txt", "127.0.0.1:1/x" }, "[]", DisplayName = "-T, no scheme, names a file")]
    [DataRow(new[] { "-T", "sub/f.txt", "--proto-default", "http", "h/" }, "[]", DisplayName = "-T, no scheme, --proto-default")]
    [DataRow(new[] { "-T", "sub/f.txt", "--url-query", "a=b", "h/" }, "[]", DisplayName = "-T, no scheme, --url-query")]
    [DataRow(new[] { "-T", "sub/f.txt", "http://h/" }, "[http://h/f.txt]", DisplayName = "-T, scheme typed")]
    [DataRow(new[] { "-F", "a=@sub/f.txt", "h/x" }, "[]", DisplayName = "-F, no scheme")]
    [DataRow(new[] { "-F", "a=@sub/f.txt", "HTTP://h/x" }, "[http://h/x]", DisplayName = "-F, scheme typed")]
    public async Task RunAsync_UnreadableUpload_PrintsUrlEffectiveOnlyForATypedScheme(string[] arguments, string expected)
    {
        fileSystem.UnreadablePaths.Add("sub/f.txt");

        int exitCode = await RunAsync(["-s", "-o", "out", "-w", "[%{url_effective}]", .. arguments]);

        Assert.AreEqual(arguments[0] == "-F" ? 25 : 26, exitCode);
        Assert.AreEqual(expected, StandardOutput);
    }

    [TestMethod]
    [DataRow("127.0.0.1:1/x", "[] [] -1 -1", DisplayName = "no scheme")]
    [DataRow("http://h/x", "[http://h/x] [] -1 -1", DisplayName = "scheme typed")]
    public async Task RunAsync_ContinueAtBesideABody_PrintsNoSchemeConnectionOrTransferNumber(string url, string expected)
    {
        int exitCode = await RunAsync(["-s", "-o", "out", "-w", "[%{url_effective}] [%{scheme}] %{conn_id} %{xfer_id}", "-C", "5", "-d", "x", url]);

        Assert.AreEqual(43, exitCode);
        Assert.AreEqual(expected, StandardOutput);
    }

    private string StandardOutput => Encoding.ASCII.GetString(standardOutput.ToArray());

    private Task<int> RunAsync(IReadOnlyList<string> arguments) =>
        new CurlCommandRunner(
            _ => new TransferDispatch(new ProtocolDispatcher([http])),
            fileSystem,
            fileSystem,
            standardOutput,
            new MemoryStream(),
            new MemoryStream(),
            runsOnWindows: false,
            outputPaths: fileSystem,
            configFileReader: new InMemoryDataFileReader(),
            readEnvironmentVariable: _ => null).RunAsync(arguments);
}
