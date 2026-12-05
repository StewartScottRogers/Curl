namespace Curl.Cli;

/// <summary>
/// Pins that <c>-J</c> also switches the CONNECT response headers off, as curl 8.23.0's getparam does ("getparam: switch off
/// CONNECT headers when using -J"): <c>-J</c> sets <c>CURLOPT_SUPPRESS_CONNECT_HEADERS</c> and <c>--no-remote-header-name</c>
/// clears it, the last of the two spellings winning; measured with <c>curl --libcurl</c> 8.23.0 on 2026-12-05 (BL-6387).
/// </summary>
[TestClass]
public sealed class RemoteHeaderNameSuppressesConnectHeadersTests
{
    private const string Url = "http://127.0.0.1:41000/cd";

    [TestMethod]
    [DataRow(new[] { "-OJ", Url }, true)]
    [DataRow(new[] { "-J", "-O", Url }, true)]
    [DataRow(new[] { "--remote-header-name", "-O", Url }, true)]
    [DataRow(new[] { "-O", Url }, false)]
    [DataRow(new[] { "-J", "--no-remote-header-name", "-O", Url }, false)]
    [DataRow(new[] { "--suppress-connect-headers", "--no-remote-header-name", "-O", Url }, false)]
    [DataRow(new[] { "-J", "--no-suppress-connect-headers", "-O", Url }, false)]
    [DataRow(new[] { "--no-suppress-connect-headers", "-J", "-O", Url }, true)]
    [DataRow(new[] { "--suppress-connect-headers", "-O", Url }, true)]
    public void Parse_RemoteHeaderNameOrItsNegation_SetsSuppressConnectHeadersLikeCurl(string[] arguments, bool expected)
    {
        CommandLineParseResult result = CommandLineParser.Parse(arguments);

        Assert.IsTrue(result.IsAccepted);
        Assert.AreEqual(expected, result.Options.SuppressConnectHeaders);
    }
}
