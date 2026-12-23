using Curl.Extended.Protocol.AzureStorage.Client;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.AzureStorage;

/// <summary>BL-7105: under <c>--ssl-reqd</c> an Azure Storage transfer opens no connection without TLS (ADR-1752).</summary>
[TestClass]
public sealed class AzureStorageSslRequiredTests
{
    [TestMethod]
    public async Task ExecuteAsync_SslRequiredAndAbfs_FailsWithExit64BeforeConnecting()
    {
        QueuedAzureStorageConnector connector = new();

        TransferResult result = await DownloadAsync(connector, "abfs://filesystem@account/path", TransportSecurityLevel.Required);

        Assert.AreEqual(
            (CurlExitCode.UseSslFailed, "Requested SSL level failed: account.dfs.core.windows.net:80 is not TLS, which --ssl-reqd requires"),
            (result.ExitCode, result.ErrorMessage));
        Assert.IsEmpty(connector.Targets);
    }

    [TestMethod]
    [DataRow("abfss://filesystem@account/path", TransportSecurityLevel.Required)]
    [DataRow("az://account/container/blob", TransportSecurityLevel.Required)]
    [DataRow("abfs://filesystem@account/path", TransportSecurityLevel.None)]
    public async Task ExecuteAsync_TlsSchemeOrNotRequired_Connects(string url, TransportSecurityLevel level)
    {
        QueuedAzureStorageConnector connector = new(QueuedAzureStorageConnector.Reply("hello"));

        TransferResult result = await DownloadAsync(connector, url, level);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.HasCount(1, connector.Targets);
    }

    private static ValueTask<TransferResult> DownloadAsync(IConnector connector, string url, TransportSecurityLevel level) =>
        new AzureStorageProtocolHandler(connector, _ => null, 4 * 1024 * 1024, 50000)
            .ExecuteAsync(new TransferContext { Url = CurlUrl.Parse(url), Output = new MemoryStream(), SslLevel = level });
}
