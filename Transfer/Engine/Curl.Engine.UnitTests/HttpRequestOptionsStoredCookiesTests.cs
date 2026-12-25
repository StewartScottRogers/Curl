using Curl.Api.Options.Authentication;
using Curl.Api.Options.Behaviour;
using Curl.Api.Options.Http;
using Curl.Cli;
using Curl.Console;

namespace Curl.Engine;

/// <summary>
/// <see cref="Curl.Protocol.Abstractions.HttpRequestOptions.MaySendStoredCookies" /> is set by everything that turns the
/// cookie engine on, and by nothing else (EXT-289, ADR-1811).
/// </summary>
[TestClass]
public sealed class HttpRequestOptionsStoredCookiesTests
{
    [TestMethod]
    [DataRow(new string[0], false)]
    [DataRow(new[] { "-b", "s=1" }, false)]
    [DataRow(new[] { "-c", "jar" }, true)]
    [DataRow(new[] { "-b", "s=1", "-c", "jar" }, true)]
    [DataRow(new[] { "-b", "file" }, true)]
    [DataRow(new[] { "-b", "" }, true)]
    public void Of_CookieOptions_SayWhetherStoredCookiesMayBeSent(string[] cookieOptions, bool expected) =>
        Assert.AreEqual(expected, MaySendStoredCookies(EasyOptionsFromCommandLine.HttpOf(CommandLineParser.Parse([.. cookieOptions, "http://example.com/"], _ => true).Options!)));

    [TestMethod]
    [DataRow("Set-Cookie: s=1", true)]
    [DataRow("ALL", false)]
    public void Of_CookieListItem_SaysWhetherItAddsACookie(string item, bool expected) =>
        Assert.AreEqual(expected, MaySendStoredCookies(new EasyHttpOptions { CookieList = [item] }));

    private static bool MaySendStoredCookies(EasyHttpOptions http) =>
        HttpRequestOptionsMapping.Of(
            EasyOptionsFromCommandLine.TransferSettingsOf(CommandLineParser.Parse(["http://example.com/"], _ => true).Options!),
            http, new EasyBehaviourOptions(), new EasyTransferOptions(), new EasyAuthenticationOptions()).MaySendStoredCookies;
}
