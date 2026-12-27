using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Pins BL-7422 (ADR-1987): <c>--connect-timeout</c> ending a silent handshake inside a CONNECT-UDP tunnel is the
/// connector's exit 55, as curl 8.24.0's, and every other connect it ends is still exit 28.
/// </summary>
[TestClass]
public sealed class HttpTransferDeadlineTunnelExpiryTests
{
    private const string HandshakeExpired = "ngtcp2_conn_handle_expiry returned error: ERR_HANDSHAKE_TIMEOUT";

    [TestMethod]
    public async Task ConnectAsync_TunnelHandshakeExpiresAtTheConnectTimeout_GivesTheConnectorsExit55()
    {
        var (result, events) = await EndedByConnectTimeoutAsync(connector => connector.Finish(ConnectResult.Failed(CurlExitCode.SendError, HandshakeExpired)));

        Assert.AreEqual(CurlExitCode.SendError, result.ExitCode);
        Assert.AreEqual(HandshakeExpired, result.ErrorMessage);
        Assert.IsEmpty(events.Info, "The connector has reported its line already.");
    }

    [TestMethod]
    public async Task ConnectAsync_DirectConnectTheConnectTimeoutEnds_GivesExit28()
    {
        var (result, events) = await EndedByConnectTimeoutAsync(connector => connector.Fail(new OperationCanceledException()));

        Assert.AreEqual(CurlExitCode.OperationTimedOut, result.ExitCode);
        Assert.AreEqual("Connection timeout after 3000 ms", result.ErrorMessage);
        Assert.AreEqual(result.ErrorMessage, events.Info.Single());
    }

    [TestMethod]
    [DataRow(CurlExitCode.SendError, "Send failure: Connection was aborted")]
    [DataRow(CurlExitCode.CouldntConnect, HandshakeExpired)]
    public async Task ConnectAsync_AnotherFailureAsTheConnectTimeoutPasses_GivesExit28(CurlExitCode exitCode, string message)
    {
        var (result, _) = await EndedByConnectTimeoutAsync(connector => connector.Finish(ConnectResult.Failed(exitCode, message)));

        Assert.AreEqual(CurlExitCode.OperationTimedOut, result.ExitCode);
    }

    private static async Task<(ConnectResult Result, RecordingTransferEvents Events)> EndedByConnectTimeoutAsync(Action<LateConnector> end)
    {
        FakeTimeProvider time = new(DateTimeOffset.UnixEpoch);
        RecordingTransferEvents events = new();
        LateConnector connector = new();
        TransferContext context = new()
        {
            Url = CurlUrl.Parse("https://192.0.2.20/"),
            Output = new MemoryStream(),
            TimeProvider = time,
            Events = events,
            ConnectTimeout = TimeSpan.FromSeconds(3),
        };
        using HttpTransferDeadline deadline = new(context);

        Task<ConnectResult> connecting = deadline
            .ConnectAsync(connector, new ConnectTarget("192.0.2.20", 443, true) { Events = events })
            .AsTask();
        await connector.Started;
        time.Advance(TimeSpan.FromSeconds(3));
        end(connector);
        return (await connecting, events);
    }
}
