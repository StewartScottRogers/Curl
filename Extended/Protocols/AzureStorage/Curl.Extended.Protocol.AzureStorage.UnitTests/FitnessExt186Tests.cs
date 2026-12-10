using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.AzureStorage.Client;

/// <summary>Pins that an <c>abfss://</c> transfer's report names the service host it contacted, not the account (EXT-186, BL-6591, ADR-1587).</summary>
[TestClass]
public sealed class FitnessExt186Tests
{
    [TestMethod]
    public async Task ExecuteAsync_AbfssUrl_ReportsTheServiceHostAndPort()
    {
        QueuedAzureStorageConnector connector = new(QueuedAzureStorageConnector.Reply("data"));
        TransferContext context = new() { Url = CurlUrl.Parse("abfss://myfilesystem@acct/k1"), Output = new MemoryStream() };

        TransferResult result = await new AzureStorageProtocolHandler(connector, _ => null, 8, 8).ExecuteAsync(context);

        Assert.AreEqual("acct.dfs.core.windows.net", result.Report!.ServerHost);
        Assert.AreEqual(443, result.Report.ServerPort);
    }
}
