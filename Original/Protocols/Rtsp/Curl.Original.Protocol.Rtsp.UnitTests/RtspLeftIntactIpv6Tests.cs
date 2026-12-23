namespace Curl.Original.Protocol.Rtsp;

[TestClass]
public sealed class RtspLeftIntactIpv6Tests
{
    [TestMethod]
    public void LeftIntactLine_Ipv6Host_WritesTheHostInBrackets() =>
        Assert.AreEqual("Connection #0 to host [::1]:8021 left intact", RtspVerboseLines.LeftIntact(0, "::1", 8021));
}
