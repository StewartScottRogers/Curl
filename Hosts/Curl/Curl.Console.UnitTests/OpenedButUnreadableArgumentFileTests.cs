using System.Text;
using Curl.Core;
using Curl.Engine;
using Curl.Testing;

namespace Curl.Console;

/// <summary>
/// Pins STD-493 (BL-7005) through <see cref="CurlCommandRunner" />, whose parse reads through
/// <see cref="RecordingDataFileReader" />: a file that opens but cannot be read, as a directory does on Linux, is
/// empty for <c>-K</c>, <c>-H @</c>, <c>--proxy-header @</c> and <c>--url @</c>, and is refused without a
/// <c>Failed to open</c> line elsewhere, as curl 8.24.0 does.
/// </summary>
[TestClass]
public sealed class OpenedButUnreadableArgumentFileTests
{
    private const string Url = "http://127.0.0.1:20200/e";

    private const string TryHelpLine = "curl: try 'curl --help' or 'curl --manual' for more information";

    private readonly MemoryStream standardError = new();

    private readonly InMemoryFileSystem fileSystem = new();

    private readonly InMemoryDataFileReader dataFiles = new() { OpenedButUnreadablePaths = { "d" } };

    private readonly RecordingProtocolHandler http = RecordingProtocolHandler.WritingPath("http");

    [TestMethod]
    [DataRow("-K", "d")]
    [DataRow("-H", "@d")]
    [DataRow("--proxy-header", "@d")]
    [DataRow("--url", "@d")]
    public async Task RunAsync_ArgumentFileThatOpensButCannotBeRead_ReadsItAsEmptyAndSendsTheRequest(string option, string value)
    {
        int exitCode = await RunAsync(["-sS", option, value, Url]);

        Assert.AreEqual(0, exitCode);
        Assert.HasCount(1, http.Contexts);
    }

    [TestMethod]
    public async Task RunAsync_DataFileThatOpensButCannotBeRead_IsRefusedWithoutTheFailedToOpenLine()
    {
        int exitCode = await RunAsync(["-sS", "-d", "@d", Url]);

        Assert.AreEqual(26, exitCode);
        Assert.AreEqual(
            "curl: option -d: error encountered when reading a file" + Environment.NewLine + TryHelpLine + Environment.NewLine,
            Text(standardError));
    }

    [TestMethod]
    public async Task RunAsync_DataUrlEncodeFileLongerThanCurlEscapes_IsRefusedWithoutReadingIt()
    {
        dataFiles.LongerThanIntMaxValuePaths.Add("huge");

        int exitCode = await RunAsync(["-sS", "--data-urlencode", "a@huge", Url]);

        Assert.AreNotEqual(0, exitCode);
        Assert.DoesNotContain("huge", dataFiles.PathsRead);
        Assert.IsEmpty(http.Contexts);
    }

    private static string Text(MemoryStream stream) => Encoding.UTF8.GetString(stream.ToArray());

    private Task<int> RunAsync(IReadOnlyList<string> arguments) =>
        new CurlCommandRunner(
            _ => new TransferDispatch(new ProtocolDispatcher([http])),
            fileSystem,
            fileSystem,
            new MemoryStream(),
            standardError,
            new MemoryStream(),
            runsOnWindows: false,
            outputPaths: fileSystem,
            configFileReader: dataFiles,
            readEnvironmentVariable: _ => null).RunAsync(arguments);
}
