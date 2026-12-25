using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;

using CountingTransferEvents = Curl.Networking.HandshakeCapturingTransferEventsTests.CountingTransferEvents;

namespace Curl.Networking;

/// <summary>
/// Pins BL-6872 (ADR-1656): every plaintext connection of this library passes <see cref="IConnection.WriteWithoutBlockingAsync" />
/// to the connection it wraps or sends what its socket takes, so a connect-only <c>curl_ws_send</c> stops where the
/// socket's send buffer does.
/// </summary>
[TestClass]
public sealed class WriteWithoutBlockingForwardingTests
{
    private static readonly byte[] Five = [1, 2, 3, 4, 5];

    [TestMethod]
    public async Task WriteWithoutBlockingAsync_OnAPooledConnection_TakesWhatTheUnderlyingConnectionTakes()
    {
        FakeConnector opener = new();
        await using PoolingConnector pool = new(opener, new ManualTimeProvider());
        ConnectResult result = await pool.ConnectAsync(new ConnectTarget("origin.example", 80, false) { PoolScheme = "http" }, CancellationToken.None);
        opener.Opened[0].RoomWithoutWaiting = 3;

        int taken = await result.Connection!.WriteWithoutBlockingAsync(Five, CancellationToken.None);

        Assert.AreEqual(3, taken);
        CollectionAssert.AreEqual(new byte[] { 1, 2, 3 }, opener.Opened[0].Written);
    }

    [TestMethod]
    public async Task WriteWithoutBlockingAsync_OnAReadAheadServedConnection_TakesWhatThePlaintextConnectionTakes()
    {
        ScriptedConnection plaintext = new([]) { RoomWithoutWaiting = 2 };
        await using ConnectionStream transport = new(plaintext);
        ReadAheadServedConnection connection = new(plaintext, transport);

        int taken = await connection.WriteWithoutBlockingAsync(Five, CancellationToken.None);

        Assert.AreEqual(2, taken);
        CollectionAssert.AreEqual(new byte[] { 1, 2 }, plaintext.Written);
    }

    [TestMethod]
    public async Task WriteWithoutBlockingAsync_OnATraceConnectionThatTookPartOfTheBytes_WritesTheSendLineWithTheCountTaken()
    {
        ScriptedConnection inner = new([]) { RoomWithoutWaiting = 4 };
        CountingTransferEvents events = new();
        TcpIoTraceConnection connection = new(inner, events, TcpIoTraceConnection.HttpLines);

        int taken = await connection.WriteWithoutBlockingAsync(Five, CancellationToken.None);

        Assert.AreEqual(4, taken);
        CollectionAssert.AreEqual(new[] { "[TCP] send(len=5) -> 0, 4" }, events.Calls);
    }

    [TestMethod]
    public async Task WriteWithoutBlockingAsync_OnATraceConnectionThatTookNothing_WritesCurlsWouldBlockSendLine()
    {
        ScriptedConnection inner = new([]);
        CountingTransferEvents events = new();
        TcpIoTraceConnection connection = new(inner, events, TcpIoTraceConnection.HttpLines);

        int taken = await connection.WriteWithoutBlockingAsync(Five, CancellationToken.None);

        Assert.AreEqual(0, taken);
        CollectionAssert.AreEqual(new[] { "[TCP] send(len=5) -> 81, 0" }, events.Calls);
    }

    [TestMethod]
    public async Task WriteWithoutBlockingAsync_OnAStreamConnectionWhoseSocketTakesPartOfTheBytes_AnswersTheCountTaken()
    {
        MemoryStream stream = new();
        StreamConnection connection = new(stream, null) { SendWithoutBlocking = (_, buffer) => buffer.Length - 2 };

        int taken = await connection.WriteWithoutBlockingAsync(Five, CancellationToken.None);

        Assert.AreEqual(3, taken);
        Assert.AreEqual(0, stream.Length);
    }

    [TestMethod]
    public async Task WriteWithoutBlockingAsync_OnAStreamConnectionWhoseSocketTakesNothing_AnswersZeroAtOnce()
    {
        MemoryStream stream = new();
        StreamConnection connection = new(stream, null) { SendWithoutBlocking = (_, _) => 0 };

        int taken = await connection.WriteWithoutBlockingAsync(Five, CancellationToken.None);

        Assert.AreEqual(0, taken);
        Assert.AreEqual(0, stream.Length);
    }

    [TestMethod]
    public async Task WriteWithoutBlockingAsync_OnAStreamConnectionWithNoSocketUnderIt_WritesTheWholeBuffer()
    {
        MemoryStream stream = new();
        StreamConnection connection = new(stream, null) { SendWithoutBlocking = (_, _) => null };

        int taken = await connection.WriteWithoutBlockingAsync(Five, CancellationToken.None);

        Assert.AreEqual(5, taken);
        CollectionAssert.AreEqual(Five, stream.ToArray());
    }
}
