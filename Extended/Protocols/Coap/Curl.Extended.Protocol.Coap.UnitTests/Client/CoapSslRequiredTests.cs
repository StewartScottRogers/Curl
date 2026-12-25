using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Coap.Client;

/// <summary>Checks that <c>--ssl-reqd</c> never lets <c>coap://</c> send anything (ADR-1704, EXT-264).</summary>
[TestClass]
public sealed class CoapSslRequiredTests
{
    [TestMethod]
    public async Task ExecuteAsync_SslReqdOnCoap_FailsWithExit64BeforeOpeningAChannel()
    {
        CountingFailingDatagramConnector connector = new();

        TransferResult result = await RunAsync(connector, "coap://h/x", TransportSecurityLevel.Required);

        Assert.AreEqual(CurlExitCode.UseSslFailed, result.ExitCode);
        Assert.AreEqual("Requested SSL level failed: coap:// cannot give the TLS --ssl-reqd requires; use coaps://", result.ErrorMessage);
        Assert.AreEqual(0, connector.Opens);
    }

    [TestMethod]
    [DataRow("coap://h/x", TransportSecurityLevel.Try)]
    [DataRow("coaps://h/x", TransportSecurityLevel.Required)]
    public async Task ExecuteAsync_NoRequirementOrTheDtlsScheme_GoesOnToOpenAChannel(string url, TransportSecurityLevel level)
    {
        CountingFailingDatagramConnector connector = new();

        TransferResult result = await RunAsync(connector, url, level);

        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode);
        Assert.AreEqual(1, connector.Opens);
    }

    private static async Task<TransferResult> RunAsync(IDatagramConnector connector, string url, TransportSecurityLevel level) =>
        await new CoapProtocolHandler(connector, length => new byte[length], null!).ExecuteAsync(new TransferContext
        {
            Url = CurlUrl.Parse(url),
            Output = new MemoryStream(),
            SslLevel = level,
        });

    private sealed class CountingFailingDatagramConnector : IDatagramConnector
    {
        public int Opens { get; private set; }

        public ValueTask<DatagramOpenResult> OpenAsync(string host, int port, CancellationToken cancellationToken)
        {
            Opens++;
            return ValueTask.FromResult(DatagramOpenResult.Failed(CurlExitCode.CouldntConnect, "no server"));
        }
    }
}
