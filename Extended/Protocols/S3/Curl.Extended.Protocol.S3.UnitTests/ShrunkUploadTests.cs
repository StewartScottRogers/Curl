using System.Text;
using Curl.Extended.Protocol.S3.Client;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.S3;

/// <summary>
/// Pins the fixes for EXT-310 and EXT-328 (ADR-2004): an upload whose source shrinks, or whose completion is answered with
/// anything but a result, fails, and leaves no object and no parts behind. The part size is 8 bytes.
/// </summary>
[TestClass]
public sealed class ShrunkUploadTests
{
    private const string Initiate = "<InitiateMultipartUploadResult><Bucket>bucket</Bucket><Key>k</Key><UploadId>u1</UploadId></InitiateMultipartUploadResult>";

    private static readonly string PartStored = QueuedS3Connector.Ok(string.Empty, "ETag: \"e\"\r\n");

    [TestMethod]
    [DataRow("abc", 7L, "client read function EOF fail, only 3/7 of needed bytes read")]
    [DataRow("abc", 20L, "client read function EOF fail, only 3/20 of needed bytes read")]
    public async Task ExecuteAsync_SourceShrinksWithinTheFirstPart_FailsWithExit26BeforeAnyRequest(string content, long lengthAtStart, string message)
    {
        QueuedS3Connector connector = new();

        TransferResult result = await RunAsync(connector, new ResizedStream(content, lengthAtStart));

        Assert.AreEqual((CurlExitCode.ReadError, message), (result.ExitCode, result.ErrorMessage));
        Assert.IsEmpty(connector.Targets);
    }

    [TestMethod]
    [DataRow("HTTP/1.1 204 No Content\r\n\r\n")]
    [DataRow("HTTP/1.1 403 Forbidden\r\nContent-Length: 0\r\n\r\n")]
    [DataRow("no response")]
    public async Task ExecuteAsync_SourceShrinksAfterAPart_AbortsTheUploadAndFailsWithExit26(string abortAnswer)
    {
        QueuedS3Connector connector = new(QueuedS3Connector.Ok(Initiate), PartStored, abortAnswer);

        TransferResult result = await RunAsync(connector, new ResizedStream("0123456789", lengthAtStart: 20));

        Assert.AreEqual((CurlExitCode.ReadError, "client read function EOF fail, only 10/20 of needed bytes read"), (result.ExitCode, result.ErrorMessage));
        Assert.HasCount(3, connector.Connections);
        Assert.StartsWith("DELETE /bucket/k?uploadId=u1 HTTP/1.1\r\n", connector.Connections[2].Written);
    }

    [TestMethod]
    public async Task ExecuteAsync_SourceCannotBeReadOn_AbortsTheUploadBeforeTheReadFailureEndsIt()
    {
        QueuedS3Connector connector = new(QueuedS3Connector.Ok(Initiate), PartStored, "HTTP/1.1 204 No Content\r\n\r\n");

        await Assert.ThrowsExactlyAsync<IOException>(() => RunAsync(connector, new FailingAfterFirstReadStream()));

        Assert.StartsWith("DELETE /bucket/k?uploadId=u1 HTTP/1.1\r\n", connector.Connections[2].Written);
    }

    [TestMethod]
    public async Task ExecuteAsync_SourceGrows_StoresTheBytesItStartedWith()
    {
        QueuedS3Connector connector = new(QueuedS3Connector.Ok(string.Empty));

        TransferResult result = await RunAsync(connector, new ResizedStream("0123456789", lengthAtStart: 5));

        Assert.AreEqual((CurlExitCode.Ok, 5L), (result.ExitCode, result.BytesTransferred));
        Assert.EndsWith("Content-Length: 5\r\n\r\n01234", connector.Connections[0].Written);
    }

    [TestMethod]
    [DataRow("<html>proxy</html>")]
    [DataRow("")]
    [DataRow("ok")]
    public async Task ExecuteAsync_CompletionAnswered200WithoutAResult_FailsWithExit8(string body)
    {
        TransferResult result = await RunAsync(CompletionAnswering(body), new MemoryStream("0123456789"u8.ToArray()));

        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
        Assert.StartsWith("S3 sent a body curl cannot read: ", result.ErrorMessage);
    }

    [TestMethod]
    [DataRow("<CompleteMultipartUploadResult/>")]
    [DataRow("  \r\n<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n<CompleteMultipartUploadResult xmlns=\"http://s3.amazonaws.com/doc/2006-03-01/\"><Key>k</Key></CompleteMultipartUploadResult>")]
    [DataRow("<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n   \n<CompleteMultipartUploadResult/>")]
    public async Task ExecuteAsync_CompletionAnsweredWithAResult_Succeeds(string body)
    {
        TransferResult result = await RunAsync(CompletionAnswering(body), new MemoryStream("0123456789"u8.ToArray()));

        Assert.AreEqual((CurlExitCode.Ok, 10L), (result.ExitCode, result.BytesTransferred));
    }

    [TestMethod]
    [DataRow("<Error><Code>InternalError</Code><Message>try again</Message></Error>")]
    [DataRow("\n <?xml version=\"1.0\"?><Error><Code>InternalError</Code><Message>try again</Message></Error>")]
    public async Task ExecuteAsync_CompletionAnswered200WithAnError_FailsWithExit22(string body)
    {
        TransferResult result = await RunAsync(CompletionAnswering(body), new MemoryStream("0123456789"u8.ToArray()));

        Assert.AreEqual((CurlExitCode.HttpReturnedError, "S3 returned error 200: InternalError: try again"), (result.ExitCode, result.ErrorMessage));
    }

    private static QueuedS3Connector CompletionAnswering(string body) =>
        new(QueuedS3Connector.Ok(Initiate), PartStored, PartStored, QueuedS3Connector.Ok(body));

    private static async Task<TransferResult> RunAsync(QueuedS3Connector connector, Stream upload)
    {
        S3ProtocolHandler handler = new(connector, name => name == "AWS_ENDPOINT_URL" ? "http://minio:9000" : null, 8);
        return await handler.ExecuteAsync(new TransferContext { Url = CurlUrl.Parse("s3://bucket/k"), Output = new MemoryStream(), Upload = upload });
    }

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
