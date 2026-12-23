namespace Curl.Original.Protocol.Pop3;

[TestClass]
public sealed class Pop3LeftIntactIpv6Tests
{
    [TestMethod]
    public void LeftIntactLine_Ipv6Host_WritesTheHostInBrackets() =>
        Assert.AreEqual("Connection #0 to host [::1]:8021 left intact", Pop3ConnectionInfoLines.LeftIntact(0, "::1", 8021));
}
