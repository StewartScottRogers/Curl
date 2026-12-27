using System.Text;
using Curl.Extended.Protocol.GoogleCloudStorage.Client;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.GoogleCloudStorage;

/// <summary>Pins the fix for EXT-310 for <c>gs://</c> (ADR-2004): an upload is as long as its source was when the transfer started, or fails.</summary>
[TestClass]
public sealed class ShrunkUploadTests
{
    [TestMethod]
    public async Task ExecuteAsync_SourceShrinks_FailsWithExit26BeforeAnyRequest()
    {
        QueuedGcsConnector connector = new();

        TransferResult result = await RunAsync(connector, new ResizedStream("abc", lengthAtStart: 7));

        Assert.AreEqual((CurlExitCode.ReadError, "client read function EOF fail, only 3/7 of needed bytes read"), (result.ExitCode, result.ErrorMessage));
        Assert.IsEmpty(connector.Targets);
    }

    [TestMethod]
    public async Task ExecuteAsync_SourceGrows_StoresTheBytesItStartedWith()
    {
        QueuedGcsConnector connector = new(QueuedGcsConnector.Ok(string.Empty));

        TransferResult result = await RunAsync(connector, new ResizedStream("0123456789", lengthAtStart: 5));

        Assert.AreEqual((CurlExitCode.Ok, 5L), (result.ExitCode, result.BytesTransferred));
        Assert.EndsWith("\r\n\r\n01234", connector.Connections[0].Written);
    }

    private static async Task<TransferResult> RunAsync(QueuedGcsConnector connector, Stream upload)
    {
        GcsProtocolHandler handler = new(connector, name => name == "STORAGE_EMULATOR_HOST" ? "http://localhost:4443" : null);
        return await handler.ExecuteAsync(new TransferContext { Url = CurlUrl.Parse("gs://bucket/key"), Output = new MemoryStream(), Upload = upload });
    }

    // A file whose size changed after the transfer started: it states one length and holds another.
    private sealed class ResizedStream(string content, long lengthAtStart) : MemoryStream(Encoding.ASCII.GetBytes(content))
    {
        public override long Length => lengthAtStart;
    }
}
