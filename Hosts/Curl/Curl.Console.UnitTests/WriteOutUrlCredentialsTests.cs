using System.Text;
using Curl.Authentication;
using Curl.Core;
using Curl.Engine;
using Curl.Original.Protocol.Http;
using Curl.Protocol.Abstractions;

namespace Curl.Console;

/// <summary>
/// Pins STD-288 (BL-6378): <c>%{url_effective}</c>, <c>%{redirect_url}</c>, <c>%{urle.user}</c> and <c>%{json}</c> carry no
/// URL credentials while <c>%{url}</c> keeps them. Measured on 2026-12-04 with curl 8.23.0 against a loopback server:
/// <c>-w "[%{url_effective}|%{url}]" http://u:p@127.0.0.1:P/get</c> prints <c>[http://127.0.0.1:P/get|http://u:p@127.0.0.1:P/get]</c>;
/// a <c>302</c> to <c>http://user:secret@127.0.0.1:P/get</c> prints <c>http://127.0.0.1:P/get</c> as <c>%{redirect_url}</c> and, with
/// <c>-L</c>, as <c>%{url_effective}</c>; <c>%{urle.user}</c> and <c>%{urle.password}</c> are empty.
/// </summary>
[TestClass]
public sealed class WriteOutUrlCredentialsTests
{
    private const string Ok = "HTTP/1.1 200 OK\r\nContent-Length: 0\r\nConnection: close\r\n\r\n";

    private const string RedirectWithCredentials = "HTTP/1.1 302 Found\r\nLocation: http://user:secret@127.0.0.1:47125/get\r\nContent-Length: 0\r\nConnection: close\r\n\r\n";

    [TestMethod]
    public async Task RunAsync_UrlWithCredentials_PrintsEffectiveUrlWithoutThemAndGivenUrlWithThem()
    {
        string output = await RunAsync(["-s", "-o", "out", "-w", "[%{url_effective}|%{url}|%{urle.user}|%{urle.password}]", "http://u:p@127.0.0.1:47125/get"], Ok);

        Assert.AreEqual("[http://127.0.0.1:47125/get|http://u:p@127.0.0.1:47125/get||]", output);
    }

    [TestMethod]
    public async Task RunAsync_UrlWithUserOnly_PrintsEffectiveUrlWithoutIt()
    {
        string output = await RunAsync(["-s", "-o", "out", "-w", "[%{url_effective}|%{url}]", "http://u@127.0.0.1:47125/get"], Ok);

        Assert.AreEqual("[http://127.0.0.1:47125/get|http://u@127.0.0.1:47125/get]", output);
    }

    [TestMethod]
    public async Task RunAsync_RedirectToUrlWithCredentials_PrintsRedirectUrlWithoutThem()
    {
        string output = await RunAsync(["-s", "-o", "out", "-w", "[%{redirect_url}]", "http://127.0.0.1:47125/r"], RedirectWithCredentials);

        Assert.AreEqual("[http://127.0.0.1:47125/get]", output);
    }

    [TestMethod]
    public async Task RunAsync_FollowedRedirectToUrlWithCredentials_PrintsEffectiveUrlWithoutThem()
    {
        string output = await RunAsync(["-sL", "-o", "out", "-w", "[%{url_effective}|%{url}]", "http://127.0.0.1:47125/r"], RedirectWithCredentials, Ok);

        Assert.AreEqual("[http://127.0.0.1:47125/get|http://127.0.0.1:47125/r]", output);
    }

    [TestMethod]
    public async Task RunAsync_JsonOfUrlWithCredentials_HoldsNoCredentialsInUrlEffective()
    {
        string output = await RunAsync(["-s", "-o", "out", "-w", "%{json}", "http://u:p@127.0.0.1:47125/get"], Ok);

        StringAssert.Contains(output, "\"url_effective\":\"http://127.0.0.1:47125/get\"");
        StringAssert.Contains(output, "\"url\":\"http://u:p@127.0.0.1:47125/get\"");
        StringAssert.Contains(output, "\"urle.user\":null");
    }

    [TestMethod]
    public async Task RunAsync_UrlWithoutCredentials_PrintsEffectiveUrlAsBefore()
    {
        string output = await RunAsync(["-s", "-o", "out", "-w", "[%{url_effective}|%{redirect_url}]", "http://127.0.0.1:47125/get?a=b#f"], Ok);

        Assert.AreEqual("[http://127.0.0.1:47125/get?a=b#f|]", output);
    }

    [TestMethod]
    public void Strip_ExtensionsScheme_KeepsTheEffectiveUrlWholeButNotTheRedirectUrl()
    {
        Curl.Api.Info.TransferInfo stripped = WriteOutUrlCredentials.Strip(
            new() { EffectiveUrl = "abfss://fs@acct/a", RedirectUrl = "abfss://fs@acct/b" }, ["abfs", "abfss"]);

        Assert.AreEqual("abfss://fs@acct/a", stripped.EffectiveUrl);
        Assert.AreEqual("abfss://acct/b", stripped.RedirectUrl);
    }

    private static async Task<string> RunAsync(string[] arguments, params string[] responses)
    {
        InMemoryFileSystem files = new();
        MemoryStream standardOutput = new();
        ScriptedConnector server = new([.. responses.Select(Encoding.Latin1.GetBytes)]);
        IProtocolHandler handler = new HttpProtocolHandler(server, new BasicAndBearerAuthenticator(CredentialEncoding.CommandLineText));

        await new CurlCommandRunner(
            _ => new TransferDispatch(new ProtocolDispatcher([handler])),
            files,
            files,
            standardOutput,
            new MemoryStream(),
            new MemoryStream(),
            runsOnWindows: false,
            timeProvider: new ImmediateTimerTimeProvider())
            .RunAsync(arguments);

        return Encoding.UTF8.GetString(standardOutput.ToArray());
    }
}
