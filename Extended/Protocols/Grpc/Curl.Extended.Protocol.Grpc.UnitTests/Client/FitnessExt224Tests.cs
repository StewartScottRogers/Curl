using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Grpc.Client;

/// <summary>
/// Pins EXT-224 (BL-6905): a gRPC call the server received and then refused with a non-zero <c>grpc-status</c> reports the
/// request body bytes it sent as <c>%{size_upload}</c>, as the call does when it succeeds.
/// </summary>
[TestClass]
public sealed class FitnessExt224Tests
{
    private const string GreeterUrl = "grpc://example.com:50051/helloworld.Greeter/SayHello";

    private const string Body = "{\"name\":\"bad\"}";

    [TestMethod]
    public async Task ExecuteAsync_CallRefusedWithAGrpcStatus_ReportsTheRequestBodyBytesAsUploadSize()
    {
        TransferResult result = await RunAsync(GrpcServerReply.Of(GrpcServerReply.Headers(true, ":status", "200", "content-type", "application/grpc", "grpc-status", "3", "grpc-message", "Validation failed")));

        Assert.AreEqual(CurlExitCode.HttpReturnedError, result.ExitCode);
        Assert.AreEqual(Body.Length, result.Report!.UploadSize);
    }

    private static async Task<TransferResult> RunAsync(byte[] reply)
    {
        using var proto = new ProtoFixture();
        var connector = new ScriptedConnector(ConnectResult.Connected(new ScriptedConnection(reply), null));
        var context = new TransferContext { Url = CurlUrl.Parse(GreeterUrl), Output = new MemoryStream(), PostData = System.Text.Encoding.UTF8.GetBytes(Body) };

        return await new GrpcProtocolHandler(connector).ExecuteAsync(new GrpcProtoContext(context, proto.GreeterPath));
    }
}
