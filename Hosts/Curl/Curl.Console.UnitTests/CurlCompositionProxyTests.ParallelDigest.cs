using System.Text.RegularExpressions;

namespace Curl.Console;

/// <summary>
/// Pins the <c>nc</c> of each Digest <c>Proxy-Authorization</c> value under <c>-Z</c>, as curl 8.24.0 sends it (measured on Windows
/// against <c>Record-CurlExchange.ps1</c>, BL-7629): each transfer counts on its own handle, and only that handle's own earlier
/// answer is counted on.
/// </summary>
public sealed partial class CurlCompositionProxyTests
{
    private const string DigestProxyChallenge =
        "HTTP/1.1 407 Proxy Authentication Required\r\nProxy-Authenticate: Digest realm=\"r\", nonce=\"aaa\", qop=\"auth\"\r\nContent-Length: 0\r\n\r\n";

    private const string ProxyBusy = "HTTP/1.1 503 Busy\r\nContent-Length: 0\r\n\r\n";

    [TestMethod]
    public async Task RunAsync_TwoParallelTransfersThroughADigestProxy_EachSendsNonceCountOne()
    {
        ScriptedConnector server = new([Latin1(DigestProxyChallenge), Latin1(Hello), Latin1(DigestProxyChallenge), Latin1(Hello)]);

        Run run = await RunAsync(
            server, "-sS", "-Z", "--parallel-max", "1", "--proxy-digest", "-U", "u:p", "-x", "127.0.0.1:18238", "http://example.com/a", "http://example.com/b");

        Assert.AreEqual(0, run.ExitCode, run.StandardError);
        CollectionAssert.AreEqual(new[] { "00000001", "00000001" }, NonceCountsSentBy(server));
    }

    [TestMethod]
    public async Task RunAsync_ParallelRetryThroughADigestProxy_SendsItsPreemptiveAnswerWithNonceCountTwo()
    {
        ScriptedConnector server = new([Latin1(DigestProxyChallenge), Latin1(ProxyBusy), Latin1(Hello)]);

        Run run = await RunAsync(
            server, "-sS", "-Z", "--retry", "1", "--retry-delay", "0.001", "--proxy-digest", "-U", "u:p", "-x", "127.0.0.1:18238", "http://example.com/a");

        Assert.AreEqual(0, run.ExitCode, run.StandardError);
        CollectionAssert.AreEqual(new[] { "00000001", "00000002" }, NonceCountsSentBy(server));
    }

    private static string[] NonceCountsSentBy(ScriptedConnector server) =>
        [.. Regex.Matches(Latin1(server.Written), "nc=([0-9a-f]{8})").Select(match => match.Groups[1].Value)];
}
