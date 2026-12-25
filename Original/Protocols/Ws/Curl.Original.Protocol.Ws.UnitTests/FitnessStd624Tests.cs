using Curl.Original.Protocol.Ws.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Ws;

/// <summary>
/// STD-624 (BL-7196): ten pings that arrive one byte per read get ten pongs. Pings that complete in one read still get
/// one pong, for the last (ADR-0131, measured again on curl 8.24.0), so how many pongs a fast sender gets depends on
/// how its bytes fall into reads, with curl as with Curl.
/// </summary>
[TestClass]
public sealed class FitnessStd624Tests
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public async Task ReceiveUntilClosedAsync_TenPingsOneByteAtATime_SendsTenPongs()
    {
        byte[] pings = [.. Enumerable.Range(0, 10).SelectMany(number => new byte[] { 0x89, 0x01, (byte)('a' + number) })];
        var connection = new ScriptedConnection([.. pings.Select(value => new[] { value })]);
        var receiver = new WsFrameReceiver(connection, new ScriptedRandomSource(0, 0, 0, 0), NoTransferProgress.Instance, NoTransferEvents.Instance);

        await receiver.ReceiveUntilClosedAsync((_, _) => ValueTask.CompletedTask, TestContext.CancellationToken);

        // With a zero mask each pong is 8a 81 00 00 00 00 and the ping's payload byte.
        byte[] expected = [.. Enumerable.Range(0, 10).SelectMany(number => new byte[] { 0x8a, 0x81, 0, 0, 0, 0, (byte)('a' + number) })];
        CollectionAssert.AreEqual(expected, connection.Sent);
    }
}
