namespace Curl.Ssh;

[TestClass]
public sealed class SshLeftIntactIpv6Tests
{
    [TestMethod]
    public void LeftIntactLine_Ipv6Host_WritesTheHostInBrackets() =>
        Assert.AreEqual("Connection #0 to host [::1]:8021 left intact", SshInfoLines.ConnectionLeftIntact(0, "::1", 8021));
}
