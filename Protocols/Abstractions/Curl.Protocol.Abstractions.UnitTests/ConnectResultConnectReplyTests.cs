namespace Curl.Protocol.Abstractions;

/// <summary>Pins <see cref="ConnectResult.WithConnectReply" />, which a refused reconnect's failure carries (BL-7644).</summary>
[TestClass]
public sealed class ConnectResultConnectReplyTests
{
    [TestMethod]
    public void WithConnectReply_CopiesTheResultWithTheReply()
    {
        var result = ConnectResult.Failed(CurlExitCode.CouldntConnect, "Could not connect to server");

        var copy = result.WithConnectReply(407, 2, 100);

        Assert.AreEqual(407, copy.ProxyConnectResponseCode);
        Assert.AreEqual(2, copy.ConnectReplyHeadersStored);
        Assert.AreEqual(100, copy.ProxyConnectHeaderBytes);
        Assert.AreEqual(0, result.ProxyConnectResponseCode);
        Assert.AreEqual(result.ErrorMessage, copy.ErrorMessage);
    }
}
