namespace Curl.Original.Protocol.Http;

[TestClass]
public sealed class HttpConnectionInfoLinesLeftIntactTests
{
    [TestMethod]
    [DataRow("::1", "Connection #0 to host [::1]:81 left intact")]
    [DataRow("[::1]", "Connection #0 to host [::1]:81 left intact")]
    [DataRow("h.example", "Connection #0 to host h.example:81 left intact")]
    public void LeftIntact_BracketsAnIpv6HostOnce(string host, string expected)
    {
        // curl 8.24.0 -v http://[::1]:81/ through socks5h (STD-562).
        Assert.AreEqual(expected, HttpConnectionInfoLines.LeftIntact(0, host, 81));
    }
}
