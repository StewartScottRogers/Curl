using Curl.Extension.Abstractions.Transfer;
using Curl.Http2;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Grpc.Client;

/// <summary>
/// Pins EXT-158 (BL-6465): the <c>grpc-timeout</c> the call sends makes the server cancel at the user's own <c>-m</c>, so
/// a CANCELLED reset or a CANCELLED or DEADLINE_EXCEEDED status that arrives once <c>-m</c> has passed ends the transfer
/// with exit 28, as on every other scheme; before <c>-m</c> has passed it stays exit 22.
/// </summary>
[TestClass]
public sealed class FitnessExt158Tests
{
    private const string GreeterUrl = "grpc://example.com:50051/helloworld.Greeter/SayHello";

    private static readonly TimeSpan PastAnyLimit = TimeSpan.FromMinutes(10);

    private static readonly TimeSpan NeverEnough = TimeSpan.FromMilliseconds(1);

    [TestMethod]
    public async Task ExecuteAsync_CancelResetAfterMaxTime_FailsWithExit28()
    {
        TransferResult result = await RunAsync(GrpcServerReply.Of(Http2FrameFactory.CreateRstStream(1, Http2ErrorCode.Cancel)), TimeSpan.FromSeconds(1), PastAnyLimit);

        Assert.AreEqual(CurlExitCode.OperationTimedOut, result.ExitCode);
        StringAssert.StartsWith(result.ErrorMessage, "Operation timed out after ");
        StringAssert.EndsWith(result.ErrorMessage, " milliseconds with 0 bytes received");
    }

    [TestMethod]
    public async Task ExecuteAsync_CancelResetBeforeMaxTime_FailsWithExit22()
    {
        TransferResult result = await RunAsync(GrpcServerReply.Of(Http2FrameFactory.CreateRstStream(1, Http2ErrorCode.Cancel)), TimeSpan.FromHours(1), NeverEnough);

        Assert.AreEqual(CurlExitCode.HttpReturnedError, result.ExitCode);
    }

    [TestMethod]
    public async Task ExecuteAsync_CancelResetWithoutMaxTime_FailsWithExit22()
    {
        TransferResult result = await RunAsync(GrpcServerReply.Of(Http2FrameFactory.CreateRstStream(1, Http2ErrorCode.Cancel)), null, PastAnyLimit);

        Assert.AreEqual(CurlExitCode.HttpReturnedError, result.ExitCode);
    }

    [TestMethod]
    public async Task ExecuteAsync_OtherResetAfterMaxTime_StaysExit22()
    {
        TransferResult result = await RunAsync(GrpcServerReply.Of(Http2FrameFactory.CreateRstStream(1, Http2ErrorCode.RefusedStream)), TimeSpan.FromSeconds(1), PastAnyLimit);

        Assert.AreEqual(CurlExitCode.HttpReturnedError, result.ExitCode);
    }

    [TestMethod]
    [DataRow(1)]
    [DataRow(4)]
    public async Task ExecuteAsync_CancelledOrDeadlineExceededTrailersAfterMaxTime_FailsWithExit28(int status)
    {
        byte[] reply = GrpcServerReply.Of(GrpcServerReply.Headers(false, GrpcServerReply.OkHeaders), GrpcServerReply.Trailers(status, "Deadline Exceeded"));

        TransferResult result = await RunAsync(reply, TimeSpan.FromSeconds(1), PastAnyLimit);

        Assert.AreEqual(CurlExitCode.OperationTimedOut, result.ExitCode);
    }

    [TestMethod]
    public async Task ExecuteAsync_DeadlineExceededTrailersBeforeMaxTime_FailsWithExit22()
    {
        byte[] reply = GrpcServerReply.Of(GrpcServerReply.Headers(false, GrpcServerReply.OkHeaders), GrpcServerReply.Trailers(4, "Deadline Exceeded"));

        TransferResult result = await RunAsync(reply, TimeSpan.FromHours(1), NeverEnough);

        Assert.AreEqual(CurlExitCode.HttpReturnedError, result.ExitCode);
    }

    [TestMethod]
    public async Task ExecuteAsync_OperationStartedGiven_CountsMaxTimeFromIt()
    {
        TransferResult result = await RunAsync(GrpcServerReply.Of(Http2FrameFactory.CreateRstStream(1, Http2ErrorCode.Cancel)), TimeSpan.FromSeconds(1), TimeSpan.FromMilliseconds(1), operationStarted: -TimeSpan.FromSeconds(5).Ticks);

        Assert.AreEqual(CurlExitCode.OperationTimedOut, result.ExitCode);
    }

    private static async Task<TransferResult> RunAsync(byte[] reply, TimeSpan? maxTime, TimeSpan clockStep, long? operationStarted = null)
    {
        using var proto = new ProtoFixture();
        var connector = new ScriptedConnector(ConnectResult.Connected(new ScriptedConnection(reply), null));
        var context = new TransferContext
        {
            Url = CurlUrl.Parse(GreeterUrl),
            Output = new MemoryStream(),
            PostData = "{}"u8.ToArray(),
            MaxTime = maxTime,
            OperationStarted = operationStarted,
            TimeProvider = new SteppingClock(clockStep),
        };

        return await new GrpcProtocolHandler(connector).ExecuteAsync(new GrpcProtoContext(context, proto.GreeterPath));
    }

    /// <summary>A clock that moves on by one fixed step every time it is read, so a test sets how much time a call takes.</summary>
    private sealed class SteppingClock(TimeSpan step) : TimeProvider
    {
        private long ticks;

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override long GetTimestamp() => ticks += step.Ticks;
    }
}
