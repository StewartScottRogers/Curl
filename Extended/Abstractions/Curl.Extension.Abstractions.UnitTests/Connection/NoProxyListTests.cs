namespace Curl.Extension.Abstractions.Connection;

/// <summary>A host an extension connects to on its own is matched against the no-proxy list as curl 8.21.0's <c>Curl_check_noproxy</c> matches it (ADR-1290, ADR-1621).</summary>
[TestClass]
public sealed class NoProxyListTests
{
    [TestMethod]
    [DataRow("*", "anything.example")]
    [DataRow("example.com", "example.com")]
    [DataRow("example.com", "www.example.com")]
    [DataRow(".example.com", "www.example.com")]
    [DataRow("example.com.", "example.com")]
    [DataRow("example.com", "example.com.")]
    [DataRow("EXAMPLE.com", "Example.COM")]
    [DataRow(" other.test , example.com", "example.com")]
    [DataRow(",,example.com", "example.com")]
    [DataRow("127.0.0.1", "127.0.0.1")]
    [DataRow("10.0.0.0/8", "10.1.2.3")]
    [DataRow("192.168.0.0/23", "192.168.1.9")]
    [DataRow("::1", "[::1]")]
    [DataRow("2001:db8::/32", "2001:db8::5")]
    [DataRow("10.0.0.0/0", "10.0.0.0")]
    [DataRow("10.0.0.5/32", "10.0.0.5")]
    [DataRow("2001:db8::1/128", "2001:db8::1")]
    public void Exempts_HostTheListExempts_IsTrue(string noProxy, string host) =>
        Assert.IsTrue(NoProxyList.Exempts(host, noProxy));

    [TestMethod]
    [DataRow(null, "example.com")]
    [DataRow("", "example.com")]
    [DataRow("*,example.org", "example.com")]
    [DataRow("example.com", "nonexample.com")]
    [DataRow("www.example.com", "example.com")]
    [DataRow("foo example.com", "example.com")]
    [DataRow("localhost", "127.0.0.1")]
    [DataRow("127.0.0.1", "127.0.0.2")]
    [DataRow("10.0.0.0/x", "10.0.0.1")]
    [DataRow("10.0.0.0/33", "10.0.0.1")]
    [DataRow("192.168.0.0/23", "192.168.2.1")]
    [DataRow("::1", "127.0.0.1")]
    [DataRow("[::1]", "[::1]")]
    [DataRow("fe80::1%eth0", "fe80::1")]
    [DataRow("127.0.0.1", "127.000.0.1")]
    [DataRow("127.0.0.1", "1270.0.0.1")]
    [DataRow("127.0.0.1", "127..0.1")]
    [DataRow("127.0.0.1", "127.0.0.256")]
    public void Exempts_HostTheListDoesNotExempt_IsFalse(string? noProxy, string host) =>
        Assert.IsFalse(NoProxyList.Exempts(host, noProxy));

    [TestMethod]
    public void Exempts_NullHost_Throws() =>
        Assert.ThrowsExactly<ArgumentNullException>(() => NoProxyList.Exempts(null!, "*"));
}
