using Curl.Protocol.Abstractions;

namespace Curl.Engine;

/// <summary>
/// Pins <see cref="EngineTransferState.ConnectionIdAfter" /> (STD-635, BL-7499): a transfer that left a dead connection and
/// could not send its upload again prints that connection's <c>%{conn_id}</c>, as curl 8.24.0 does on Windows and Linux.
/// </summary>
[TestClass]
public sealed class FitnessStd635Tests
{
    [TestMethod]
    [DataRow(null, CurlExitCode.SendFailRewind, 3L, DisplayName = "an upload that cannot be sent again: the connection it left")]
    [DataRow(null, CurlExitCode.UnsupportedProtocol, 3L, DisplayName = "a redirect to a scheme curl refuses: the connection it left")]
    [DataRow(null, CurlExitCode.UrlMalformat, 3L, DisplayName = "a redirect to a URL curl refuses: the connection it left")]
    [DataRow(null, CurlExitCode.CouldntConnect, null, DisplayName = "any other end: none yet")]
    [DataRow(5L, CurlExitCode.SendFailRewind, 5L, DisplayName = "a transfer that has a connection: its own")]
    public void ConnectionIdAfter_LeftConnection_IsKeptOnlyWithoutAnotherAfterExit65(long? held, CurlExitCode endedWith, long? expected)
    {
        EngineTransferState state = new() { ConnectionId = held, LeftConnectionId = 3 };

        Assert.AreEqual(expected, state.ConnectionIdAfter(TransferResult.Failure(endedWith, "ended")));
    }

    [TestMethod]
    public void ConnectionIdAfter_TransferACallbackAborted_HoldsNone() =>
        Assert.IsNull(new EngineTransferState { LeftConnectionId = 3 }.ConnectionIdAfter(null));
}
