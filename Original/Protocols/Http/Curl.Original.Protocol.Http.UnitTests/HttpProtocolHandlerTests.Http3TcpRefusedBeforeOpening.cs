using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// EXT-269 (BL-7161, ADR-1813): when the connector refuses the TCP half of an <c>--http3</c> connect before opening
/// anything, as <c>--masque</c>'s does, the transfer waits for QUIC and fails with QUIC's own reason, whichever half goes first.
/// </summary>
public sealed partial class HttpProtocolHandlerTests
{
    private const string TunnelRefusal = "MASQUE proxy refused the connect-udp upgrade with status 407";

    [TestMethod]
    public async Task ExecuteAsync_Http3TcpRefusedBeforeOpeningWhileQuicIsSlow_WaitsForQuicAndFailsAsItDoes()
    {
        FakeTimeProvider time = new(DateTimeOffset.UnixEpoch);
        RacingConnector connector = new();

        Task<TransferResult> transfer = RaceHandler(connector).ExecuteAsync(RaceContext(time)).AsTask();
        await StartTcpAfterTheTimeoutAsync(connector, time);
        connector.TcpResult.SetResult(ConnectResult.RefusedBeforeOpening(CurlExitCode.CouldntConnect, "no TCP"));
        connector.QuicResult.SetResult(MultiplexedConnectResult.Failed(CurlExitCode.CouldntConnect, TunnelRefusal));
        TransferResult result = await transfer;

        WriteResult(result);
        Assert.AreEqual((CurlExitCode.CouldntConnect, TunnelRefusal), (result.ExitCode, result.ErrorMessage));
    }

    [TestMethod]
    public async Task ExecuteAsync_Http3TcpFirstAndRefusedBeforeOpening_FailsAsQuicDoes()
    {
        FakeTimeProvider time = new(DateTimeOffset.UnixEpoch);
        RacingConnector connector = new();

        Task<TransferResult> transfer = RaceHandler(connector).ExecuteAsync(RaceContext(time, options: TcpFirst)).AsTask();
        await connector.TcpStarted;
        connector.TcpResult.SetResult(ConnectResult.RefusedBeforeOpening(CurlExitCode.CouldntConnect, "no TCP"));
        await connector.QuicStarted;
        connector.QuicResult.SetResult(MultiplexedConnectResult.Failed(CurlExitCode.CouldntConnect, TunnelRefusal));
        TransferResult result = await transfer;

        WriteResult(result);
        Assert.AreEqual((CurlExitCode.CouldntConnect, TunnelRefusal), (result.ExitCode, result.ErrorMessage));
    }
}
