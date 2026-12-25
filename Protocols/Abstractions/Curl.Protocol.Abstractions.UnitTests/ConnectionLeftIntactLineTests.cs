namespace Curl.Protocol.Abstractions;

[TestClass]
public sealed class ConnectionLeftIntactLineTests
{
    [TestMethod]
    [DataRow("example.com", "Connection #2 to host example.com:8021 left intact")]
    [DataRow("::1", "Connection #2 to host [::1]:8021 left intact")]
    [DataRow("[::1]", "Connection #2 to host [::1]:8021 left intact")]
    public void Format_Host_BracketsAnIpv6AddressOnce(string host, string expected) =>
        Assert.AreEqual(expected, ConnectionLeftIntactLine.Format(2, host, 8021));
}
