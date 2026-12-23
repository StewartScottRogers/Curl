namespace Curl.Protocol.Abstractions;

/// <summary>
/// Pins <see cref="HttpProxyTunnelEndedException" /> and how <see cref="CurlSocketErrorText" /> words it (STD-523): the
/// message curl prints for the proxy's end of an HTTP/2 tunnel, or none so the caller keeps its own text.
/// </summary>
[TestClass]
public sealed class HttpProxyTunnelEndedExceptionTests
{
    private const string StreamReset = "HTTP/2 stream 1 reset by server (error 0x7 REFUSED_STREAM)";

    [TestMethod]
    public void WithAMessageOfCurls_IsAnIOExceptionCarryingIt()
    {
        var failure = new HttpProxyTunnelEndedException(StreamReset);

        Assert.IsInstanceOfType<IOException>(failure);
        Assert.AreEqual(StreamReset, failure.Message);
        Assert.AreEqual(StreamReset, failure.CurlMessage);
    }

    [TestMethod]
    public void WithNoMessageOfCurls_SaysWhatHappenedAndHasNoCurlMessage()
    {
        var failure = new HttpProxyTunnelEndedException(null);

        Assert.AreEqual("The HTTP proxy closed the HTTP/2 tunnel.", failure.Message);
        Assert.IsNull(failure.CurlMessage);
    }

    [TestMethod]
    [DataRow(StreamReset)]
    [DataRow(null)]
    public void ReceiveFailure_OfTheTunnelsEnd_IsCurlsMessageOnEveryPlatform(string? curlMessage)
    {
        var failure = new HttpProxyTunnelEndedException(curlMessage);

        Assert.AreEqual(curlMessage, CurlSocketErrorText.ReceiveFailure(failure));
        Assert.AreEqual(curlMessage, CurlSocketErrorText.ReceiveFailure(failure, isWindows: true));
        Assert.AreEqual(curlMessage, CurlSocketErrorText.ReceiveFailure(failure, isWindows: false));
    }
}
