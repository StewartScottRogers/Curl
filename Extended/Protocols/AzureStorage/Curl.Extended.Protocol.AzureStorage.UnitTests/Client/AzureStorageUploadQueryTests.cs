using System.Text;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.AzureStorage.Client;

/// <summary>
/// Pins that <c>-X DELETE</c> with a sub-resource query never deletes the blob (ADR-1799), and that <c>-T</c> to an <c>az://</c> or <c>abfs://</c> URL whose query selects a sub-resource changes only that
/// sub-resource or is refused, never writing or truncating the object, and that a SAS token in the query is still sent
/// (BL-7079, ADR-1700, BL-7163, ADR-1799).
/// </summary>
[TestClass]
public sealed class AzureStorageUploadQueryTests
{
    [TestMethod]
    [DataRow("az://account/container/blob?comp=tags", "comp", "<t/>")]
    [DataRow("az://account/container/blob?comp=metadata", "comp", "")]
    [DataRow("az://account/container/blob?comp=properties", "comp", "abc")]
    [DataRow("az://account/container/blob?comp=immutabilityPolicies", "comp", "abc")]
    [DataRow("az://account/container/blob?comp=tags", "comp", "0123456789")]
    [DataRow("az://account/container/blob?sv=2025-01-05&%43omp=metadata&sig=abc", "comp", "01234567")]
    [DataRow("az://account/container/blob?restype=container", "restype", "abc")]
    [DataRow("az://account/container/blob?snapshot=s1", "snapshot", "abc")]
    [DataRow("az://account/container/blob?versionid=v1", "versionid", "0123456789")]
    public async Task ExecuteAsync_BlobUploadWithASubResourceQuery_IsRefusedBeforeConnecting(string url, string name, string content)
    {
        QueuedAzureStorageConnector connector = new();

        TransferResult result = await ExecuteUploadAsync(connector, url, content);

        Assert.AreEqual(CurlExitCode.NotBuiltIn, result.ExitCode);
        Assert.AreEqual($"az:// does not support ?{name} on an upload, which writes the blob", result.ErrorMessage);
        Assert.IsEmpty(connector.Targets);
    }

    [TestMethod]
    [DataRow("az://account/container/blob?comp=tags", "comp")]
    [DataRow("az://account/container/blob?comp=metadata", "comp")]
    [DataRow("az://account/container/blob?sig=abc&%52estype=container", "restype")]
    public async Task ExecuteAsync_BlobDeleteWithASubResourceQuery_IsRefusedBeforeConnecting(string url, string name)
    {
        QueuedAzureStorageConnector connector = new();

        TransferResult result = await ExecuteDeleteAsync(connector, url);

        Assert.AreEqual(CurlExitCode.NotBuiltIn, result.ExitCode);
        Assert.AreEqual($"az:// does not support ?{name} on -X DELETE, which could delete the blob", result.ErrorMessage);
        Assert.IsEmpty(connector.Targets);
    }

    [TestMethod]
    [DataRow("snapshot=s1")]
    [DataRow("versionid=v1")]
    [DataRow("sv=2025-01-05&sig=abc&timeout=30")]
    public async Task ExecuteAsync_BlobDeleteWithAQueryThatNamesWhatIsDeleted_SendsIt(string query)
    {
        QueuedAzureStorageConnector connector = new(QueuedAzureStorageConnector.Reply(string.Empty, status: "202 Accepted"));

        TransferResult result = await ExecuteDeleteAsync(connector, "az://account/container/blob?" + query);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.HasCount(1, connector.Connections);
        Assert.StartsWith($"DELETE /container/blob?{query} HTTP/1.1\r\n", connector.Connections[0].Written);
    }

    [TestMethod]
    [DataRow("abfs://fs@account/f?action=setAccessControl", "action", "abc")]
    [DataRow("abfs://fs@account/f?comp=tags", "comp", "0123456789")]
    [DataRow("abfs://fs@account/f?resource=directory", "resource", "")]
    [DataRow("abfss://fs@account/f?restype=container", "restype", "abc")]
    [DataRow("abfss://fs@account/f?snapshot=s1", "snapshot", "abc")]
    [DataRow("abfss://fs@account/f?sig=abc&VersionId=v1", "versionid", "abc")]
    public async Task ExecuteAsync_DataLakeUploadWithASubResourceQuery_IsRefusedBeforeConnecting(string url, string name, string content)
    {
        QueuedAzureStorageConnector connector = new();

        TransferResult result = await ExecuteUploadAsync(connector, url, content);

        Assert.AreEqual(CurlExitCode.NotBuiltIn, result.ExitCode);
        Assert.AreEqual($"{url[..url.IndexOf(':', StringComparison.Ordinal)]}:// does not support ?{name} on an upload, which creates the file anew", result.ErrorMessage);
        Assert.IsEmpty(connector.Targets);
    }

    [TestMethod]
    public async Task ExecuteAsync_BlobUploadOfABlockOrMoreWithASasToken_SendsItOnEveryRequest()
    {
        QueuedAzureStorageConnector connector = new(Enumerable.Repeat(QueuedAzureStorageConnector.Reply(string.Empty, status: "201 Created"), 3).ToArray());

        TransferResult result = await ExecuteUploadAsync(connector, "az://account/container/blob?sv=2025-01-05&sig=abc", "0123456789");

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.HasCount(3, connector.Connections);
        Assert.IsTrue(connector.Connections.TrueForAll(connection => connection.Written.Split('\r')[0].Contains("sv=2025-01-05&sig=abc", StringComparison.Ordinal)));
    }

    [TestMethod]
    public async Task ExecuteAsync_DataLakeUploadWithASasToken_SendsItOnEveryRequest()
    {
        QueuedAzureStorageConnector connector = new(Enumerable.Repeat(QueuedAzureStorageConnector.Reply(string.Empty), 3).ToArray());

        TransferResult result = await ExecuteUploadAsync(connector, "abfs://fs@account/f?sv=2025-01-05&sig=abc&timeout=30", "abc");

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.HasCount(3, connector.Connections);
        Assert.IsTrue(connector.Connections.TrueForAll(connection => connection.Written.Split('\r')[0].Contains("sv=2025-01-05&sig=abc&timeout=30", StringComparison.Ordinal)));
    }

    private static async Task<TransferResult> ExecuteDeleteAsync(QueuedAzureStorageConnector connector, string url)
    {
        AzureStorageProtocolHandler handler = new(connector, name => name == "AZURE_STORAGE_KEY" ? Convert.ToBase64String(new byte[32]) : null, 8, 8);
        return await handler.ExecuteAsync(new TransferContext
        {
            Url = CurlUrl.Parse(url),
            Output = new MemoryStream(),
            Http = new Curl.Protocol.Abstractions.HttpRequestOptions { CustomMethod = "DELETE" },
        });
    }

    private static async Task<TransferResult> ExecuteUploadAsync(QueuedAzureStorageConnector connector, string url, string content)
    {
        AzureStorageProtocolHandler handler = new(connector, name => name == "AZURE_STORAGE_KEY" ? Convert.ToBase64String(new byte[32]) : null, 8, 8);
        return await handler.ExecuteAsync(new TransferContext
        {
            Url = CurlUrl.Parse(url),
            Output = new MemoryStream(),
            Upload = new MemoryStream(Encoding.UTF8.GetBytes(content)),
        });
    }
}
