namespace Curl.Protocol.Abstractions;

/// <summary>Pins <see cref="ConnectResult.ReconnectCount" />, which a transfer's <c>%{num_connects}</c> adds (STD-377).</summary>
[TestClass]
public sealed class ConnectResultStd377Tests
{
    [TestMethod]
    public void WithReconnectCount_CopiesTheResultWithTheCount()
    {
        var result = ConnectResult.Failed(CurlExitCode.CouldntConnect, "Could not connect to server");

        var copy = result.WithReconnectCount(2);

        Assert.AreEqual(2, copy.ReconnectCount);
        Assert.AreEqual(0, result.ReconnectCount);
        Assert.AreEqual(result.ErrorMessage, copy.ErrorMessage);
    }
}
