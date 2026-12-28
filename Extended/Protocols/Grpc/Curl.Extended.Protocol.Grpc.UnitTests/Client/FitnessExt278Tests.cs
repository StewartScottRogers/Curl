using System.Text;
using Curl.Extension.Abstractions.Transfer;
using Curl.Http2;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Grpc.Client;

/// <summary>
/// Pins EXT-278 (BL-7178): a request larger than the 65,535-byte flow-control window is sent whole when the server's
/// response headers come before the window is grown, since an HTTP/2 stream is bidirectional (RFC 9113 section 8.1).
/// </summary>
[TestClass]
public sealed class FitnessExt278Tests
{
    private const string GreeterUrl = "grpc://example.com:50051/helloworld.Greeter/SayHello";

    private const int NameLength = 200_000;

    // The five-byte message prefix, the field's tag and its three-byte length, then the name.
    private const int FramedRequestLength = 5 + 1 + 3 + NameLength;

    private static readonly byte[] ReplyHi = [0x0A, 0x02, .. "Hi"u8];

    private static readonly Http2Frame EarlyHeaders = GrpcServerReply.Headers(false, GrpcServerReply.OkHeaders);

    [TestMethod]
    [Timeout(30_000)]
    public async Task ExecuteAsync_ResponseHeadersBeforeTheWindowGrows_SendsTheWholeRequestAndWritesTheReply()
    {
        (TransferResult result, string output, int sent) = await RunAsync(GrpcServerReply.Of(EarlyHeaders, GrowStream(), GrowConnection(), GrpcServerReply.Message(ReplyHi), GrpcServerReply.Trailers(0)));

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        Assert.AreEqual(FramedRequestLength, sent);
        Assert.AreEqual("{\n  \"message\": \"Hi\"\n}\n", output);
    }

    [TestMethod]
    [Timeout(30_000)]
    public async Task ExecuteAsync_ResponseMessageBeforeTheWindowGrows_WritesItAndSendsTheWholeRequest()
    {
        (TransferResult result, string output, int sent) = await RunAsync(GrpcServerReply.Of(EarlyHeaders, GrpcServerReply.Message(ReplyHi), GrowStream(), GrowConnection(), GrpcServerReply.Trailers(0)));

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        Assert.AreEqual(FramedRequestLength, sent);
        Assert.AreEqual("{\n  \"message\": \"Hi\"\n}\n", output);
    }

    [TestMethod]
    [Timeout(30_000)]
    public async Task ExecuteAsync_StatusBeforeTheRequestIsSent_EndsTheCallWithTheStatus()
    {
        (TransferResult result, _, int sent) = await RunAsync(GrpcServerReply.Of(EarlyHeaders, GrpcServerReply.Trailers(8, "too large")));

        Assert.AreEqual(CurlExitCode.HttpReturnedError, result.ExitCode);
        Assert.AreEqual("grpc-status 8 (RESOURCE_EXHAUSTED): too large", result.ErrorMessage);
        Assert.AreEqual(65535, sent);
    }

    [TestMethod]
    [Timeout(30_000)]
    public async Task ExecuteAsync_ServerClosesWhileTheRequestWaitsForWindow_FailsWithExit16()
    {
        (TransferResult result, _, _) = await RunAsync(GrpcServerReply.Of(EarlyHeaders));

        Assert.AreEqual(CurlExitCode.Http2, result.ExitCode);
        Assert.AreEqual("The server closed the HTTP/2 connection before the gRPC call ended", result.ErrorMessage);
    }

    private static Http2Frame GrowStream() => Http2FrameFactory.CreateWindowUpdate(1, 1 << 20);

    private static Http2Frame GrowConnection() => Http2FrameFactory.CreateWindowUpdate(0, 1 << 20);

    private static async Task<(TransferResult Result, string Output, int Sent)> RunAsync(byte[] reply)
    {
        using var proto = new ProtoFixture();
        var connection = new ScriptedConnection(reply);
        var output = new MemoryStream();
        var body = Encoding.UTF8.GetBytes($"{{\"name\":\"{new string('a', NameLength)}\"}}");
        var context = new TransferContext { Url = CurlUrl.Parse(GreeterUrl), Output = output };

        // As the composition gives a -T: the upload held to its length around the --grpc-proto context, which must still be found (BL-7511).
        ITransferContext given = new GrpcProtoContext(context, proto.GreeterPath).WithUpload(new MemoryStream(body));

        TransferResult result = await new GrpcProtocolHandler(new ScriptedConnector(ConnectResult.Connected(connection, null))).ExecuteAsync(given);

        return (result, Encoding.UTF8.GetString(output.ToArray()), await SentDataLengthAsync(connection.Sent));
    }

    private static async Task<int> SentDataLengthAsync(byte[] sent)
    {
        using var stream = new MemoryStream(sent, Http2Connection.ClientPreface.Length, sent.Length - Http2Connection.ClientPreface.Length);
        int length = 0;
        while (await Http2FrameCodec.ReadAsync(stream, 1 << 20, CancellationToken.None) is { } frame)
        {
            length += frame.StreamId == 1 && frame.Type == Http2FrameType.Data ? frame.Payload.Length : 0;
        }

        return length;
    }
}
