using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.GoogleCloudStorage.Client;

/// <summary>Pins that a <c>gs://</c> transfer's report names the server it contacted, not the bucket (EXT-186, BL-6674, ADR-1587).</summary>
[TestClass]
public sealed class FitnessExt186Tests
{
    [TestMethod]
    public async Task ExecuteAsync_EmulatorHost_ReportsItsHostAndPort()
    {
        TransferResult result = await RunAsync("https://127.0.0.1:27011");

        Assert.AreEqual("127.0.0.1", result.Report!.ServerHost);
        Assert.AreEqual(27011, result.Report.ServerPort);
    }

    [TestMethod]
    public async Task ExecuteAsync_NoEmulator_ReportsTheStorageHostOnPort443()
    {
        TransferResult result = await RunAsync(null);

        Assert.AreEqual("storage.googleapis.com", result.Report!.ServerHost);
        Assert.AreEqual(443, result.Report.ServerPort);
    }

    private static async Task<TransferResult> RunAsync(string? emulatorHost)
    {
        GcsProtocolHandler handler = new(new QueuedGcsConnector(QueuedGcsConnector.Ok("data")), name => name == "STORAGE_EMULATOR_HOST" ? emulatorHost : null);
        return await handler.ExecuteAsync(new TransferContext
        {
            Url = CurlUrl.Parse("gs://bkt/k1"),
            Output = new MemoryStream(),
        });
    }
}
