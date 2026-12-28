using Curl.Testing;

namespace Curl.Engine;

/// <summary>
/// Pins <see cref="OriginUrlCredentials.Strip" /> to every row of curl 8.22.0's
/// <c>tests/tunit/tool1621.c</c> table, all build conditions on: an unsupported scheme or a bad host
/// name gives <see langword="null" />, and otherwise the user name and password go and the URL comes
/// back normalised (ADR-0482).
/// </summary>
[TestClass]
public sealed class OriginUrlCredentialsTests
{
    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    [DataRow("pop3s://foo@example.com", "pop3s://example.com/")]
    [DataRow("ldap://foo@example.com", "ldap://example.com/")]
    [DataRow("https://foo@example.com", "https://example.com/")]
    [DataRow("https://localhost:45", "https://localhost:45/")]
    [DataRow("https://foo@localhost:45", "https://localhost:45/")]
    [DataRow("https://user:pass@localhost:45", "https://localhost:45/")]
    [DataRow("http://daniel:password@localhost", "http://localhost/")]
    [DataRow("http://daniel@localhost", "http://localhost/")]
    [DataRow("http://localhost/", "http://localhost/")]
    [DataRow("http://host/@path/", "http://host/@path/")]
    [DataRow("http://emptypw:@host/", "http://host/")]
    [DataRow("http://:emptyuser@host/", "http://host/")]
    [DataRow("http://odd%40user@host/", "http://host/")]
    [DataRow("http://odder%3auser@host/", "http://host/")]
    public void Strip_Tool1621Row_RemovesTheCredentialsAndNormalises(string url, string expected)
    {
        Diagnostics.Arrange("url", url);

        string? actual = OriginUrlCredentials.Strip(url);
        Diagnostics.Act("stripped", actual ?? "(null)");

        Diagnostics.Diff("stripped", expected, actual ?? "(null)");
        Assert.AreEqual(expected, actual);
    }

    [TestMethod]
    [DataRow("ninja://foo@example.com")]
    [DataRow("http://odd%40host/")]
    [DataRow("http://user@odd%40host/")]
    [DataRow("http://only%40one%40host/")]
    public void Strip_Tool1621RowCurlRejects_ReturnsNull(string url)
    {
        Diagnostics.Arrange("url", url);

        string? actual = OriginUrlCredentials.Strip(url);
        Diagnostics.Act("stripped", actual ?? "(null)");

        Diagnostics.Assert("stripped", "(null)", actual ?? "(null)");
        Assert.IsNull(actual);
    }

    [TestMethod]
    [DataRow(null, null, DisplayName = "none")]
    [DataRow("http://u:p@h/x", "http://h/x", DisplayName = "credentials go")]
    [DataRow("http://h/x?a=b", "http://h/x?a=b", DisplayName = "no credentials: as it was")]
    [DataRow("ninja://u@h/", "ninja://h/", DisplayName = "an unsupported scheme: credentials go (STD-636)")]
    [DataRow("x://u:p@h:81/b?q", "x://h:81/b?q", DisplayName = "a one-letter scheme: credentials go (STD-636)")]
    [DataRow("http://u@h h/", "http://u@h h/", DisplayName = "a URL the URL API rejects: as it was")]
    [DataRow("mailto:x@y", "mailto:x@y", DisplayName = "no authority: as it was")]
    [DataRow("foo:bar@127.0.0.1:1/echo", "foo:bar@127.0.0.1:1/echo", DisplayName = "no authority, user information look-alike: as it was")]
    public void WithoutCredentialsOf_Url_StripsOnlyAnAuthoritysCredentials(string? url, string? expected) =>
        Assert.AreEqual(expected, OriginUrlCredentials.WithoutCredentialsOf(url));

    [TestMethod]
    [DataRow(null, null, DisplayName = "none")]
    [DataRow("ABFSS://fs@acct/x", "ABFSS://fs@acct/x", DisplayName = "a scheme the host serves: as it was")]
    [DataRow("abfssx://fs@acct/x", "abfssx://acct/x", DisplayName = "another scheme: credentials go")]
    public void EffectiveUrlOf_HostServesAbfss_KeepsOnlyThatSchemesUrlWhole(string? url, string? expected) =>
        Assert.AreEqual(expected, OriginUrlCredentials.EffectiveUrlOf(url, ["abfs", "abfss"]));
}
