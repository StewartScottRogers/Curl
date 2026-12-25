using Curl.Cookies.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Cookies;

/// <summary>
/// Pins the Public Suffix List check on cookies loaded from a <c>-b</c> file (BL-7195, upstream test409). Measured on
/// curl 8.24.0 (mingw, libpsl 0.23.3) on 2026-12-24: <c>Record-CurlExchange.ps1</c> ran
/// <c>curl -v -b jar -c out.jar --resolve &lt;host&gt;:&lt;port&gt;:127.0.0.1 http://&lt;host&gt;:&lt;port&gt;/</c>.
/// A cookie whose domain is a public suffix is kept, host-only, and no <c>-v</c> line says so; curl 8.22.0 dropped it.
/// </summary>
public sealed partial class CookieStoreTests
{
    [TestMethod]
    public void LoadCookieFile_TailmatchingPublicSuffixCookie_IsNotSentToASubdomain()
    {
        const string file = ".co.uk\tTRUE\t/\tFALSE\t0\tbad\tnot-allowed\nfoo.co.uk\tFALSE\t/\tFALSE\t0\tgood\tallowed\n";
        CookieStore store = new();
        Diagnostics.ArrangeText("cookie file", file);

        store.LoadCookieFile(new StringReader(file), discardSessionCookies: false, Now, new RecordingTransferEvents());
        string? header = store.GetCookieHeader(CurlUrl.Parse("http://foo.co.uk/409"), secure: false, Now);
        Diagnostics.Act("Cookie header", header);

        Diagnostics.Assert("Cookie header", "good=allowed", header);
        Assert.AreEqual("good=allowed", header);
    }

    [TestMethod]
    [DataRow(".intranet\tTRUE", "intranet", DisplayName = "A single label with a leading dot (STD-621)")]
    [DataRow(".test\tTRUE", "test", DisplayName = "A reserved single label")]
    [DataRow("intranet.\tTRUE", "intranet.", DisplayName = "A single label with a trailing dot")]
    [DataRow("co.uk\tFALSE", "co.uk", DisplayName = "A host-only public suffix")]
    [DataRow("co.uk\tTRUE", "co.uk", DisplayName = "A tailmatching public suffix without a leading dot")]
    [DataRow(".uk\tTRUE", "uk", DisplayName = "A top-level domain")]
    [DataRow(".CO.UK\tTRUE", "CO.UK", DisplayName = "A public suffix in upper case")]
    [DataRow(".github.io\tTRUE", "github.io", DisplayName = "A private-section suffix")]
    [DataRow(".foo.ck\tTRUE", "foo.ck", DisplayName = "A child of a wildcard rule")]
    [DataRow(".localhost\tTRUE", "localhost", DisplayName = "localhost")]
    [DataRow("[::1]\tTRUE", "[::1]", DisplayName = "A bracketed IPv6 address, which is one label to the list")]
    public void LoadCookieFile_DomainIsAPublicSuffix_StoresTheCookieHostOnlyAndSaysNothing(string domainFields, string domain)
    {
        Cookie? stored = LoadSingleCookie($"{domainFields}\t/\tFALSE\t0\tn\tv\n", out RecordingTransferEvents events);

        Diagnostics.Assert("domain", domain, stored?.Domain);
        Assert.AreEqual(domain, stored?.Domain);
        Assert.IsFalse(stored!.IncludesSubdomains);
        Assert.IsEmpty(events.Info);
    }

    [TestMethod]
    [DataRow(".example.com\tTRUE", DisplayName = "A registrable domain")]
    [DataRow(".foo.co.uk\tTRUE", DisplayName = "A registrable domain under a public suffix")]
    [DataRow(".a.intranet\tTRUE", DisplayName = "A name under a single label")]
    [DataRow(".www.ck\tTRUE", DisplayName = "A wildcard rule's exception")]
    [DataRow("1.2.3.4\tTRUE", DisplayName = "An IPv4 address")]
    [DataRow("::1\tTRUE", DisplayName = "An unbracketed IPv6 address")]
    [DataRow("1.2\tTRUE", DisplayName = "A two-part number, not a public suffix")]
    public void LoadCookieFile_DomainIsNotAPublicSuffix_KeepsItsSubdomains(string domainFields)
    {
        Cookie? stored = LoadSingleCookie($"{domainFields}\t/\tFALSE\t0\tn\tv\n", out RecordingTransferEvents events);

        Diagnostics.Assert("includes subdomains", true, stored?.IncludesSubdomains);
        Assert.IsTrue(stored?.IncludesSubdomains);
        Assert.IsEmpty(events.Info);
    }

    [TestMethod]
    [DataRow("Set-Cookie: n=v; Domain=intranet\n", "intranet", DisplayName = "A single label")]
    [DataRow("Set-Cookie: n=v; Domain=co.uk\n", "co.uk", DisplayName = "A public suffix")]
    public void LoadCookieFile_SetCookieLineForAPublicSuffix_StoresTheCookieHostOnly(string file, string domain)
    {
        Cookie? stored = LoadSingleCookie(file, out _);

        Diagnostics.Assert("domain", domain, stored?.Domain);
        Assert.AreEqual(domain, stored?.Domain);
        Assert.IsFalse(stored!.IncludesSubdomains);
    }

    [TestMethod]
    public void LoadCookieFile_SetCookieLineWithoutADomain_IsStored() =>
        Assert.IsNull(LoadSingleCookie("Set-Cookie: n=v\n", out _)?.Domain);

    [TestMethod]
    [DataRow("intranet", "in=1", DisplayName = "Sent to the single label itself")]
    [DataRow("a.intranet", null, DisplayName = "Not sent to a name under it")]
    public void LoadCookieFile_SingleLabelCookie_IsSentToThatHostOnly(string host, string? expected)
    {
        const string file = ".intranet\tTRUE\t/\tFALSE\t0\tin\t1\n";
        CookieStore store = new();
        Diagnostics.ArrangeText("cookie file", file);

        store.LoadCookieFile(new StringReader(file), discardSessionCookies: false, Now, new RecordingTransferEvents());
        string? header = store.GetCookieHeader(CurlUrl.Parse($"http://{host}/"), secure: false, Now);
        Diagnostics.Act("Cookie header", header);

        Assert.AreEqual(expected, header);
    }

    [TestMethod]
    [DataRow(".\tTRUE", DisplayName = "Only a dot")]
    [DataRow("\tTRUE", DisplayName = "Empty")]
    public void LoadCookieFile_EmptyDomain_DropsTheCookieSilently(string domainFields)
    {
        Cookie? stored = LoadSingleCookie($"{domainFields}\t/\tFALSE\t0\tn\tv\n", out RecordingTransferEvents events);

        Assert.IsNull(stored);
        Assert.IsEmpty(events.Info);
    }

    [TestMethod]
    public void LoadCookieFile_DomainLongerThan255Characters_DropsTheCookieAndReportsIt()
    {
        string domain = string.Join('.', Enumerable.Repeat("abcdefghij", 24)) + ".example.com";

        Cookie? stored = LoadSingleCookie($"{domain}\tFALSE\t/\tFALSE\t0\tn\tv\n", out RecordingTransferEvents events);

        Assert.IsNull(stored);
        CollectionAssert.AreEqual(new[] { $"cookie 'n' dropped, domain '[file]' must not set cookies for '{domain}'" }, events.Info);
    }

    private Cookie? LoadSingleCookie(string file, out RecordingTransferEvents events)
    {
        events = new RecordingTransferEvents();
        CookieStore store = new();
        Diagnostics.ArrangeText("cookie file", file);

        store.LoadCookieFile(new StringReader(file), discardSessionCookies: false, Now, events);
        Diagnostics.ActCookies("stored cookies", store.Cookies);
        return store.Cookies.SingleOrDefault();
    }
}
