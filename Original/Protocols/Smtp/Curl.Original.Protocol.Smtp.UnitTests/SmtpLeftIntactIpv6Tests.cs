namespace Curl.Original.Protocol.Smtp;

[TestClass]
public sealed class SmtpLeftIntactIpv6Tests
{
    [TestMethod]
    public void LeftIntactLine_Ipv6Host_WritesTheHostInBrackets() =>
        Assert.AreEqual("Connection #0 to host [::1]:8021 left intact", SmtpConnectionInfoLines.LeftIntact(0, "::1", 8021));
}
