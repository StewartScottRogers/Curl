namespace Curl.Original.Protocol.Imap;

[TestClass]
public sealed class ImapLeftIntactIpv6Tests
{
    [TestMethod]
    public void LeftIntactLine_Ipv6Host_WritesTheHostInBrackets() =>
        Assert.AreEqual("Connection #0 to host [::1]:8021 left intact", ImapInfoLines.LeftIntact(0, "::1", 8021));
}
