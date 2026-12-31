using System.Net.Sockets;

namespace Curl.Networking;

/// <summary>
/// Linux tells one call only of a reset. When that is a send the socket was holding up, the read finds a bare end, and
/// <see cref="StreamConnection" /> reports the reset the socket still shows, as curl ends with <c>Recv failure</c> (BL-7381).
/// </summary>
[TestClass]
public sealed class StreamConnectionResetBehindAHeldUpWriteTests
{
    [TestMethod]
    public async Task ReadAsync_TheEndAfterAHeldUpWriteOnAResetConnection_FailsAsAReset()
    {
        await using var connection = new StreamConnection(new HeldUpWriteStream(), null) { WasReset = _ => true, SendsAsSpaceFrees = false };
        var write = connection.WriteAsync("upload"u8.ToArray(), CancellationToken.None);

        var failure = await Assert.ThrowsAsync<IOException>(async () => await connection.ReadAsync(new byte[1], CancellationToken.None));

        Assert.AreEqual(SocketError.ConnectionReset, ((SocketException)failure.InnerException!).SocketErrorCode);
        Assert.IsFalse(write.IsCompleted);
    }

    [TestMethod]
    public async Task ReadAsync_IntoAnEmptyBufferAfterAHeldUpWriteOnAResetConnection_ReadsNothingWithoutFailing()
    {
        await using var connection = new StreamConnection(new HeldUpWriteStream(), null) { WasReset = _ => true, SendsAsSpaceFrees = false };
        _ = connection.WriteAsync("upload"u8.ToArray(), CancellationToken.None);

        Assert.AreEqual(0, await connection.ReadAsync(Memory<byte>.Empty, CancellationToken.None));
    }

    [TestMethod]
    public async Task ReadAsync_TheEndAfterAPartlyTakenSendOnAResetConnection_FailsAsAReset()
    {
        await using var connection = new StreamConnection(new HeldUpWriteStream(), null) { WasReset = _ => true, SendWithoutBlocking = (_, _) => 1 };
        await connection.WriteWithoutBlockingAsync("upload"u8.ToArray(), CancellationToken.None);

        await Assert.ThrowsAsync<IOException>(async () => await connection.ReadAsync(new byte[1], CancellationToken.None));
    }

    [TestMethod]
    [DataRow(false, false, true, DisplayName = "the peer closed, without a reset")]
    [DataRow(true, true, true, DisplayName = "this end had shut its send side down")]
    [DataRow(true, false, false, DisplayName = "no write was held up")]
    public async Task ReadAsync_OtherEnds_StayAnEnd(bool wasReset, bool shutsDownSending, bool holdsTheWriteUp)
    {
        await using var connection = new StreamConnection(new HeldUpWriteStream { HoldsWrites = holdsTheWriteUp }, null)
        {
            WasReset = _ => wasReset,
            SendsAsSpaceFrees = false,
            ShutDownSendSide = _ => { },
        };
        _ = connection.WriteAsync("upload"u8.ToArray(), CancellationToken.None);
        if (shutsDownSending)
        {
            await connection.ShutDownSendingAsync(CancellationToken.None);
        }

        Assert.AreEqual(0, await connection.ReadAsync(new byte[1], CancellationToken.None));
    }

    // Reads find the end at once; a write never completes while HoldsWrites is set.
    private sealed class HeldUpWriteStream : MemoryStream
    {
        public bool HoldsWrites { get; init; } = true;

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) => ValueTask.FromResult(0);

        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default) =>
            HoldsWrites ? new ValueTask(new TaskCompletionSource().Task) : ValueTask.CompletedTask;
    }
}
