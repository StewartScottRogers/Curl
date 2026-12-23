using Curl.Extended.Protocol.GoogleCloudStorage.Client;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.GoogleCloudStorage;

/// <summary>BL-7105: under <c>--ssl-reqd</c> a <c>gs://</c> transfer opens no connection without TLS (ADR-1752).</summary>
[TestClass]
public sealed class GcsSslRequiredTests
{
    [TestMethod]
    [DataRow("http://emulator:4443")]
    [DataRow("emulator:4443")]
    public async Task ExecuteAsync_SslRequiredAndPlainEmulator_FailsWithExit64BeforeConnecting(string emulator)
    {
        QueuedGcsConnector connector = new();

        TransferResult result = await DownloadAsync(connector, emulator, TransportSecurityLevel.Required);

        Assert.AreEqual(
            (CurlExitCode.UseSslFailed, "Requested SSL level failed: emulator:4443 is not TLS, which --ssl-reqd requires"),
            (result.ExitCode, result.ErrorMessage));
        Assert.IsEmpty(connector.Targets);
    }

    [TestMethod]
    [DataRow("https://emulator:4443", TransportSecurityLevel.Required)]
    [DataRow("http://emulator:4443", TransportSecurityLevel.None)]
    public async Task ExecuteAsync_TlsEndpointOrNotRequired_Connects(string emulator, TransportSecurityLevel level)
    {
        QueuedGcsConnector connector = new(QueuedGcsConnector.Ok("hello"));

        TransferResult result = await DownloadAsync(connector, emulator, level);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.HasCount(1, connector.Targets);
    }

    private static ValueTask<TransferResult> DownloadAsync(IConnector connector, string emulator, TransportSecurityLevel level) =>
        new GcsProtocolHandler(connector, name => name == "STORAGE_EMULATOR_HOST" ? emulator : null)
            .ExecuteAsync(new TransferContext { Url = CurlUrl.Parse("gs://bucket/key"), Output = new MemoryStream(), SslLevel = level });
}
