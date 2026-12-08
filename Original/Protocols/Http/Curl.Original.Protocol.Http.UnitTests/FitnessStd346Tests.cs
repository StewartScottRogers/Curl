using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Pins STD-346 on <see cref="HttpProtocolHandler" />: the connect target it builds dials the
/// <c>xn--</c> form of the URL's host and also carries the host as the URL spelled it, which curl's
/// OpenSSL build names in a certificate host name mismatch (measured with WSL curl 8.18.0).
/// </summary>
[TestClass]
public sealed class FitnessStd346Tests
{
    [TestMethod]
    [DataRow("https://café.test:443/", "xn--caf-dma.test", "café.test")]
    [DataRow("https://CAFÉ.test:443/", "xn--caf-dma.test", "CAFÉ.test")]
    [DataRow("https://caf%C3%A9.test:443/", "xn--caf-dma.test", "café.test")]
    [DataRow("https://xn--caf-dma.test:443/", "xn--caf-dma.test", null)]
    [DataRow("https://LOCAL.test:443/", "LOCAL.test", null)]
    [DataRow("https://[::1]:443/", "::1", null)]
    public async Task ExecuteAsync_HostSpelling_DialsTheAsciiHostAndCarriesTheTypedOneOnlyForAConvertedName(string url, string dialedHost, string? typedHost)
    {
        QueueConnector connector = new(ConnectResult.Failed(CurlExitCode.CouldntConnect, "refused"));

        await new HttpProtocolHandler(connector, new SilentAuthenticator()).ExecuteAsync(
            new TransferContext { Url = CurlUrl.Parse(url), Output = new MemoryStream(), Events = new RecordingTransferEvents(), Http = new HttpRequestOptions() });

        Assert.AreEqual(dialedHost, connector.Targets[0].Host);
        Assert.AreEqual(typedHost, connector.Targets[0].TlsDisplayHost);
    }
}
