using System.Net;
using System.Text;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.S3.Client;

/// <summary>
/// Pins that an <c>s3://</c> download gives <c>-R</c> the object's <c>Last-Modified</c> time (EXT-286) and that an upload the
/// server stops reading ends with its answer, or exit 55 when it gave none (EXT-287).
/// </summary>
[TestClass]
public sealed class FitnessRemoteTimeAndFailedSendTests
{
    private const string Refusal = "HTTP/1.1 403 Forbidden\r\nContent-Length: 74\r\n\r\n<Error><Code>AccessDenied</Code><Message>No uploads here</Message></Error>";

    [TestMethod]
    [DataRow("Last-Modified: Wed, 01 Jan 2020 00:00:00 GMT\r\n", 1577836800L)]
    [DataRow("Last-Modified: Wed, 31 Dec 1969 23:59:59 GMT\r\n", null)]
    [DataRow("", null)]
    public async Task ExecuteAsync_Download_GivesTheObjectsLastModifiedTime(string header, long? expected)
    {
        TransferResult result = await RunAsync(new QueuedS3Connector(QueuedS3Connector.Ok("hello", header)), upload: null);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(expected, result.SourceLastWriteUnixSeconds);
    }

    [TestMethod]
    [DataRow(1)]
    [DataRow(2)]
    [DataRow(3)]
    public async Task ExecuteAsync_SendFailsAfterTheServerAnswered_ReportsTheServersError(int failingSend)
    {
        TransferResult result = await RunAsync(new UnreadUploadConnector(Refusal, failingSend), new MemoryStream(new byte[10]));

        Assert.AreEqual(CurlExitCode.HttpReturnedError, result.ExitCode);
        Assert.AreEqual("S3 returned error 403: AccessDenied: No uploads here", result.ErrorMessage);
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("HTTP/1.1 200 OK\r\nContent-Length: 0\r\n\r\n")]
    public async Task ExecuteAsync_SendFailsWithoutARefusal_EndsWithSendError(string response)
    {
        TransferResult result = await RunAsync(new UnreadUploadConnector(response, failingSend: 2), new MemoryStream(new byte[10]));

        Assert.AreEqual(CurlExitCode.SendError, result.ExitCode);
        Assert.AreEqual("Send failure: Connection was reset", result.ErrorMessage);
    }

    private static async Task<TransferResult> RunAsync(IConnector connector, Stream? upload)
    {
        S3ProtocolHandler handler = new(connector, name => name == "AWS_ENDPOINT_URL" ? "http://minio:9000" : null, 5 * 1024 * 1024);
        return await handler.ExecuteAsync(new TransferContext
        {
            Url = CurlUrl.Parse("s3://bucket/key"),
            Output = new MemoryStream(),
            Upload = upload,
            Credentials = new NetworkCredential("AKID", "secret"),
        });
    }

    // Its connection fails the numbered send (1 the head, 2 the body, 3 the flush), as when the server closed without reading.
    private sealed class UnreadUploadConnector(string response, int failingSend) : IConnector
    {
        public ValueTask<ConnectResult> ConnectAsync(ConnectTarget target, CancellationToken cancellationToken) =>
            ValueTask.FromResult(ConnectResult.Connected(new UnreadUploadConnection(response, failingSend)));
    }

    private sealed class UnreadUploadConnection(string response, int failingSend) : IConnection
    {
        private readonly MemoryStream answer = new(Encoding.Latin1.GetBytes(response));
        private int sends;

        public bool IsSecure => false;

        public EndPoint? RemoteEndPoint => null;

        public ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken) => answer.ReadAsync(buffer, cancellationToken);

        public ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken) => Send();

        public ValueTask FlushAsync(CancellationToken cancellationToken) => Send();

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;

        private ValueTask Send() =>
            ++sends == failingSend ? throw new IOException("Unable to write data to the transport connection.") : ValueTask.CompletedTask;
    }
}
