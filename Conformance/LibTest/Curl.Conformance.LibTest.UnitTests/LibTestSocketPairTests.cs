using Curl.Protocol.Abstractions;

namespace Curl.Conformance.LibTest.UnitTests;

/// <summary>
/// BL-6866: <see cref="LibTestSocketPairs"/> and <see cref="LibTestSocketPair"/>, the in-memory <c>socketpair()</c> a
/// ported program hands libcurl, whose buffer size bounds what a write that does not wait takes.
/// </summary>
[TestClass]
public sealed class LibTestSocketPairTests
{
    [TestMethod]
    public void Create_EachPair_StandsUnderTheNextNumberAndIsTakenOnce()
    {
        LibTestSocketPairs pairs = new();

        LibTestSocketPair first = pairs.Create();
        LibTestSocketPair second = pairs.Create();

        Assert.AreEqual((nint)LibTestSocketPairs.FirstSocketNumber, first.LibcurlSocket);
        Assert.AreEqual((nint)(LibTestSocketPairs.FirstSocketNumber + 1), second.LibcurlSocket);
        Assert.IsTrue(pairs.TryTakeConnection(second.LibcurlSocket, out IConnection? taken));
        Assert.AreSame(second.LibcurlEnd, taken);
        Assert.IsFalse(pairs.TryTakeConnection(second.LibcurlSocket, out _));
        Assert.IsFalse(pairs.TryTakeConnection(7, out _));
    }

    [TestMethod]
    public async Task LibcurlEnd_IsAPlainConnectionWhoseFlushAndDisposeDoNothing()
    {
        LibTestSocketPair pair = new LibTestSocketPairs().Create();

        await pair.LibcurlEnd.FlushAsync(CancellationToken.None);
        await pair.LibcurlEnd.DisposeAsync();

        Assert.IsFalse(pair.LibcurlEnd.IsSecure);
        Assert.IsNull(pair.LibcurlEnd.RemoteEndPoint);
        Assert.AreEqual(65536, pair.BufferSize);
    }

    [TestMethod]
    public async Task ReadAsync_WithBytesWaiting_TakesWhatFitsAndLeavesTheRest()
    {
        LibTestSocketPair pair = new LibTestSocketPairs().Create();
        pair.ServerWrite([1, 2, 3]);
        byte[] buffer = new byte[2];

        int first = await pair.LibcurlEnd.ReadAsync(buffer, CancellationToken.None);
        int second = await pair.LibcurlEnd.ReadAsync(buffer.AsMemory(0, 2), CancellationToken.None);

        Assert.AreEqual(2, first);
        Assert.AreEqual(1, second);
        Assert.AreEqual(3, buffer[0]);
    }

    [TestMethod]
    public async Task ReadAsync_WithNothingWaiting_WaitsForTheServersWrite()
    {
        LibTestSocketPair pair = new LibTestSocketPairs().Create();
        byte[] first = new byte[4];
        byte[] second = new byte[4];

        Task<int> firstRead = pair.LibcurlEnd.ReadAsync(first, CancellationToken.None).AsTask();
        Task<int> secondRead = pair.LibcurlEnd.ReadAsync(second, CancellationToken.None).AsTask();
        Assert.IsFalse(firstRead.IsCompleted || secondRead.IsCompleted);
        pair.ServerWrite([5]);
        await Task.WhenAny(firstRead, secondRead);
        pair.ServerWrite([6]);
        int[] counts = await Task.WhenAll(firstRead, secondRead);

        CollectionAssert.AreEqual(new[] { 1, 1 }, counts);
        Assert.AreEqual(11, first[0] + second[0]);
    }

    [TestMethod]
    public async Task ReadAsync_WhenCancelledWhileWaiting_Throws()
    {
        LibTestSocketPair pair = new LibTestSocketPairs().Create();
        using CancellationTokenSource cancel = new();

        Task<int> read = pair.LibcurlEnd.ReadAsync(new byte[1], cancel.Token).AsTask();
        await cancel.CancelAsync();

        await Assert.ThrowsAsync<OperationCanceledException>(() => read);
    }

    [TestMethod]
    public async Task WriteWithoutBlockingAsync_TakesOnlyWhatTheBufferSizeLeaves()
    {
        LibTestSocketPair pair = new LibTestSocketPairs().Create();
        pair.BufferSize = 4;

        int first = await pair.LibcurlEnd.WriteWithoutBlockingAsync(new byte[] { 1, 2, 3, 4, 5, 6 }, CancellationToken.None);
        int full = await pair.LibcurlEnd.WriteWithoutBlockingAsync(new byte[] { 7 }, CancellationToken.None);
        pair.BufferSize = 2;
        int overfull = await pair.LibcurlEnd.WriteWithoutBlockingAsync(new byte[] { 7 }, CancellationToken.None);
        byte[] read = pair.ServerRead();
        int drained = await pair.LibcurlEnd.WriteWithoutBlockingAsync(new byte[] { 8 }, CancellationToken.None);

        Assert.AreEqual((4, 0, 0, 1), (first, full, overfull, drained));
        CollectionAssert.AreEqual(new byte[] { 1, 2, 3, 4 }, read);
        CollectionAssert.AreEqual(new byte[] { 8 }, pair.ServerRead());
        Assert.IsEmpty(pair.ServerRead());
    }

    [TestMethod]
    public async Task WriteAsync_TakesEverythingWhateverTheBufferSize()
    {
        LibTestSocketPair pair = new LibTestSocketPairs().Create();
        pair.BufferSize = 1;

        await pair.LibcurlEnd.WriteAsync(new byte[] { 1, 2, 3 }, CancellationToken.None);

        CollectionAssert.AreEqual(new byte[] { 1, 2, 3 }, pair.ServerRead());
    }

    [TestMethod]
    public async Task Writes_AfterTheServerShutsDownReading_Fail()
    {
        LibTestSocketPair pair = new LibTestSocketPairs().Create();

        pair.ShutDownServerReading();

        await Assert.ThrowsExactlyAsync<IOException>(() => pair.LibcurlEnd.WriteAsync(new byte[] { 1 }, CancellationToken.None).AsTask());
        await Assert.ThrowsExactlyAsync<IOException>(() => pair.LibcurlEnd.WriteWithoutBlockingAsync(new byte[] { 1 }, CancellationToken.None).AsTask());
    }

    [TestMethod]
    public void Lib2313Server_WithoutAPair_Throws() =>
        Assert.ThrowsExactly<ArgumentNullException>(() => _ = new Lib2313Server(null!));

    [TestMethod]
    public async Task Lib2313Server_ReadsFramesAndForgetsThem()
    {
        Lib2313Server server = await ServerHoldingAsync([.. Lib2313Tests.Masked(0x2, new byte[200]), .. Lib2313Tests.Masked(0x2, new byte[70000])]);
        int offset = 0;

        bool first = server.TryTakeFrame(ref offset, 0x2, new byte[200]);
        bool second = server.TryTakeFrame(ref offset, 0x2, new byte[70000]);
        server.ForgetReceived();

        Assert.IsTrue(first && second);
        Assert.AreEqual(8 + 200 + 14 + 70000, offset);
        Assert.AreEqual(0, server.ReceivedLength);
    }

    [TestMethod]
    public async Task TryTakeFrame_UnmasksWithTheFramesOwnKey()
    {
        Lib2313Server server = await ServerHoldingAsync([0x82, 0x85, 1, 2, 3, 4, (byte)('h' ^ 1), (byte)('e' ^ 2), (byte)('l' ^ 3), (byte)('l' ^ 4), (byte)('o' ^ 1)]);
        int offset = 0;

        Assert.IsTrue(server.TryTakeFrame(ref offset, 0x2, "hello"u8));
        Assert.AreEqual(11, offset);
    }

    [TestMethod]
    [DataRow(new byte[] { 0x82 }, "", DisplayName = "fewer than two bytes")]
    [DataRow(new byte[] { 0x81, 0x80, 0, 0, 0, 0 }, "", DisplayName = "another opcode")]
    [DataRow(new byte[] { 0x02, 0x80, 0, 0, 0, 0 }, "", DisplayName = "not final")]
    [DataRow(new byte[] { 0x82, 0x00 }, "", DisplayName = "not masked")]
    [DataRow(new byte[] { 0x82, 0xfe, 0x00 }, "", DisplayName = "16-bit length cut short")]
    [DataRow(new byte[] { 0x82, 0xff, 0x00, 0x00 }, "", DisplayName = "64-bit length cut short")]
    [DataRow(new byte[] { 0x82, 0x82, 0, 0, 0, 0, (byte)'a', (byte)'b' }, "abc", DisplayName = "another length")]
    [DataRow(new byte[] { 0x82, 0x83, 0, 0, 0, 0, (byte)'a', (byte)'b' }, "abc", DisplayName = "payload cut short")]
    [DataRow(new byte[] { 0x82, 0x82, 0, 0, 0, 0, (byte)'a', (byte)'b' }, "ac", DisplayName = "another payload")]
    public async Task TryTakeFrame_WhenTheBytesAreNotThatFrame_LeavesTheOffset(byte[] wire, string data)
    {
        Lib2313Server server = await ServerHoldingAsync(wire);
        int offset = 0;

        Assert.IsFalse(server.TryTakeFrame(ref offset, 0x2, System.Text.Encoding.ASCII.GetBytes(data)));
        Assert.AreEqual(0, offset);
    }

    private static async Task<Lib2313Server> ServerHoldingAsync(byte[] wire)
    {
        Lib2313Server server = new(new LibTestSocketPairs().Create());
        await server.Pair.LibcurlEnd.WriteAsync(wire, CancellationToken.None);
        server.Drain();
        return server;
    }
}
