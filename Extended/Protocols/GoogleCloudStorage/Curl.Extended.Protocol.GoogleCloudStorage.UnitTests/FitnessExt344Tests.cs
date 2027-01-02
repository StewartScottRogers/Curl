using Curl.Extended.Protocol.GoogleCloudStorage.Client;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.GoogleCloudStorage;

/// <summary>EXT-344 (ADR-2048): a <c>gs://</c> URL that names a port ends with exit 3 before any connection.</summary>
[TestClass]
public sealed class FitnessExt344Tests
{
    [TestMethod]
    [DataRow("gs://localhost:9000/bkt/k", null)]
    [DataRow("gs://127.0.0.1:9999/b/k", "http://emulator:4443")]
    [DataRow("gs://u:p@bucket:443/k", null)]
    public async Task ExecuteAsync_UrlNamesAPort_FailsWithExit3AndOpensNoConnection(string url, string? emulatorHost)
    {
        QueuedGcsConnector connector = new();
        GcsProtocolHandler handler = new(connector, name => name == "STORAGE_EMULATOR_HOST" ? emulatorHost : null);

        TransferResult result = await handler.ExecuteAsync(new TransferContext { Url = CurlUrl.Parse(url), Output = new MemoryStream() });

        Assert.AreEqual(
            (CurlExitCode.UrlMalformat, "A gs:// URL takes no port, its host is the bucket: name another server with STORAGE_EMULATOR_HOST"),
            (result.ExitCode, result.ErrorMessage));
        Assert.AreEqual(0, connector.Targets.Count);
    }
}
