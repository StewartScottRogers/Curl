namespace Curl.Networking;

/// <summary>
/// Pins how <see cref="StreamConnection.WriteAsync" /> sends under
/// <see cref="StreamConnection.SendsAsSpaceFrees" />, as libcurl does on Linux (ADR-1946): what the socket
/// takes then, after a wait before each send. The socket is stood in for, so no test opens one.
/// </summary>
[TestClass]
public sealed class StreamConnectionSendsAsSpaceFreesTests
{
    [TestMethod]
    public async Task WriteAsync_WhenTheSocketTakesPartOfTheBytes_WaitsBeforeEachSendOfTheRest()
    {
        var sent = new List<byte>();
        var sentAtEachWait = new List<int>();
        var room = new Queue<int>([3, 0, 2, 10]);
        await using var connection = new StreamConnection(new MemoryStream(), remoteEndPoint: null)
        {
            SendsAsSpaceFrees = true,
            SendWithoutBlocking = (_, bytes) =>
            {
                int taken = Math.Min(room.Dequeue(), bytes.Length);
                sent.AddRange(bytes.Span[..taken]);
                return taken;
            },
            WaitForRoomToSend = (_, _) =>
            {
                sentAtEachWait.Add(sent.Count);
                return ValueTask.CompletedTask;
            },
        };
        byte[] payload = [1, 2, 3, 4, 5, 6, 7, 8];

        await connection.WriteAsync(payload, CancellationToken.None);

        CollectionAssert.AreEqual(payload, sent);
        CollectionAssert.AreEqual(new[] { 0, 3, 3, 5 }, sentAtEachWait);
    }

    [TestMethod]
    public async Task WriteAsync_WhenCancelledWhileTheSocketHasNoRoom_Throws()
    {
        using var cancellation = new CancellationTokenSource();
        await using var connection = new StreamConnection(new MemoryStream(), remoteEndPoint: null)
        {
            SendsAsSpaceFrees = true,
            SendWithoutBlocking = (_, _) => 0,
            WaitForRoomToSend = (_, _) => new ValueTask(cancellation.CancelAsync()),
        };

        await Assert.ThrowsExactlyAsync<OperationCanceledException>(
            async () => await connection.WriteAsync(new byte[] { 1 }, cancellation.Token));
    }

    [TestMethod]
    public async Task WriteAsync_OverAStreamWithNoSocket_WritesEveryByteToTheStream()
    {
        using var stream = new MemoryStream();
        await using var connection = new StreamConnection(stream, remoteEndPoint: null) { SendsAsSpaceFrees = true };

        await connection.WriteAsync(new byte[] { 1, 2, 3 }, CancellationToken.None);

        CollectionAssert.AreEqual(new byte[] { 1, 2, 3 }, stream.ToArray());
    }

    [TestMethod]
    public async Task WriteAsync_WhenNotSendingAsSpaceFrees_LeavesTheSocketAloneAndWritesToTheStream()
    {
        using var stream = new MemoryStream();
        await using var connection = new StreamConnection(stream, remoteEndPoint: null)
        {
            SendsAsSpaceFrees = false,
            SendWithoutBlocking = (_, _) => throw new InvalidOperationException("The socket was asked."),
        };

        await connection.WriteAsync(new byte[] { 1, 2, 3 }, CancellationToken.None);

        CollectionAssert.AreEqual(new byte[] { 1, 2, 3 }, stream.ToArray());
    }
}
