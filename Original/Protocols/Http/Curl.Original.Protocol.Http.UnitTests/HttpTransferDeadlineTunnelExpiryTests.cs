using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Pins ADR-2039 (BL-7598): a connect <c>--connect-timeout</c> ends is exit 28 whatever failure the connector gives as the
/// limit passes, ngtcp2's handshake expiry inside a CONNECT-UDP tunnel included.
/// </summary>
[TestClass]
public sealed class HttpTransferDeadlineTunnelExpiryTests
{
    private const string HandshakeExpired = "ngtcp2_conn_handle_expiry returned error: ERR_HANDSHAKE_TIMEOUT";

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
    [DataRow(CurlExitCode.SendError, HandshakeExpired)]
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
