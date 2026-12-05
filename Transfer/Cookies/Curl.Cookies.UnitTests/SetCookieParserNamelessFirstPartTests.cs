using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Cookies;

/// <summary>
/// Pins what <see cref="SetCookieParser"/> does with a first part that has no name, as curl 8.23.0 does (BL-6274).
/// Measured on 2026-12-03 with the reference curl 8.23.0 (<c>Record-CurlExchange.ps1</c>, <c>curl -s -v</c>): the
/// <c>Set-Cookie</c> headers <c>;a=b</c> and <c>;=x;a=b</c>, and the <c>-b</c> file lines <c>Set-Cookie: =v;</c>,
/// <c>Set-Cookie: ;a=b</c> and <c>Set-Cookie: ;=x;a=b</c>, each print <c>* invalid cookie, dropped</c> and send no
/// <c>Cookie</c> header. A file line without the <c>Set-Cookie:</c> prefix, <c>=v;</c>, is read as a Netscape line and prints nothing.
/// </summary>
[TestClass]
public sealed class SetCookieParserNamelessFirstPartTests
{
    private const long Now = 1_790_458_978;

    private const string InvalidCookie = "invalid cookie, dropped";

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    [DataRow(";a=b")]
    [DataRow(";=x;a=b")]
    [DataRow("=v;")]
    [DataRow("=x;a=b")]
    [DataRow("\t=v")]
    [DataRow("")]
    public void Parse_NamelessFirstPart_DropsTheCookieAndReportsInvalidCookie(string header)
    {
        DateTimeOffset now = DateTimeOffset.FromUnixTimeSeconds(Now);
        CurlUrl url = CurlUrl.Parse("http://127.0.0.1/");
        Diagnostics.ArrangeText("Set-Cookie header", header);

        Cookie? cookie = SetCookieParser.Parse(header, url, now, out string? refusal);

        Diagnostics.ActText("parsed cookie name", cookie?.Name);
        Diagnostics.ActText("refusal", refusal);
        Diagnostics.AssertText("refusal", InvalidCookie, refusal);
        Assert.IsNull(cookie);
        Assert.AreEqual(InvalidCookie, refusal);
    }

    [TestMethod]
    [DataRow("=v;")]
    [DataRow(";a=b")]
    [DataRow(";=x;a=b")]
    [DataRow(";a=b; Secure")]
    [DataRow("=v; X=\u0001")]
    [DataRow(";;")]
    [DataRow("")]
    public void ParseFromCookieFile_NamelessFirstPart_DropsTheCookieAndReportsInvalidCookie(string header)
    {
        DateTimeOffset now = DateTimeOffset.FromUnixTimeSeconds(Now);
        Diagnostics.ArrangeText("cookie file line", header);

        Cookie? cookie = SetCookieParser.ParseFromCookieFile(header, now, out string? refusal);

        Diagnostics.ActText("parsed cookie name", cookie?.Name);
        Diagnostics.ActText("refusal", refusal);
        Diagnostics.AssertText("refusal", InvalidCookie, refusal);
        Assert.IsNull(cookie);
        Assert.AreEqual(InvalidCookie, refusal);
    }

    /// <summary>A nameless part after the first is still skipped silently, in a header and in a file line.</summary>
    [TestMethod]
    [DataRow("a=b;;Path=/q", "/q")]
    [DataRow("a=b; =x; Path=/q", "/q")]
    public void ParseFromCookieFile_NamelessLaterPart_StillKeepsTheCookieWithoutALine(string header, string expectedPath)
    {
        DateTimeOffset now = DateTimeOffset.FromUnixTimeSeconds(Now);
        Diagnostics.ArrangeText("cookie file line", header);

        Cookie? cookie = SetCookieParser.ParseFromCookieFile(header, now, out string? refusal);

        Diagnostics.ActText("parsed cookie name", cookie?.Name);
        Diagnostics.ActText("refusal", refusal);
        Diagnostics.AssertText("cookie name", "a", cookie?.Name);
        Diagnostics.AssertText("cookie path", expectedPath, cookie?.Path);
        Assert.AreEqual("a", cookie?.Name);
        Assert.AreEqual(expectedPath, cookie?.Path);
        Assert.IsNull(refusal);
    }
}
