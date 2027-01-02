using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Curl.Extension.Abstractions;
using Curl.Extension.Abstractions.Transfer;
using Curl.Extension.Dpop;
using Curl.Http2;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Grpc.Client;

/// <summary>
/// Checks the gRPC handler against grpc.io's PROTOCOL-HTTP2.md over a scripted connection: the request it sends
/// ("Requests": Request-Headers and one Length-Prefixed-Message) and how it reads each reply ("Responses").
/// </summary>
[TestClass]
public sealed class GrpcProtocolHandlerTests
{
    private const string GreeterUrl = "grpc://example.com:50051/helloworld.Greeter/SayHello";

    private static readonly byte[] HelloWorld = [0x0A, 0x05, .. "World"u8];

    private static readonly byte[] ReplyHi = [0x0A, 0x02, .. "Hi"u8];

    private static readonly string HiJson = "{\n  \"message\": \"Hi\"\n}\n";

    [TestMethod]
    public void UnderstoodRequestOptions_Always_IsDataUploadFileHeaderAndCredentials()
    {
        var handler = new GrpcProtocolHandler(new ScriptedConnector(ConnectResult.Connected(new ScriptedConnection([]), null)));

        Assert.AreEqual(RequestOptions.Data | RequestOptions.UploadFile | RequestOptions.Header | RequestOptions.Credentials, handler.UnderstoodRequestOptions);
    }

    [TestMethod]
    public async Task ExecuteAsync_Requests_SendsTheRequestHeadersAndOneLengthPrefixedMessage()
    {
        using var proto = new ProtoFixture();
        var call = new Call(GrpcServerReply.Of(GrpcServerReply.Headers(false, GrpcServerReply.OkHeaders), GrpcServerReply.Message(ReplyHi), GrpcServerReply.Trailers(0)));

        TransferResult result = await call.RunAsync(GreeterUrl, proto.GreeterPath, "{\"name\":\"World\"}", TimeSpan.FromSeconds(2));

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        (List<HeaderField> headers, byte[] data) = await SentRequestAsync(call.Connection.Sent);
        CollectionAssert.AreEqual(
            new[] { ":method: POST", ":scheme: http", ":path: /helloworld.Greeter/SayHello", ":authority: example.com:50051", "grpc-timeout: 2000000u", "te: trailers", "content-type: application/grpc", "user-agent: curl/8.24.0" },
            headers.Select(static field => $"{field.Name}: {field.Value}").ToArray(),
            string.Join(" | ", headers.Select(static field => $"{field.Name}: {field.Value}")));
        CollectionAssert.AreEqual((byte[])[0, 0, 0, 0, 7, .. HelloWorld], data);
        Assert.AreEqual(("example.com", 50051, false), (call.Connector.Target!.Host, call.Connector.Target.Port, call.Connector.Target.UseTls));
        CollectionAssert.AreEqual(new[] { "h2" }, call.Connector.Target!.ApplicationProtocols!.ToArray());
        Assert.IsTrue(call.Connection.IsDisposed);
    }

    [TestMethod]
    public async Task ExecuteAsync_Reply_ReportsStatusVersionContentTypeAndHeaderSizeForWriteOut()
    {
        using var proto = new ProtoFixture();
        var call = new Call(GrpcServerReply.Of(GrpcServerReply.Headers(true, ":status", "200", "content-type", "application/grpc", "grpc-status", "0")));

        TransferResult result = await call.RunAsync(GreeterUrl, proto.GreeterPath, null);

        TransferReport report = result.Report!;
        Assert.AreEqual(200, report.ResponseCode);
        Assert.AreEqual(new Version(2, 0), report.HttpVersion);
        Assert.AreEqual(0, report.DownloadSize);
        Assert.AreEqual("application/grpc", report.ContentType);
        Assert.AreEqual("HTTP/2 200 \r\n".Length + "content-type: application/grpc\r\n".Length + "grpc-status: 0\r\n".Length + 2, report.HeaderSize);
        CollectionAssert.AreEqual(
            new[] { KeyValuePair.Create("content-type", "application/grpc"), KeyValuePair.Create("grpc-status", "0") },
            report.ResponseHeaders.ToArray());
    }

    [TestMethod]
    public async Task ExecuteAsync_ReflectionRefusedWithAnHttpStatus_ReportsTheRefusalsStatusAndHeaders()
    {
        byte[] reply = Reflection.ReflectionFixture.Server(Reflection.ReflectionFixture.Headers(1, true, ":status", "401", "dpop-nonce", "n-1"));
        var context = new TransferContext { Url = CurlUrl.Parse(GreeterUrl), Output = new MemoryStream() };

        TransferResult result = await new GrpcProtocolHandler(new ScriptedConnector(ConnectResult.Connected(new ScriptedConnection(reply), null))).ExecuteAsync(context);

        Assert.AreEqual(CurlExitCode.HttpReturnedError, result.ExitCode);
        Assert.AreEqual("The server did not answer gRPC server reflection (grpc-status 16 (UNAUTHENTICATED): HTTP status 401); give the method's .proto file with --grpc-proto", result.ErrorMessage);
        Assert.AreEqual(401, result.Report!.ResponseCode);
        CollectionAssert.AreEqual(new[] { KeyValuePair.Create("dpop-nonce", "n-1") }, result.Report.ResponseHeaders.ToArray());
    }

    [TestMethod]
    public async Task ExecuteAsync_ErrorStatus_StillReportsTheResponseHead()
    {
        using var proto = new ProtoFixture();
        var call = new Call(GrpcServerReply.Of(GrpcServerReply.Headers(true, ":status", "200", "content-type", "application/grpc", "grpc-status", "5")));

        TransferResult result = await call.RunAsync(GreeterUrl, proto.GreeterPath, null);

        Assert.AreEqual(CurlExitCode.HttpReturnedError, result.ExitCode);
        Assert.AreEqual(200, result.Report!.ResponseCode);
    }

    [TestMethod]
    public async Task ExecuteAsync_UserAgentAndHeadersGiven_SendsThemAfterTheCallDefinition()
    {
        using var proto = new ProtoFixture();
        var call = new Call(GrpcServerReply.Of(GrpcServerReply.Headers(true, ":status", "200", "content-type", "application/grpc", "grpc-status", "0")));
        var http = new Curl.Protocol.Abstractions.HttpRequestOptions { UserAgent = "probe/1", Headers = ["X-Trace: abc", "trace-bin: AQI="] };

        TransferResult result = await call.RunAsync(GreeterUrl, proto.GreeterPath, null, http: http);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        (List<HeaderField> headers, _) = await SentRequestAsync(call.Connection.Sent);
        CollectionAssert.AreEqual(
            new[] { "te: trailers", "content-type: application/grpc", "user-agent: probe/1", "x-trace: abc", "trace-bin: AQI" },
            headers.Skip(4).Select(static field => $"{field.Name}: {field.Value}").ToArray());
    }

    [TestMethod]
    public async Task ExecuteAsync_BinaryMetadataNotBase64_FailsWithExit2()
    {
        using var proto = new ProtoFixture();
        var call = new Call(GrpcServerReply.Of(GrpcServerReply.Headers(true, ":status", "200", "content-type", "application/grpc", "grpc-status", "0")));

        TransferResult result = await call.RunAsync(GreeterUrl, proto.GreeterPath, null, http: new Curl.Protocol.Abstractions.HttpRequestOptions { Headers = ["trace-bin: ***"] });

        Assert.AreEqual(CurlExitCode.FailedInit, result.ExitCode);
        Assert.AreEqual("The value of the gRPC metadata trace-bin is not base64", result.ErrorMessage);
    }

    [TestMethod]
    public async Task ExecuteAsync_ResponseMessageAndOkTrailers_WritesTheMessageAsJson()
    {
        using var proto = new ProtoFixture();
        var call = new Call(GrpcServerReply.Of(GrpcServerReply.Headers(false, GrpcServerReply.OkHeaders), GrpcServerReply.Message(ReplyHi), GrpcServerReply.Trailers(0)));

        TransferResult result = await call.RunAsync(GreeterUrl, proto.GreeterPath, "{\"name\":\"World\"}");

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        Assert.AreEqual(HiJson, call.Output);
        Assert.AreEqual(HiJson.Length, result.BytesTransferred);
    }

    [TestMethod]
    public async Task ExecuteAsync_Requests_EndsItsHalfOfTheStreamWithTheMessage()
    {
        using var proto = new ProtoFixture();
        var call = new Call(GrpcServerReply.Of(GrpcServerReply.Headers(true, ":status", "200", "content-type", "application/grpc", "grpc-status", "0")));

        await call.RunAsync(GreeterUrl, proto.GreeterPath, "{\"name\":\"World\"}");

        byte[] sent = call.Connection.Sent;
        using var stream = new MemoryStream(sent, Http2Connection.ClientPreface.Length, sent.Length - Http2Connection.ClientPreface.Length);
        List<bool> endsOfData = [];
        while (await Http2FrameCodec.ReadAsync(stream, 1 << 20, CancellationToken.None) is { } frame)
        {
            if (frame.StreamId == 1 && frame.Type == Http2FrameType.Data)
            {
                endsOfData.Add((frame.Flags & Http2FrameFlags.EndStream) != 0);
            }
        }

        CollectionAssert.AreEqual(new[] { true }, endsOfData);
    }

    [TestMethod]
    public async Task ExecuteAsync_PortZeroInTheUrl_CallsPortZeroNotTheSchemesDefault()
    {
        using var proto = new ProtoFixture();
        var call = new Call(GrpcServerReply.Of(GrpcServerReply.Headers(true, ":status", "200", "content-type", "application/grpc", "grpc-status", "0")));

        await call.RunAsync("grpc://example.com:0/helloworld.Greeter/SayHello", proto.GreeterPath, null);

        Assert.AreEqual(0, call.Connector.Target!.Port);
    }

    [TestMethod]
    public async Task ExecuteAsync_WithoutPortOrData_CallsPort80WithTheEmptyMessage()
    {
        using var proto = new ProtoFixture();
        var call = new Call(GrpcServerReply.Of(GrpcServerReply.Headers(true, ":status", "200", "content-type", "application/grpc", "grpc-status", "0")));

        TransferResult result = await call.RunAsync("grpc://example.com/helloworld.Greeter/SayHello", proto.GreeterPath, null);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        Assert.AreEqual(80, call.Connector.Target!.Port);
        (List<HeaderField> headers, byte[] data) = await SentRequestAsync(call.Connection.Sent);
        Assert.AreEqual("example.com", headers.Single(static field => field.Name == ":authority").Value);
        Assert.IsFalse(headers.Any(static field => field.Name == "grpc-timeout"));
        CollectionAssert.AreEqual(new byte[] { 0, 0, 0, 0, 0 }, data);
    }

    [TestMethod]
    public async Task ExecuteAsync_GrpcsNegotiatingH2_CallsOverTlsToPort443AsHttps()
    {
        using var proto = new ProtoFixture();
        var call = new Call(GrpcServerReply.Of(GrpcServerReply.Headers(false, GrpcServerReply.OkHeaders), GrpcServerReply.Message(ReplyHi), GrpcServerReply.Trailers(0)), "h2");

        TransferResult result = await call.RunAsync("grpcs://example.com/helloworld.Greeter/SayHello", proto.GreeterPath, "{}");

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        Assert.IsTrue(call.Connector.Target!.UseTls);
        Assert.AreEqual(443, call.Connector.Target.Port);
        (List<HeaderField> headers, _) = await SentRequestAsync(call.Connection.Sent);
        Assert.AreEqual("https", headers.Single(static field => field.Name == ":scheme").Value);
        Assert.AreEqual(HiJson, call.Output);
    }

    [TestMethod]
    public async Task ExecuteAsync_Grpcs_TargetsHttpsPoolSchemeSoTheHandshakeOffersAlpnH2()
    {
        using var proto = new ProtoFixture();
        var call = new Call(GrpcServerReply.Of(GrpcServerReply.Headers(false, GrpcServerReply.OkHeaders), GrpcServerReply.Message(ReplyHi), GrpcServerReply.Trailers(0)), "h2");

        await call.RunAsync("grpcs://example.com/helloworld.Greeter/SayHello", proto.GreeterPath, "{}");

        Assert.AreEqual("https", call.Connector.Target!.PoolScheme);
        Assert.IsTrue(call.Connector.Target.IsNeverPooled);
        CollectionAssert.AreEqual(new[] { "h2" }, call.Connector.Target.ApplicationProtocols!.ToArray());
    }

    [TestMethod]
    public async Task ExecuteAsync_Grpc_TargetsNoPoolScheme()
    {
        using var proto = new ProtoFixture();
        var call = new Call(GrpcServerReply.Of(GrpcServerReply.Headers(false, GrpcServerReply.OkHeaders), GrpcServerReply.Message(ReplyHi), GrpcServerReply.Trailers(0)));

        await call.RunAsync(GreeterUrl, proto.GreeterPath, "{}");

        Assert.IsNull(call.Connector.Target!.PoolScheme);
    }

    [TestMethod]
    public async Task ExecuteAsync_GrpcsWithoutH2_FailsWithExit16()
    {
        using var proto = new ProtoFixture();
        var call = new Call([], "http/1.1");

        TransferResult result = await call.RunAsync("grpcs://example.com/helloworld.Greeter/SayHello", proto.GreeterPath, "{}");

        Assert.AreEqual(CurlExitCode.Http2, result.ExitCode);
        Assert.AreEqual("The server at example.com did not negotiate h2 with ALPN, so it cannot take a gRPC call", result.ErrorMessage);
        Assert.IsEmpty(call.Connection.Sent);
    }

    [TestMethod]
    public async Task ExecuteAsync_ConnectFails_EndsWithTheConnectorsExitCode()
    {
        using var proto = new ProtoFixture();
        var connector = new ScriptedConnector(ConnectResult.Failed(CurlExitCode.CouldntConnect, "Failed to connect"));
        var context = new GrpcProtoContext(new TransferContext { Url = CurlUrl.Parse(GreeterUrl), Output = new MemoryStream() }, proto.GreeterPath);

        TransferResult result = await new GrpcProtocolHandler(connector).ExecuteAsync(context);

        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode);
        Assert.AreEqual("Failed to connect", result.ErrorMessage);
    }

    [TestMethod]
    public async Task ExecuteAsync_GrpcMessageWithControlCharacters_EscapesThem()
    {
        using var proto = new ProtoFixture();
        var call = new Call(GrpcServerReply.Of(GrpcServerReply.Headers(false, GrpcServerReply.OkHeaders), GrpcServerReply.Trailers(5, "no%1B%0Auser")));

        TransferResult result = await call.RunAsync(GreeterUrl, proto.GreeterPath, "{}");

        Assert.AreEqual("grpc-status 5 (NOT_FOUND): no\\x1B\\x0Auser", result.ErrorMessage);
    }

    [TestMethod]
    public async Task ExecuteAsync_NonZeroGrpcStatus_WritesTheMessagesAndFailsWithExit22AndGrpcMessage()
    {
        using var proto = new ProtoFixture();
        var call = new Call(GrpcServerReply.Of(GrpcServerReply.Headers(false, GrpcServerReply.OkHeaders), GrpcServerReply.Message(ReplyHi), GrpcServerReply.Trailers(5, "no%20such user")));

        TransferResult result = await call.RunAsync(GreeterUrl, proto.GreeterPath, "{}");

        Assert.AreEqual(CurlExitCode.HttpReturnedError, result.ExitCode);
        Assert.AreEqual("grpc-status 5 (NOT_FOUND): no such user", result.ErrorMessage);
        Assert.AreEqual(HiJson, call.Output);
        Assert.AreEqual(HiJson.Length, result.BytesTransferred);
    }

    [TestMethod]
    public async Task ExecuteAsync_TrailersOnlyError_FailsWithExit22()
    {
        using var proto = new ProtoFixture();
        var call = new Call(GrpcServerReply.Of(GrpcServerReply.Headers(true, ":status", "200", "content-type", "application/grpc", "grpc-status", "12", "grpc-message", "unknown method")));

        TransferResult result = await call.RunAsync(GreeterUrl, proto.GreeterPath, "{}");

        Assert.AreEqual(CurlExitCode.HttpReturnedError, result.ExitCode);
        Assert.AreEqual("grpc-status 12 (UNIMPLEMENTED): unknown method", result.ErrorMessage);
    }

    [TestMethod]
    public async Task ExecuteAsync_HttpStatus404WithoutGrpcStatus_FailsAsUnimplemented()
    {
        using var proto = new ProtoFixture();
        var call = new Call(GrpcServerReply.Of(GrpcServerReply.Headers(true, ":status", "404")));

        TransferResult result = await call.RunAsync(GreeterUrl, proto.GreeterPath, "{}");

        Assert.AreEqual(CurlExitCode.HttpReturnedError, result.ExitCode);
        Assert.AreEqual("grpc-status 12 (UNIMPLEMENTED): HTTP status 404", result.ErrorMessage);
    }

    [TestMethod]
    public async Task ExecuteAsync_CompressedMessage_FailsWithExit61()
    {
        using var proto = new ProtoFixture();
        var call = new Call(GrpcServerReply.Of(GrpcServerReply.Headers(false, GrpcServerReply.OkHeaders), GrpcServerReply.Data(Wire.LengthPrefixedMessage.Frame(ReplyHi, isCompressed: true)), GrpcServerReply.Trailers(0)));

        TransferResult result = await call.RunAsync(GreeterUrl, proto.GreeterPath, "{}");

        Assert.AreEqual(CurlExitCode.BadContentEncoding, result.ExitCode);
    }

    [TestMethod]
    public async Task ExecuteAsync_MessageNotOfTheOutputType_FailsWithExit8()
    {
        using var proto = new ProtoFixture();
        var call = new Call(GrpcServerReply.Of(GrpcServerReply.Headers(false, GrpcServerReply.OkHeaders), GrpcServerReply.Message([0xFF]), GrpcServerReply.Trailers(0)));

        TransferResult result = await call.RunAsync(GreeterUrl, proto.GreeterPath, "{}");

        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
        Assert.StartsWith("The server's message is not a helloworld.HelloReply", result.ErrorMessage);
    }

    [TestMethod]
    public async Task ExecuteAsync_StreamEndsWithoutTrailers_FailsWithExit8()
    {
        using var proto = new ProtoFixture();
        var call = new Call(GrpcServerReply.Of(GrpcServerReply.Headers(false, GrpcServerReply.OkHeaders), Http2FrameFactory.CreateData(1, Wire.LengthPrefixedMessage.Frame(ReplyHi, false), isEndStream: true)));

        TransferResult result = await call.RunAsync(GreeterUrl, proto.GreeterPath, "{}");

        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
        Assert.AreEqual("A gRPC response ended without trailers.", result.ErrorMessage);
    }

    [TestMethod]
    public async Task ExecuteAsync_ConnectionClosedBeforeTrailers_FailsWithExit16()
    {
        using var proto = new ProtoFixture();
        var call = new Call(GrpcServerReply.Of(GrpcServerReply.Headers(false, GrpcServerReply.OkHeaders), GrpcServerReply.Message(ReplyHi)));

        TransferResult result = await call.RunAsync(GreeterUrl, proto.GreeterPath, "{}");

        Assert.AreEqual(CurlExitCode.Http2, result.ExitCode);
        Assert.AreEqual("The server closed the HTTP/2 connection before the gRPC call ended", result.ErrorMessage);
    }

    [TestMethod]
    [DataRow(Http2ErrorCode.NoError, 13, "INTERNAL")]
    [DataRow(Http2ErrorCode.ProtocolError, 13, "INTERNAL")]
    [DataRow(Http2ErrorCode.InternalError, 13, "INTERNAL")]
    [DataRow(Http2ErrorCode.FlowControlError, 13, "INTERNAL")]
    [DataRow(Http2ErrorCode.SettingsTimeout, 13, "INTERNAL")]
    [DataRow(Http2ErrorCode.FrameSizeError, 13, "INTERNAL")]
    [DataRow(Http2ErrorCode.RefusedStream, 14, "UNAVAILABLE")]
    [DataRow(Http2ErrorCode.Cancel, 1, "CANCELLED")]
    [DataRow(Http2ErrorCode.CompressionError, 13, "INTERNAL")]
    [DataRow(Http2ErrorCode.ConnectError, 13, "INTERNAL")]
    [DataRow(Http2ErrorCode.EnhanceYourCalm, 8, "RESOURCE_EXHAUSTED")]
    [DataRow(Http2ErrorCode.InadequateSecurity, 7, "PERMISSION_DENIED")]
    public async Task ExecuteAsync_RstStream_FailsWithExit22AndTheStatusItsErrorCodeMapsTo(Http2ErrorCode errorCode, int code, string name)
    {
        using var proto = new ProtoFixture();
        var call = new Call(GrpcServerReply.Of(Http2FrameFactory.CreateRstStream(1, errorCode)));

        TransferResult result = await call.RunAsync(GreeterUrl, proto.GreeterPath, "{}");

        Assert.AreEqual(CurlExitCode.HttpReturnedError, result.ExitCode);
        Assert.AreEqual($"grpc-status {code} ({name}): HTTP/2 stream 1 was reset by the peer: {errorCode}.", result.ErrorMessage);
    }

    [TestMethod]
    [DataRow(Http2ErrorCode.NoError)]
    [DataRow(Http2ErrorCode.InternalError)]
    public async Task ExecuteAsync_GoAwayBeforeTheCallsStream_FailsWithExit22AndUnavailable(Http2ErrorCode errorCode)
    {
        using var proto = new ProtoFixture();
        var call = new Call(GrpcServerReply.Of(Http2FrameFactory.CreateGoAway(0, errorCode, ReadOnlyMemory<byte>.Empty)));

        TransferResult result = await call.RunAsync(GreeterUrl, proto.GreeterPath, "{}");

        Assert.AreEqual(CurlExitCode.HttpReturnedError, result.ExitCode);
        Assert.AreEqual($"grpc-status 14 (UNAVAILABLE): HTTP/2 GOAWAY from the peer: {errorCode}, last stream 0.", result.ErrorMessage);
    }
    [TestMethod]
    public async Task ExecuteAsync_Http2Failures_FailWithExit16()
    {
        byte[][] replies =
        [
            GrpcServerReply.Of(Http2FrameFactory.CreateHeaders(1, new byte[] { 0x7F, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF }, isEndStream: false, isEndHeaders: true)),
            [.. GrpcServerReply.Of(), 0, 0, 7, (byte)Http2FrameType.Ping, 0, 0, 0, 0, 0, 1, 2, 3, 4, 5, 6, 7],
            [.. GrpcServerReply.Of(), 0, 0, 9],
        ];
        using var proto = new ProtoFixture();

        foreach (byte[] reply in replies)
        {
            TransferResult result = await new Call(reply).RunAsync(GreeterUrl, proto.GreeterPath, "{}");

            Assert.AreEqual(CurlExitCode.Http2, result.ExitCode);
        }
    }

    [TestMethod]
    public async Task ExecuteAsync_MessagePastTheSendWindow_SendsTheRestAfterWindowUpdates()
    {
        using var proto = new ProtoFixture();
        string name = new('x', 70000);
        var call = new Call(GrpcServerReply.Of(
            Http2FrameFactory.CreateWindowUpdate(0, 100000),
            Http2FrameFactory.CreateWindowUpdate(1, 100000),
            GrpcServerReply.Headers(false, GrpcServerReply.OkHeaders),
            GrpcServerReply.Message(ReplyHi),
            GrpcServerReply.Trailers(0)));

        TransferResult result = await call.RunAsync(GreeterUrl, proto.GreeterPath, $"{{\"name\":\"{name}\"}}");

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        (_, byte[] data) = await SentRequestAsync(call.Connection.Sent);
        Assert.HasCount(5 + 4 + 70000, data);
        Assert.AreEqual(HiJson, call.Output);
    }

    [TestMethod]
    public async Task ExecuteAsync_ReplyBeforeTheMessageIsSent_StopsSendingAndReadsIt()
    {
        using var proto = new ProtoFixture();
        string name = new('x', 70000);
        var call = new Call(GrpcServerReply.Of(GrpcServerReply.Headers(true, ":status", "200", "grpc-status", "8", "grpc-message", "too big")));

        TransferResult result = await call.RunAsync(GreeterUrl, proto.GreeterPath, $"{{\"name\":\"{name}\"}}");

        Assert.AreEqual(CurlExitCode.HttpReturnedError, result.ExitCode);
        Assert.AreEqual("grpc-status 8 (RESOURCE_EXHAUSTED): too big", result.ErrorMessage);
    }

    [TestMethod]
    public async Task ExecuteAsync_ConnectionClosedWhileSending_FailsWithExit16()
    {
        using var proto = new ProtoFixture();
        string name = new('x', 70000);
        var call = new Call(GrpcServerReply.Of());

        TransferResult result = await call.RunAsync(GreeterUrl, proto.GreeterPath, $"{{\"name\":\"{name}\"}}");

        Assert.AreEqual(CurlExitCode.Http2, result.ExitCode);
    }

    [TestMethod]
    public async Task ExecuteAsync_WithoutGrpcProto_LearnsTheTypesByServerReflectionThenCallsOnStream3()
    {
        byte[] reply = Reflection.ReflectionFixture.Server(
            Reflection.ReflectionFixture.Headers(1, false, GrpcServerReply.OkHeaders),
            Reflection.ReflectionFixture.Message(1, Reflection.ReflectionFixture.FilesResponse(Reflection.ReflectionFixture.HelloWorldFile)),
            Reflection.ReflectionFixture.Trailers(1, 0),
            Reflection.ReflectionFixture.Headers(3, false, GrpcServerReply.OkHeaders),
            Reflection.ReflectionFixture.Message(3, ReplyHi),
            Reflection.ReflectionFixture.Trailers(3, 0));
        var connection = new ScriptedConnection(reply);
        var output = new MemoryStream();
        var context = new TransferContext { Url = CurlUrl.Parse(GreeterUrl), Output = output, PostData = Encoding.UTF8.GetBytes("{\"name\":\"World\"}") };

        TransferResult result = await new GrpcProtocolHandler(new ScriptedConnector(ConnectResult.Connected(connection, null))).ExecuteAsync(context);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        Assert.AreEqual(HiJson, Encoding.UTF8.GetString(output.ToArray()));
        List<byte[]> call = await Reflection.ReflectionFixture.SentMessagesAsync(connection.Sent, 3);
        CollectionAssert.AreEqual(HelloWorld, call.Single());
    }

    [TestMethod]
    public async Task ExecuteAsync_OutputWriteFails_LetsTheWriteFailureReachTheEngineNotExit56()
    {
        byte[] reply = Reflection.ReflectionFixture.Server(
            Reflection.ReflectionFixture.Headers(1, false, GrpcServerReply.OkHeaders),
            Reflection.ReflectionFixture.Message(1, Reflection.ReflectionFixture.FilesResponse(Reflection.ReflectionFixture.HelloWorldFile)),
            Reflection.ReflectionFixture.Trailers(1, 0),
            Reflection.ReflectionFixture.Headers(3, false, GrpcServerReply.OkHeaders),
            Reflection.ReflectionFixture.Message(3, ReplyHi),
            Reflection.ReflectionFixture.Trailers(3, 0));
        var context = new TransferContext { Url = CurlUrl.Parse(GreeterUrl), Output = new FailingOutput(), PostData = Encoding.UTF8.GetBytes("{\"name\":\"World\"}") };

        await Assert.ThrowsExactlyAsync<OutputWriteFailedException>(async () =>
            await new GrpcProtocolHandler(new ScriptedConnector(ConnectResult.Connected(new ScriptedConnection(reply), null))).ExecuteAsync(context));
    }

    private sealed class FailingOutput : MemoryStream
    {
        public override void Write(byte[] buffer, int offset, int count) => throw new OutputWriteFailedException(0, "disk full");

        public override void Write(ReadOnlySpan<byte> buffer) => throw new OutputWriteFailedException(0, "disk full");

        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default) => throw new OutputWriteFailedException(0, "disk full");

        public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) => throw new OutputWriteFailedException(0, "disk full");
    }

    [TestMethod]
    public async Task ExecuteAsync_WithoutGrpcProtoOnAServerWithoutReflection_FailsWithExit22NamingGrpcProto()
    {
        byte[] reply = GrpcServerReply.Of(GrpcServerReply.Headers(true, ":status", "200", "content-type", "application/grpc", "grpc-status", "12"));
        var context = new TransferContext { Url = CurlUrl.Parse(GreeterUrl), Output = new MemoryStream() };

        TransferResult result = await new GrpcProtocolHandler(new ScriptedConnector(ConnectResult.Connected(new ScriptedConnection(reply), null))).ExecuteAsync(context);

        Assert.AreEqual(CurlExitCode.HttpReturnedError, result.ExitCode);
        Assert.AreEqual("The server did not answer gRPC server reflection (grpc-status 12 (UNIMPLEMENTED): ); give the method's .proto file with --grpc-proto", result.ErrorMessage);
    }

    [TestMethod]
    public async Task ExecuteAsync_PathNotServiceAndMethod_FailsWithExit3()
    {
        using var proto = new ProtoFixture();

        TransferResult result = await new Call([]).RunAsync("grpc://example.com/helloworld.Greeter", proto.GreeterPath, "{}");

        Assert.AreEqual(CurlExitCode.UrlMalformat, result.ExitCode);
    }

    [TestMethod]
    public async Task ExecuteAsync_DataNotJsonOfTheInputType_FailsWithExit2()
    {
        using var proto = new ProtoFixture();

        TransferResult result = await new Call([]).RunAsync(GreeterUrl, proto.GreeterPath, "{\"nope\":1}");

        Assert.AreEqual(CurlExitCode.FailedInit, result.ExitCode);
        Assert.StartsWith("-d: the data is not a helloworld.HelloRequest message as JSON", result.ErrorMessage);
    }

    [TestMethod]
    public async Task ExecuteAsync_WithoutContext_Throws() =>
        await Assert.ThrowsExactlyAsync<ArgumentNullException>(async () => await new GrpcProtocolHandler(new ScriptedConnector(ConnectResult.Failed(CurlExitCode.CouldntConnect, "x"))).ExecuteAsync(null!));

    [TestMethod]
    [DataRow("grpc://h/a/b", true)]
    [DataRow("GRPCS://h/a/b", true)]
    [DataRow("http://h/a/b", false)]
    public void Serves_GivesTrueForGrpcAndGrpcsOnly(string url, bool expected) =>
        Assert.AreEqual(expected, GrpcProtocolHandler.Serves(CurlUrl.Parse(url)));

    [TestMethod]
    public void SupportedSchemes_AreGrpcAndGrpcs() =>
        CollectionAssert.AreEqual(new[] { "grpc", "grpcs" }, new GrpcProtocolHandler(null!).SupportedSchemes.ToArray());

    /// <summary>Reads the request's header fields and its DATA bytes from what the client sent after the connection preface.</summary>
    [TestMethod]
    public async Task ExecuteAsync_UploadWithGrpcProto_SendsTheFileAsTheRequestMessage()
    {
        using var proto = new ProtoFixture();
        var call = new Call(GrpcServerReply.Of(GrpcServerReply.Headers(false, GrpcServerReply.OkHeaders), GrpcServerReply.Message(ReplyHi), GrpcServerReply.Trailers(0)));

        TransferResult result = await call.RunAsync(GreeterUrl, proto.GreeterPath, null, upload: "{\"name\":\"zed\"}");

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        (_, byte[] data) = await SentRequestAsync(call.Connection.Sent);
        CollectionAssert.AreEqual((byte[])[0, 0, 0, 0, 5, 0x0A, 0x03, 0x7A, 0x65, 0x64], data);
    }

    [TestMethod]
    public async Task ExecuteAsync_DataAndUpload_SendsTheDataNotTheFile()
    {
        using var proto = new ProtoFixture();
        var call = new Call(GrpcServerReply.Of(GrpcServerReply.Headers(false, GrpcServerReply.OkHeaders), GrpcServerReply.Message(ReplyHi), GrpcServerReply.Trailers(0)));

        TransferResult result = await call.RunAsync(GreeterUrl, proto.GreeterPath, "{\"name\":\"zed\"}", upload: "{\"name\":\"other\"}");

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        (_, byte[] data) = await SentRequestAsync(call.Connection.Sent);
        CollectionAssert.AreEqual((byte[])[0, 0, 0, 0, 5, 0x0A, 0x03, 0x7A, 0x65, 0x64], data);
    }

    [TestMethod]
    public async Task ExecuteAsync_UploadWithoutGrpcProto_SendsTheFileAsTheRequestMessageAfterReflection()
    {
        byte[] reply = Reflection.ReflectionFixture.Server(
            Reflection.ReflectionFixture.Headers(1, false, GrpcServerReply.OkHeaders),
            Reflection.ReflectionFixture.Message(1, Reflection.ReflectionFixture.FilesResponse(Reflection.ReflectionFixture.HelloWorldFile)),
            Reflection.ReflectionFixture.Trailers(1, 0),
            Reflection.ReflectionFixture.Headers(3, false, GrpcServerReply.OkHeaders),
            Reflection.ReflectionFixture.Message(3, ReplyHi),
            Reflection.ReflectionFixture.Trailers(3, 0));
        var connection = new ScriptedConnection(reply);
        var context = new TransferContext { Url = CurlUrl.Parse(GreeterUrl), Output = new MemoryStream(), Upload = new MemoryStream(Encoding.UTF8.GetBytes("{\"name\":\"World\"}")) };

        TransferResult result = await new GrpcProtocolHandler(new ScriptedConnector(ConnectResult.Connected(connection, null))).ExecuteAsync(context);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        List<byte[]> call = await Reflection.ReflectionFixture.SentMessagesAsync(connection.Sent, 3);
        CollectionAssert.AreEqual(HelloWorld, call.Single());
    }

    [TestMethod]
    public async Task ExecuteAsync_DpopWithoutGrpcProto_ProvesTheReflectionRequestAndTheCallEachForItsOwnPostAndUrl_Rfc9449Section4Point2()
    {
        string directory = Directory.CreateTempSubdirectory("grpc-dpop-").FullName;
        try
        {
            string keyFile = Path.Combine(directory, "key.pem");
            using (var key = ECDsa.Create(ECCurve.NamedCurves.nistP256))
            {
                await File.WriteAllTextAsync(keyFile, key.ExportECPrivateKeyPem());
            }

            ITransferHook dpop = DpopExtension.HookFor(new ExtensionOptionValues(new Dictionary<string, string> { [DpopExtension.Option.Name] = keyFile }))!;
            byte[] reply = Reflection.ReflectionFixture.Server(
                Reflection.ReflectionFixture.Headers(1, false, GrpcServerReply.OkHeaders),
                Reflection.ReflectionFixture.Message(1, Reflection.ReflectionFixture.FilesResponse(Reflection.ReflectionFixture.HelloWorldFile)),
                Reflection.ReflectionFixture.Trailers(1, 0),
                Reflection.ReflectionFixture.Headers(3, false, GrpcServerReply.OkHeaders),
                Reflection.ReflectionFixture.Message(3, ReplyHi),
                Reflection.ReflectionFixture.Trailers(3, 0));
            var connection = new ScriptedConnection(reply);
            var handler = new GrpcProtocolHandler(new ScriptedConnector(ConnectResult.Connected(connection, null)));
            var context = new TransferContext { Url = CurlUrl.Parse(GreeterUrl), Output = new MemoryStream(), Http = new Curl.Protocol.Abstractions.HttpRequestOptions { Headers = ["X-Trace: abc"] } };

            TransferResult result = await dpop.ExecuteAsync(context, handler.ExecuteAsync);

            Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
            List<List<HeaderField>> requests = await SentHeaderBlocksAsync(connection.Sent);
            Assert.HasCount(2, requests);
            JsonElement[] proofs = [.. requests.Select(static headers => ClaimsOf(headers.Single(static field => field.Name == "dpop").Value))];
            CollectionAssert.AreEqual(new[] { "POST", "POST" }, proofs.Select(static proof => proof.GetProperty("htm").GetString()).ToArray());
            CollectionAssert.AreEqual(
                new[] { "http://example.com:50051/grpc.reflection.v1.ServerReflection/ServerReflectionInfo", "http://example.com:50051/helloworld.Greeter/SayHello" },
                proofs.Select(static proof => proof.GetProperty("htu").GetString()).ToArray());
            Assert.AreNotEqual(proofs[0].GetProperty("jti").GetString(), proofs[1].GetProperty("jti").GetString());
            Assert.IsTrue(requests.All(static headers => headers.Any(static field => field is { Name: "x-trace", Value: "abc" })));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [TestMethod]
    public async Task ExecuteAsync_DpopReflectionRefusedWithANewNonce_RetriesOnceWithTheNonceInBothProofs_Rfc9449Section9()
    {
        string directory = Directory.CreateTempSubdirectory("grpc-dpop-").FullName;
        try
        {
            string keyFile = Path.Combine(directory, "key.pem");
            using (var key = ECDsa.Create(ECCurve.NamedCurves.nistP256))
            {
                await File.WriteAllTextAsync(keyFile, key.ExportECPrivateKeyPem());
            }

            ITransferHook dpop = DpopExtension.HookFor(new ExtensionOptionValues(new Dictionary<string, string> { [DpopExtension.Option.Name] = keyFile }))!;
            var refused = new ScriptedConnection(Reflection.ReflectionFixture.Server(
                Reflection.ReflectionFixture.Headers(1, true, ":status", "401", "www-authenticate", "DPoP error=\"use_dpop_nonce\"", "dpop-nonce", "n-1")));
            var accepted = new ScriptedConnection(Reflection.ReflectionFixture.Server(
                Reflection.ReflectionFixture.Headers(1, false, GrpcServerReply.OkHeaders),
                Reflection.ReflectionFixture.Message(1, Reflection.ReflectionFixture.FilesResponse(Reflection.ReflectionFixture.HelloWorldFile)),
                Reflection.ReflectionFixture.Trailers(1, 0),
                Reflection.ReflectionFixture.Headers(3, false, GrpcServerReply.OkHeaders),
                Reflection.ReflectionFixture.Message(3, ReplyHi),
                Reflection.ReflectionFixture.Trailers(3, 0)));
            var handler = new GrpcProtocolHandler(new QueuedConnector(refused, accepted));
            var context = new TransferContext { Url = CurlUrl.Parse(GreeterUrl), Output = new MemoryStream(), Http = new Curl.Protocol.Abstractions.HttpRequestOptions() };

            TransferResult result = await dpop.ExecuteAsync(context, handler.ExecuteAsync);

            Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
            List<HeaderField> first = (await SentHeaderBlocksAsync(refused.Sent)).Single();
            Assert.IsFalse(ClaimsOf(first.Single(static field => field.Name == "dpop").Value).TryGetProperty("nonce", out _));
            List<List<HeaderField>> retry = await SentHeaderBlocksAsync(accepted.Sent);
            CollectionAssert.AreEqual(
                new[] { "n-1", "n-1" },
                retry.Select(static headers => ClaimsOf(headers.Single(static field => field.Name == "dpop").Value).GetProperty("nonce").GetString()).ToArray());
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    /// <summary>A connector that gives one connection per connect, in the order given.</summary>
    private sealed class QueuedConnector(params IConnection[] connections) : IConnector
    {
        private readonly Queue<IConnection> waiting = new(connections);

        public ValueTask<ConnectResult> ConnectAsync(ConnectTarget target, CancellationToken cancellationToken) =>
            ValueTask.FromResult(ConnectResult.Connected(waiting.Dequeue(), null));
    }

    /// <summary>Gives the header block of each request sent, in order, decoded with the connection's one HPACK table.</summary>
    private static async Task<List<List<HeaderField>>> SentHeaderBlocksAsync(byte[] sent)
    {
        using var stream = new MemoryStream(sent, Http2Connection.ClientPreface.Length, sent.Length - Http2Connection.ClientPreface.Length);
        var decoder = new HpackDecoder();
        List<List<HeaderField>> blocks = [];
        while (await Http2FrameCodec.ReadAsync(stream, 1 << 20, CancellationToken.None) is { } frame)
        {
            if (frame.Type == Http2FrameType.Headers)
            {
                blocks.Add([.. decoder.Decode(frame.Payload.Span)]);
            }
        }

        return blocks;
    }

    private static JsonElement ClaimsOf(string proof)
    {
        using var claims = JsonDocument.Parse(Base64Url.DecodeFromChars(proof.Split('.')[1]));
        return claims.RootElement.Clone();
    }

    private static IOException Reset() => new("reset", new System.Net.Sockets.SocketException((int)System.Net.Sockets.SocketError.ConnectionReset));

    [TestMethod]
    public async Task ExecuteAsync_ResetWhileReadingWithGrpcProto_FailsWithExit56()
    {
        using var proto = new ProtoFixture();
        var connection = new ScriptedConnection([], readFailure: Reset());
        var context = new GrpcProtoContext(new TransferContext { Url = CurlUrl.Parse(GreeterUrl), Output = new MemoryStream(), PostData = Encoding.UTF8.GetBytes("{}") }, proto.GreeterPath);

        TransferResult result = await new GrpcProtocolHandler(new ScriptedConnector(ConnectResult.Connected(connection, null))).ExecuteAsync(context);

        Assert.AreEqual(CurlExitCode.RecvError, result.ExitCode);
        Assert.AreEqual("Recv failure: Connection was reset", result.ErrorMessage);
    }

    [TestMethod]
    public async Task ExecuteAsync_ResetWhileReadingReflection_FailsWithExit56()
    {
        var connection = new ScriptedConnection([], readFailure: Reset());
        var context = new TransferContext { Url = CurlUrl.Parse(GreeterUrl), Output = new MemoryStream(), PostData = Encoding.UTF8.GetBytes("{}") };

        TransferResult result = await new GrpcProtocolHandler(new ScriptedConnector(ConnectResult.Connected(connection, null))).ExecuteAsync(context);

        Assert.AreEqual(CurlExitCode.RecvError, result.ExitCode);
        Assert.AreEqual("Recv failure: Connection was reset", result.ErrorMessage);
    }

    [TestMethod]
    public async Task ExecuteAsync_ResetWhileWritingTheRequest_FailsWithExit55()
    {
        using var proto = new ProtoFixture();
        var connection = new ScriptedConnection([], writeFailure: Reset());
        var context = new GrpcProtoContext(new TransferContext { Url = CurlUrl.Parse(GreeterUrl), Output = new MemoryStream(), PostData = Encoding.UTF8.GetBytes("{}") }, proto.GreeterPath);

        TransferResult result = await new GrpcProtocolHandler(new ScriptedConnector(ConnectResult.Connected(connection, null))).ExecuteAsync(context);

        Assert.AreEqual(CurlExitCode.SendError, result.ExitCode);
        Assert.AreEqual("Send failure: Connection was reset", result.ErrorMessage);
    }

    private static async Task<(List<HeaderField> Headers, byte[] Data)> SentRequestAsync(byte[] sent)
    {
        using var stream = new MemoryStream(sent, Http2Connection.ClientPreface.Length, sent.Length - Http2Connection.ClientPreface.Length);
        List<HeaderField> headers = [];
        var data = new MemoryStream();
        while (await Http2FrameCodec.ReadAsync(stream, 1 << 20, CancellationToken.None) is { } frame)
        {
            if (frame.StreamId == 1 && frame.Type == Http2FrameType.Headers)
            {
                headers.AddRange(new HpackDecoder().Decode(frame.Payload.Span));
            }
            else if (frame.StreamId == 1 && frame.Type == Http2FrameType.Data)
            {
                data.Write(frame.Payload.Span);
            }
        }

        return (headers, data.ToArray());
    }

    [TestMethod]
    public async Task ExecuteAsync_MaxTimeDuringReflection_ReportsOperationTimedOut()
    {
        var clock = new ManualClock();
        using var watchdog = new Curl.Core.MaxTimeWatchdog(TimeSpan.FromSeconds(2), clock);
        var connection = new HangingConnection(GrpcServerReply.Of());
        var progress = new CountingProgress();
        var context = new TransferContext { Url = CurlUrl.Parse(GreeterUrl), Output = new MemoryStream(), PostData = Encoding.UTF8.GetBytes("{}"), Progress = watchdog.WatchProgress(progress), CancellationToken = watchdog.Token };
        Task<TransferResult> call = new GrpcProtocolHandler(new ScriptedConnector(ConnectResult.Connected(connection, null))).ExecuteAsync(context).AsTask();

        await connection.Hanging.Task;
        clock.Fire(TimeSpan.FromSeconds(2));
        await Assert.ThrowsAsync<OperationCanceledException>(() => call);

        Assert.AreEqual(CurlExitCode.OperationTimedOut, watchdog.Failure.ExitCode);
        Assert.AreEqual("Operation timed out after 2000 milliseconds with 0 bytes received", watchdog.Failure.ErrorMessage);
        Assert.AreEqual(1, progress.TransferStarted);
    }

    [TestMethod]
    public async Task ExecuteAsync_MaxTimeWhileConnecting_ReportsConnectionTimedOut()
    {
        var clock = new ManualClock();
        using var watchdog = new Curl.Core.MaxTimeWatchdog(TimeSpan.FromSeconds(2), clock);
        var progress = new CountingProgress();
        var connector = new HangingConnector();
        var context = new TransferContext { Url = CurlUrl.Parse(GreeterUrl), Output = new MemoryStream(), PostData = Encoding.UTF8.GetBytes("{}"), Progress = watchdog.WatchProgress(progress), CancellationToken = watchdog.Token };
        Task<TransferResult> call = new GrpcProtocolHandler(connector).ExecuteAsync(context).AsTask();

        await connector.Hanging.Task;
        clock.Fire(TimeSpan.FromSeconds(2));
        await Assert.ThrowsAsync<OperationCanceledException>(() => call);

        Assert.AreEqual("Connection timed out after 2000 milliseconds", watchdog.Failure.ErrorMessage);
        Assert.AreEqual(0, progress.TransferStarted);
    }

    [TestMethod]
    public async Task ExecuteAsync_WithGrpcProto_ReportsTransferStartedOnce()
    {
        using var proto = new ProtoFixture();
        var progress = new CountingProgress();
        var reply = GrpcServerReply.Of(GrpcServerReply.Headers(true, ":status", "200", "content-type", "application/grpc", "grpc-status", "0"));
        var context = new GrpcProtoContext(new TransferContext { Url = CurlUrl.Parse(GreeterUrl), Output = new MemoryStream(), PostData = Encoding.UTF8.GetBytes("{}"), Progress = progress }, proto.GreeterPath);

        await new GrpcProtocolHandler(new ScriptedConnector(ConnectResult.Connected(new ScriptedConnection(reply), null))).ExecuteAsync(context);

        Assert.AreEqual(1, progress.TransferStarted);
    }

    [TestMethod]
    public async Task ExecuteAsync_WithReflection_ReportsTransferStartedOnce()
    {
        byte[] reply = Reflection.ReflectionFixture.Server(
            Reflection.ReflectionFixture.Headers(1, false, GrpcServerReply.OkHeaders),
            Reflection.ReflectionFixture.Message(1, Reflection.ReflectionFixture.FilesResponse(Reflection.ReflectionFixture.HelloWorldFile)),
            Reflection.ReflectionFixture.Trailers(1, 0),
            Reflection.ReflectionFixture.Headers(3, false, GrpcServerReply.OkHeaders),
            Reflection.ReflectionFixture.Message(3, ReplyHi),
            Reflection.ReflectionFixture.Trailers(3, 0));
        var progress = new CountingProgress();
        var context = new TransferContext { Url = CurlUrl.Parse(GreeterUrl), Output = new MemoryStream(), PostData = Encoding.UTF8.GetBytes("{\"name\":\"World\"}"), Progress = progress };

        await new GrpcProtocolHandler(new ScriptedConnector(ConnectResult.Connected(new ScriptedConnection(reply), null))).ExecuteAsync(context);

        Assert.AreEqual(1, progress.TransferStarted);
    }

    private sealed class CountingProgress : ITransferProgress
    {
        public int TransferStarted { get; private set; }

        public void ReportTransferStarted() => TransferStarted++;

        public void ReportDownloaded(long bytesSoFar, long? expectedTotal)
        {
        }

        public void ReportUploaded(long bytesSoFar, long? expectedTotal)
        {
        }
    }

    /// <summary>A clock whose one timer fires when the test says, after the test has moved time on.</summary>
    private sealed class ManualClock : TimeProvider
    {
        private long ticks;
        private TimerCallback? callback;

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override long GetTimestamp() => ticks;

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            this.callback = callback;
            return new NoTimer();
        }

        public void Fire(TimeSpan elapsed)
        {
            ticks += elapsed.Ticks;
            callback!(null);
        }

        private sealed class NoTimer : ITimer
        {
            public bool Change(TimeSpan dueTime, TimeSpan period) => true;

            public void Dispose()
            {
            }

            public ValueTask DisposeAsync() => ValueTask.CompletedTask;
        }
    }

    /// <summary>A connection that gives its scripted bytes, then waits for cancellation on the next read.</summary>
    private sealed class HangingConnection(byte[] reply) : IConnection
    {
        private readonly ScriptedConnection inner = new(reply);
        private int served;

        public TaskCompletionSource Hanging { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public bool IsSecure => false;

        public System.Net.EndPoint? RemoteEndPoint => null;

        public bool IsDisposed => inner.IsDisposed;

        public async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken)
        {
            int read = served < reply.Length ? await inner.ReadAsync(buffer, cancellationToken) : 0;
            if (read > 0)
            {
                served += read;
                return read;
            }

            Hanging.TrySetResult();
            await Task.Delay(Timeout.Infinite, cancellationToken);
            return 0;
        }

        public ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken) => inner.WriteAsync(buffer, cancellationToken);

        public ValueTask FlushAsync(CancellationToken cancellationToken) => inner.FlushAsync(cancellationToken);

        public ValueTask DisposeAsync() => inner.DisposeAsync();
    }

    private sealed class HangingConnector : IConnector
    {
        public TaskCompletionSource Hanging { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public async ValueTask<ConnectResult> ConnectAsync(ConnectTarget target, CancellationToken cancellationToken)
        {
            Hanging.TrySetResult();
            await Task.Delay(Timeout.Infinite, cancellationToken);
            return default!;
        }
    }

    /// <summary>One call through the handler over a scripted connection.</summary>
    [TestMethod]
    [DataRow(null, 1L, CurlExitCode.FilesizeExceeded)]
    [DataRow(5L, null, CurlExitCode.NotBuiltIn)]
    public async Task ExecuteAsync_ResumeOrMaxFileSize_IsNotIgnored_Ext246(long? resumeFrom, long? maxFileSize, CurlExitCode expected)
    {
        using var proto = new ProtoFixture();
        var connection = new ScriptedConnection(GrpcServerReply.Of(GrpcServerReply.Headers(false, GrpcServerReply.OkHeaders), GrpcServerReply.Message(ReplyHi), GrpcServerReply.Trailers(0)));
        MemoryStream output = new();
        TransferContext context = new() { Url = CurlUrl.Parse(GreeterUrl), Output = output, ResumeFrom = resumeFrom, MaxFileSize = maxFileSize };

        TransferResult result = await new GrpcProtocolHandler(new ScriptedConnector(ConnectResult.Connected(connection))).ExecuteAsync(new GrpcProtoContext(context, proto.GreeterPath));

        Assert.AreEqual(expected, result.ExitCode, result.ErrorMessage);
        Assert.AreEqual(0, output.Length);
    }

    private sealed class Call(byte[] reply, string? applicationProtocol = null)
    {
        private readonly MemoryStream output = new();

        public ScriptedConnection Connection { get; } = new(reply);

        public ScriptedConnector Connector { get; } = new(ConnectResult.Connected(new ScriptedConnection(reply), null, applicationProtocol: applicationProtocol));

        public string Output => Encoding.UTF8.GetString(output.ToArray());

        public async Task<TransferResult> RunAsync(string url, string protoPath, string? data, TimeSpan? maxTime = null, Curl.Protocol.Abstractions.HttpRequestOptions? http = null, string? upload = null)
        {
            var connector = new RecordingConnector(this, applicationProtocol);
            var context = new TransferContext
            {
                Url = CurlUrl.Parse(url),
                Output = output,
                PostData = data is null ? default(ReadOnlyMemory<byte>?) : Encoding.UTF8.GetBytes(data),
                Upload = upload is null ? null : new MemoryStream(Encoding.UTF8.GetBytes(upload)),
                MaxTime = maxTime,
                Http = http,
            };
            return await new GrpcProtocolHandler(connector).ExecuteAsync(new GrpcProtoContext(context, protoPath));
        }

        private sealed class RecordingConnector(Call call, string? applicationProtocol) : IConnector
        {
            public ValueTask<ConnectResult> ConnectAsync(ConnectTarget target, CancellationToken cancellationToken)
            {
                _ = call.Connector.ConnectAsync(target, cancellationToken);
                return ValueTask.FromResult(ConnectResult.Connected(call.Connection, null, applicationProtocol: applicationProtocol));
            }
        }
    }
}
