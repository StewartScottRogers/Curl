using System.Text;
using Curl.Core;
using Curl.Engine;
using Curl.Protocol.Abstractions;

namespace Curl.Console;

/// <summary>
/// Pins BL-7277 (fixed with BL-7502) and BL-7407 in <see cref="CurlCommandRunner" />, as measured with curl 8.24.0: a URL whose query
/// <c>-G</c> or <c>--url-query</c> cannot set never gets a transfer number, so <c>%{xfer_id}</c> is <c>-1</c>; and
/// <c>-v</c> names the variable a refused proxy came from before it says why. A NUL byte in <c>-U</c> is refused before
/// the URL is read (BL-7528).
/// </summary>
[TestClass]
public sealed class RefusedBeforeTheTransferTests
{
    private readonly MemoryStream standardOutput = new();

    private readonly MemoryStream standardError = new();

    private readonly InMemoryFileSystem fileSystem = new();

    private readonly RecordingProtocolHandler http = RecordingProtocolHandler.WritingPath("http");

    [TestMethod]
    [DataRow("[3 -1|0]", "--url-query", "a", "http://a b/")]
    [DataRow("[1 -1|0]", "--url-query", "a", "foo://x/")]
    [DataRow("[3 -1|0]", "-G", "-d", "a", "http://a b/")]
    [DataRow("[1 -1|0]", "-G", "-d", "a", "foo://x/")]
    public async Task RunAsync_QueryThatCannotBeSet_HasNoTransferNumber(string expected, params string[] arguments)
    {
        await RunAsync(_ => null, ["-sS", .. arguments, "-w", "[%{exitcode} %{xfer_id}|%{urlnum}]"]);

        Assert.AreEqual(expected, Encoding.UTF8.GetString(standardOutput.ToArray()));
    }

    [TestMethod]
    [DataRow("http://b℀é.example:18111", "* Uses proxy env variable http_proxy == 'http://b℀é.example:18111'|curl: (3) URL using bad/illegal format or missing URL|")]
    [DataRow("http://a b:1", "* Uses proxy env variable http_proxy == 'http://a b:1'|* Unsupported proxy syntax in 'http://a b:1': Bad hostname|curl: (5) Unsupported proxy syntax in 'http://a b:1': Bad hostname|")]
    public async Task RunAsync_RefusedProxyFromTheEnvironment_NamesTheVariableBeforeTheFailure(string proxyText, string expected)
    {
        await RunAsync(name => name == "http_proxy" ? proxyText : null, ["-sSv", "http://a.example/"]);

        Assert.AreEqual(expected, Encoding.UTF8.GetString(standardError.ToArray()).ReplaceLineEndings("|"));
        Assert.IsEmpty(http.Contexts);
    }

    [TestMethod]
    [DataRow("http://a b/")]
    [DataRow("foo://x/")]
    [DataRow("http://h.test:99999/")]
    [DataRow("http://a.example/")]
    public async Task RunAsync_NulInTheProxyUser_IsRefusedBeforeTheUrlIsReadAndNotRetried(string url)
    {
        int exitCode = await RunAsync(_ => null, ["-sSv", "--retry", "1", "--retry-all-errors", "-U", "a%00:b", url, "-w", "[%{exitcode} %{xfer_id} %{num_retries}]"]);

        Assert.AreEqual(3, exitCode);
        Assert.AreEqual("[3 -1 0]", Encoding.UTF8.GetString(standardOutput.ToArray()));
        Assert.AreEqual("curl: (3) URL using bad/illegal format or missing URL|", Encoding.UTF8.GetString(standardError.ToArray()).ReplaceLineEndings("|"));
        Assert.IsEmpty(http.Contexts);
    }

    [TestMethod]
    [DataRow("-U", "a%00:b")]
    [DataRow("--interface", "if!")]
    public async Task RunAsync_QueryThatCannotBeSetAndARefusedOption_ReportsTheQuery(string option, string value)
    {
        int exitCode = await RunAsync(_ => null, ["-sS", option, value, "--url-query", "a", "http://a b/"]);

        Assert.AreEqual(3, exitCode);
        Assert.AreEqual("curl: (3) Could not parse the URL, failed to set query|", Encoding.UTF8.GetString(standardError.ToArray()).ReplaceLineEndings("|"));
        Assert.IsEmpty(http.Contexts);
    }

    private Task<int> RunAsync(Func<string, string?> readEnvironmentVariable, IReadOnlyList<string> arguments) =>
        new CurlCommandRunner(
            _ => new TransferDispatch(new ProtocolDispatcher([http]), [], proxySelector: new ProxySelector(readEnvironmentVariable)),
            fileSystem,
            fileSystem,
            standardOutput,
            standardError,
            new MemoryStream(),
            runsOnWindows: false,
            outputPaths: fileSystem,
            configFileReader: new InMemoryDataFileReader(),
            readEnvironmentVariable: _ => null).RunAsync(arguments);
}
