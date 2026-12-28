using System.Text;
using Curl.Extended.Protocol.AzureStorage.Client;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.AzureStorage;

/// <summary>
/// Pins the fix for EXT-310 for <c>az://</c> and <c>abfs://</c> (ADR-2004): an upload whose source shrinks fails and commits
/// nothing. The block size is 8 bytes.
/// </summary>
[TestClass]
public sealed class ShrunkUploadTests
{
    private static readonly string Created = QueuedAzureStorageConnector.Reply(string.Empty, "ETag: \"0x1\"\r\n", "201 Created");

    [TestMethod]
    [DataRow("az://account/c/b")]
    [DataRow("abfs://fs@account/f.txt")]
    public async Task ExecuteAsync_SourceShrinksWithinTheFirstBlock_FailsWithExit26BeforeAnyRequest(string url)
    {
        QueuedAzureStorageConnector connector = new();

        TransferResult result = await RunAsync(connector, url, new ResizedStream("abc", lengthAtStart: 7));

        Assert.AreEqual((CurlExitCode.ReadError, "client read function EOF fail, only 3/7 of needed bytes read"), (result.ExitCode, result.ErrorMessage));
        Assert.IsEmpty(connector.Targets);
    }

    [TestMethod]
    public async Task ExecuteAsync_BlobSourceShrinksAfterABlock_CommitsNoBlockList()
    {
        QueuedAzureStorageConnector connector = new(Created);

        TransferResult result = await RunAsync(connector, "az://account/c/b", new ResizedStream("0123456789", lengthAtStart: 20));

        Assert.AreEqual((CurlExitCode.ReadError, "client read function EOF fail, only 10/20 of needed bytes read"), (result.ExitCode, result.ErrorMessage));
        Assert.HasCount(1, connector.Connections);
        Assert.Contains("comp=block&", connector.Connections[0].Written);
    }

    [TestMethod]
    [DataRow("HTTP/1.1 200 OK\r\nContent-Length: 0\r\n\r\n")]
    [DataRow("HTTP/1.1 412 Precondition Failed\r\nContent-Length: 0\r\n\r\n")]
    [DataRow("no response")]
    public async Task ExecuteAsync_FileSourceShrinksAfterABlock_DeletesTheFileItCreated(string deleteAnswer)
    {
        QueuedAzureStorageConnector connector = new(Created, Created, deleteAnswer);

        TransferResult result = await RunAsync(connector, "abfs://fs@account/f.txt", new ResizedStream("0123456789", lengthAtStart: 20));

        Assert.AreEqual((CurlExitCode.ReadError, "client read function EOF fail, only 10/20 of needed bytes read"), (result.ExitCode, result.ErrorMessage));
        Assert.HasCount(3, connector.Connections);
        Assert.StartsWith("DELETE /fs/f.txt HTTP/1.1\r\n", connector.Connections[2].Written);
        Assert.Contains("If-Match: \"0x1\"\r\n", connector.Connections[2].Written);
    }

    [TestMethod]
    public async Task ExecuteAsync_FileCreatedWithoutAnETag_IsNotDeletedSinceItMayBeAnothers()
    {
        string created = QueuedAzureStorageConnector.Reply(string.Empty, status: "201 Created");
        QueuedAzureStorageConnector connector = new(created, created);

        TransferResult result = await RunAsync(connector, "abfs://fs@account/f.txt", new ResizedStream("0123456789", lengthAtStart: 20));

        Assert.AreEqual(CurlExitCode.ReadError, result.ExitCode);
        Assert.HasCount(2, connector.Connections);
    }

    [TestMethod]
    public async Task ExecuteAsync_FileSourceCannotBeReadOn_DeletesTheFileBeforeTheReadFailureEndsIt()
    {
        QueuedAzureStorageConnector connector = new(Created, Created, Created);

        await Assert.ThrowsExactlyAsync<IOException>(() => RunAsync(connector, "abfs://fs@account/f.txt", new FailingAfterFirstReadStream()));

        Assert.StartsWith("DELETE /fs/f.txt HTTP/1.1\r\n", connector.Connections[2].Written);
    }

    [TestMethod]
    public async Task ExecuteAsync_BlobSourceGrows_StoresTheBytesItStartedWith()
    {
        QueuedAzureStorageConnector connector = new(Created);

        TransferResult result = await RunAsync(connector, "az://account/c/b", new ResizedStream("0123456789", lengthAtStart: 5));

        Assert.AreEqual((CurlExitCode.Ok, 5L), (result.ExitCode, result.BytesTransferred));
        Assert.EndsWith("\r\n\r\n01234", connector.Connections[0].Written);
    }

    private static async Task<TransferResult> RunAsync(QueuedAzureStorageConnector connector, string url, Stream upload) =>
        await new AzureStorageProtocolHandler(connector, _ => null, 8, 50_000)
            .ExecuteAsync(new TransferContext { Url = CurlUrl.Parse(url), Output = new MemoryStream(), Upload = upload });

    // A file whose size changed after the transfer started: it states one length and holds another.
    private sealed class ResizedStream(string content, long lengthAtStart) : MemoryStream(Encoding.ASCII.GetBytes(content))
    {
        public override long Length => lengthAtStart;
    }

    private sealed class FailingAfterFirstReadStream() : MemoryStream(new byte[16])
    {
        private bool _read;

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (_read)
            {
                throw new IOException("the disk went away");
            }

            _read = true;
            return base.ReadAsync(buffer, cancellationToken);
        }
    }
}
