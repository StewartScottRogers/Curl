namespace Curl.Extension.CodeGeneration.UnitTests;

/// <summary>
/// Fitness finding EXT-356 (ADR-2059): <c>HttpClient</c> and <c>Invoke-RestMethod</c> send a <c>Cookie</c> field wherever a
/// redirect leads and curl does not, so code that sends one follows no redirect and says so.
/// </summary>
[TestClass]
public sealed class CookieRedirectTests
{
    private const string LeftOut = "Left out: " + GeneratedRequest.CookieRedirectOmission + "\n";

    [TestMethod]
    [DataRow("Cookie", -1)]
    [DataRow("cookie", 5)]
    public void For_ACookieUnderL_FollowsNoRedirectAndSaysSo(string name, int maxRedirects)
    {
        GeneratedRequest[] requests = [Request(name, followRedirects: true, maxRedirects)];

        string program = CSharpProgram.For(requests);
        string script = PowerShellScript.For(requests);

        Assert.Contains("// " + LeftOut, program);
        Assert.Contains("AllowAutoRedirect = false,\n    AutomaticDecompression", program);
        Assert.Contains("# " + LeftOut, script);
        Assert.Contains(" -MaximumRedirection 0 ", script);
    }

    [TestMethod]
    [DataRow(false, -1)]
    [DataRow(true, 0)]
    public void For_ACookieWhereCurlFollowsNoRedirectEither_SaysNothing(bool followRedirects, int maxRedirects)
    {
        GeneratedRequest[] requests = [Request("Cookie", followRedirects, maxRedirects)];

        string program = CSharpProgram.For(requests);
        string script = PowerShellScript.For(requests);

        Assert.DoesNotContain(LeftOut, program);
        Assert.Contains("AllowAutoRedirect = false,\n", program);
        Assert.DoesNotContain(LeftOut, script);
        Assert.Contains(" -MaximumRedirection 0 ", script);
    }

    [TestMethod]
    public void For_ACookieOnALaterRequestOnly_KeepsTheSharedHandlerFromFollowing()
    {
        GeneratedRequest[] requests = [Request("X-Trace", followRedirects: true, 5), Request("Cookie", followRedirects: false, 5)];

        string program = CSharpProgram.For(requests);
        string script = PowerShellScript.For(requests);

        Assert.Contains("// " + LeftOut, program);
        Assert.Contains("AllowAutoRedirect = false,\n", program);
        Assert.Contains(" -MaximumRedirection 5 ", script, "the script sends each request on its own");
    }

    [TestMethod]
    public void From_BStringsAndAnHCookie_BothCarryACookie()
    {
        Assert.IsTrue(From(new HttpRequestOptions { CookieStrings = "s=x" }).CarriesCookie);
        Assert.IsTrue(From(new HttpRequestOptions { Headers = ["cookie: s=x"] }).CarriesCookie);
        Assert.IsFalse(From(new HttpRequestOptions { Headers = ["X-Cookie: s=x"] }).CarriesCookie);
    }

    private static GeneratedRequest Request(string headerName, bool followRedirects, int maxRedirects) =>
        new("GET", "http://example.com/", [new(headerName, "s=SECRETC")], null, followRedirects, maxRedirects, false);

    private static GeneratedRequest From(HttpRequestOptions http) =>
        GeneratedRequest.From(new TransferContext { Url = CurlUrl.Parse("http://example.com/"), Output = new MemoryStream(), Http = http });
}
