using System.Text;
using Curl.Core;
using Curl.Engine;
using Curl.Testing;

namespace Curl.Console;

/// <summary>
/// Pins BL-7268 in <see cref="CurlCommandRunner" />: <c>-G</c> or <c>--url-query</c> on a URL of a scheme curl does not
/// serve prints <c>curl: (1) Could not parse the URL, failed to set query</c>, sends nothing and exits 1, while a URL of a
/// served scheme that cannot take the query still exits 3. Measured on curl 8.24.0 (BL-7268 Notes).
/// </summary>
[TestClass]
public sealed class UrlQueryOnAnUnknownSchemeTests
{
    private readonly MemoryStream standardOutput = new();

    private readonly MemoryStream standardError = new();

    private readonly InMemoryFileSystem fileSystem = new();

    private readonly InMemoryDataFileReader dataFiles = new();

    private readonly RecordingProtocolHandler http = RecordingProtocolHandler.WritingPath("http");

    [TestMethod]
    [DataRow(false, "--url-query", "a", "foo://x y/")]
    [DataRow(false, "--url-query", "a", "foo://x/")]
    [DataRow(false, "--url-query", "", "foo://x/")]
    [DataRow(false, "-G", "-d", "a", "foo://x y/")]
    [DataRow(false, "-G", "-d", "", "foo://x/")]
    [DataRow(false, "--url-query", "a", "c:/x")]
    [DataRow(true, "--url-query", "a", "foo://x y/")]
    public async Task RunAsync_QueryOnASchemeNotServed_Exits1AndSendsNothing(bool parallel, params string[] arguments)
    {
        string[] parallelOption = parallel ? ["--parallel"] : [];

        int exitCode = await RunAsync(false, ["-sS", .. parallelOption, .. arguments, "http://127.0.0.1:1/", "-w", "[%{exitcode} %{errormsg}|%{url_effective}]"]);

        Assert.AreEqual(1, exitCode);
        Assert.AreEqual("curl: (1) Could not parse the URL, failed to set query" + Environment.NewLine, Text(standardError));
        Assert.StartsWith("[1 Unsupported protocol|]", Text(standardOutput));
        Assert.IsEmpty(http.Contexts);
    }

    [TestMethod]
    [DataRow(false, "--url-query", "a", "http://a b/")]
    [DataRow(false, "--url-query", "a", "http://127.0.0.1:99999/")]
    [DataRow(false, "--url-query", "a", "http://a.com:1a/")]
    [DataRow(false, "-G", "-d", "", "http://x y/")]
    [DataRow(false, "--url-query", "a", "x y")]
    [DataRow(false, "--url-query", "a", "foo:x y")]
    [DataRow(false, "--url-query", "a", "1foo://x y/")]
    [DataRow(false, "--url-query", "a", "h_t://x y/")]
    [DataRow(false, "--url-query", "a", "abcdefghijklmnopqrstuvwxyzabcdefghijklmnop://x y/")]
    [DataRow(true, "--url-query", "a", "c:/x y")]
    public async Task RunAsync_QueryOnAUrlThatDoesNotParse_Exits3(bool runsOnWindows, params string[] arguments)
    {
        int exitCode = await RunAsync(runsOnWindows, ["-sS", .. arguments]);

        Assert.AreEqual(3, exitCode);
        Assert.AreEqual("curl: (3) Could not parse the URL, failed to set query" + Environment.NewLine, Text(standardError));
        Assert.IsEmpty(http.Contexts);
    }

    private static string Text(MemoryStream stream) => Encoding.UTF8.GetString(stream.ToArray());

    private Task<int> RunAsync(bool runsOnWindows, IReadOnlyList<string> arguments) =>
        new CurlCommandRunner(
            _ => new TransferDispatch(new ProtocolDispatcher([http])),
            fileSystem,
            fileSystem,
            standardOutput,
            standardError,
            new MemoryStream(),
            runsOnWindows: runsOnWindows,
            outputPaths: fileSystem,
            configFileReader: dataFiles,
            readEnvironmentVariable: _ => null).RunAsync(arguments);
}
