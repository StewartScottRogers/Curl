namespace Curl.Original.Protocol.Ftp;

[TestClass]
public sealed class FtpLeftIntactIpv6Tests
{
    [TestMethod]
    public void LeftIntactLine_Ipv6Host_WritesTheHostInBrackets() =>
        Assert.AreEqual("Connection #0 to host [::1]:8021 left intact", FtpTransferMessages.ConnectionLeftIntact(0, "::1", 8021));
}
