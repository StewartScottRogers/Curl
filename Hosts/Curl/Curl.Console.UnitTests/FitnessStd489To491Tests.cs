using System.Text;
using Curl.Authentication;
using Curl.Core;
using Curl.Engine;
using Curl.Original.Protocol.Http;
using Curl.Protocol.Abstractions;

namespace Curl.Console;

/// <summary>
/// Pins STD-489, STD-490 and STD-491 (BL-6908) through the runner, as curl 8.24.0 answers them (measured 2026-12-18
/// with <c>curlimages/curl:8.24.0</c> against a loopback mock): <c>%{redirect_url}</c> ignores a <c>Location</c> in a
/// 1xx head, prints a <c>Location</c> with no authority as sent and writes a fragment's spaces as <c>+</c> after a
/// <c>?</c>; a URL curl rejects prints no <c>%{url_effective}</c> but still names the <c>-o</c> file in
/// <c>%{filename_effective}</c>.
/// </summary>
[TestClass]
public sealed class FitnessStd489To491Tests
{
    private const string Ok = "HTTP/1.1 200 OK\r\nContent-Length: 0\r\nConnection: close\r\n\r\n";

    [TestMethod]
    public async Task RunAsync_LocationInA103Head_PrintsNoRedirectUrl()
    {
        (_, string output, _) = await RunAsync(["-sS", "-o", "o", "-w", "[%{http_code} %{redirect_url}]", "http://127.0.0.1:47125/raw"], "HTTP/1.1 103 Early\r\nLocation: /nowhere\r\n\r\nHTTP/1.1 200 OK\r\nContent-Length: 2\r\n\r\nok");

        Assert.AreEqual("[200 ]", output);
    }

    [TestMethod]
    public async Task RunAsync_LocationInA103HeadAsJson_PrintsNullRedirectUrl()
    {
        (_, string output, _) = await RunAsync(["-sS", "-o", "o", "-w", "%{json}", "http://127.0.0.1:47125/raw"], "HTTP/1.1 103 Early\r\nLocation: /nowhere\r\n\r\nHTTP/1.1 200 OK\r\nContent-Length: 2\r\n\r\nok");

        StringAssert.Contains(output, "\"redirect_url\":null");
    }

    [TestMethod]
    [DataRow("mailto:x@y", "[mailto:x@y]", DisplayName = "unsupported scheme")]
    [DataRow("foo:bar@127.0.0.1:47126/echo", "[foo:bar@127.0.0.1:47126/echo]", DisplayName = "unknown scheme with user information")]
    [DataRow("HTTP://Ex%41mple.COM:80/a/../b?x y", "[HTTP://Ex%41mple.COM:80/a/../b?x y]", DisplayName = "space keeps the value as sent")]
    [DataRow("/p?a b#c d", "[http://127.0.0.1:47125/p?a+b#c+d]", DisplayName = "relative with spaces")]
    public async Task RunAsync_Location_PrintsRedirectUrlAsCurlDoes(string location, string expected)
    {
        (_, string output, _) = await RunAsync(["-sS", "-w", "[%{redirect_url}]", "http://127.0.0.1:47125/raw"], $"HTTP/1.1 302 Found\r\nLocation: {location}\r\nContent-Length: 0\r\nConnection: close\r\n\r\n");

        Assert.AreEqual(expected, output);
    }

    [TestMethod]
    public async Task RunAsync_FollowedLocationWithSpaces_PrintsEffectiveUrlWithPlusInTheFragment()
    {
        (_, string output, _) = await RunAsync(["-sSL", "-w", "[%{url_effective}]", "http://127.0.0.1:47125/raw"], "HTTP/1.1 302 Found\r\nLocation: /p?a b#c d\r\nContent-Length: 0\r\nConnection: close\r\n\r\n", Ok);

        Assert.AreEqual("[http://127.0.0.1:47125/p?a+b#c+d]", output);
    }

    [TestMethod]
    public async Task RunAsync_RejectedUrl_PrintsNoEffectiveUrlAndTheOutputFile()
    {
        (int exitCode, string output, string error) = await RunAsync(["-sS", "-o", "o", "-w", "[%{url_effective}|%{filename_effective}|%{url}]", "http://a b/"]);

        Assert.AreEqual(3, exitCode);
        Assert.AreEqual("[|o|http://a b/]", output);
        StringAssert.Contains(error, "URL rejected: Bad hostname");
    }

    [TestMethod]
    public async Task RunAsync_RejectedUrlAsJson_PrintsNullUrlEffectiveAndTheOutputFile()
    {
        (_, string output, _) = await RunAsync(["-sS", "-o", "o", "-w", "%{json}", "http://a b/"]);

        StringAssert.Contains(output, "\"filename_effective\":\"o\"");
        StringAssert.Contains(output, "\"url_effective\":null");
    }

    [TestMethod]
    public async Task RunAsync_QueryCurlRejects_PrintsNoEffectiveUrl()
    {
        (int exitCode, string output, string error) = await RunAsync(["-sS", "--url-query", "+a b=c", "-w", "[%{url_effective}]", "http://127.0.0.1:47125/echo"]);

        Assert.AreEqual(3, exitCode);
        Assert.AreEqual("[]", output);
        StringAssert.Contains(error, "URL rejected: Bad query");
    }

    [TestMethod]
    public async Task RunAsync_QueryCannotBeSetOnAnUnparsableUrl_PrintsNoEffectiveUrlAndTheOutputFile()
    {
        (_, string output, _) = await RunAsync(["-sS", "-o", "o", "--url-query", "a=b", "-w", "[%{url_effective}|%{filename_effective}]", "http://a b/"]);

        Assert.AreEqual("[|o]", output);
    }

    private static async Task<(int ExitCode, string Output, string Error)> RunAsync(string[] arguments, params string[] responses)
    {
        InMemoryFileSystem files = new();
        MemoryStream standardOutput = new();
        MemoryStream standardError = new();
        ScriptedConnector server = new([.. responses.Select(Encoding.Latin1.GetBytes)]);
        IProtocolHandler handler = new HttpProtocolHandler(server, new BasicAndBearerAuthenticator(CredentialEncoding.CommandLineText));

        int exitCode = await new CurlCommandRunner(
            _ => new TransferDispatch(new ProtocolDispatcher([handler])),
            files,
            files,
            standardOutput,
            standardError,
            new MemoryStream(),
            runsOnWindows: false,
            timeProvider: new ImmediateTimerTimeProvider())
            .RunAsync(arguments);

        return (exitCode, Encoding.UTF8.GetString(standardOutput.ToArray()), Encoding.UTF8.GetString(standardError.ToArray()));
    }
}
