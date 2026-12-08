using System.Net;
using System.Net.Sockets;

using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Networking;

/// <summary>
/// Pins fitness finding EXT-173 (BL-6530): an extension's CONNECT-UDP tunnel drops a capsule of an
/// unknown type (RFC 9297 section 3.2) and a DATAGRAM capsule with an unknown Context ID
/// (RFC 9298 section 4) instead of failing the receive, so the real answer after it is delivered.
/// </summary>
[TestClass]
public sealed class FitnessExt173Tests
{
    private static readonly IPEndPoint Proxy = new(IPAddress.Parse("192.0.2.10"), 3128);

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    [DataRow(new byte[] { 0x2A, 0x02, 0xAA, 0xBB }, DisplayName = "an unknown capsule type")]
    [DataRow(new byte[] { 0x40, 0x41, 0x40, 0x02, 0xAA, 0xBB }, DisplayName = "an unknown capsule type in two bytes with a two-byte length")]
    [DataRow(new byte[] { 0x2A, 0x00 }, DisplayName = "an unknown capsule with no payload")]
    [DataRow(new byte[] { 0x00, 0x03, 0x01, 0xCC, 0xDD }, DisplayName = "a DATAGRAM capsule with Context ID 1")]
    public async Task ReceiveAsync_AfterADroppedCapsule_ReturnsTheRealDatagram(byte[] dropped)
    {
        byte[] stream = [.. dropped, .. CapsuleDatagramChannel.BuildCapsule([9])];
        await using var channel = new CapsuleDatagramChannel(new ScriptedConnection(stream), Proxy, dropsUnknownCapsules: true);
        Diagnostics.Bytes("stream", stream);
        var buffer = new byte[8];

        var received = await channel.ReceiveAsync(buffer, CancellationToken.None);
        Diagnostics.Act("length", received.Length);

        Diagnostics.Assert("length", 1, received.Length);
        Assert.AreEqual(1, received.Length);
        Diagnostics.Assert("first byte", 9, buffer[0]);
        Assert.AreEqual(9, buffer[0]);
    }

    [TestMethod]
    public async Task ReceiveAsync_WhenTheStreamArrivesOneByteAtATime_DropsEveryUnknownCapsuleAndReturnsTheRealDatagram()
    {
        byte[] stream =
        [
            0x40, 0x41, 0x40, 0x02, 0xAA, 0xBB,
            0x00, 0x03, 0x01, 0xCC, 0xDD,
            .. CapsuleDatagramChannel.BuildCapsule([7, 8]),
        ];
        await using var channel = new CapsuleDatagramChannel(new OneByteAtATimeConnection(stream), Proxy, dropsUnknownCapsules: true);
        var buffer = new byte[8];

        var received = await channel.ReceiveAsync(buffer, CancellationToken.None);
        Diagnostics.Act("length", received.Length);

        Diagnostics.Assert("length", 2, received.Length);
        Assert.AreEqual(2, received.Length);
        CollectionAssert.AreEqual(new byte[] { 7, 8 }, buffer[..2]);
    }

    [TestMethod]
    public async Task ReceiveAsync_AnUnknownCapsuleLongerThanTheReceiveBuffer_IsDroppedAcrossReads()
    {
        var body = new byte[10000];
        byte[] header = [0x2A, 0x67, 0x10];
        byte[] stream = [.. header, .. body, .. CapsuleDatagramChannel.BuildCapsule([5])];
        await using var channel = new CapsuleDatagramChannel(new ScriptedConnection(stream), Proxy, dropsUnknownCapsules: true);
        var buffer = new byte[8];

        var received = await channel.ReceiveAsync(buffer, CancellationToken.None);
        Diagnostics.Act("length", received.Length);

        Diagnostics.Assert("length", 1, received.Length);
        Assert.AreEqual(1, received.Length);
        Diagnostics.Assert("first byte", 5, buffer[0]);
        Assert.AreEqual(5, buffer[0]);
    }

    [TestMethod]
    public async Task ReceiveAsync_ADatagramCapsuleOfLengthZero_StillFailsWithConnectionAborted()
    {
        await using var channel = new CapsuleDatagramChannel(new ScriptedConnection([0x00, 0x00, 0x00]), Proxy, dropsUnknownCapsules: true);

        var exception = await Assert.ThrowsExactlyAsync<SocketException>(() => channel.ReceiveAsync(new byte[8], CancellationToken.None).AsTask());
        Diagnostics.Act("socket error code", exception.SocketErrorCode);

        Diagnostics.Assert("socket error code", SocketError.ConnectionAborted, exception.SocketErrorCode);
        Assert.AreEqual(SocketError.ConnectionAborted, exception.SocketErrorCode);
    }

    private sealed class OneByteAtATimeConnection(byte[] bytesToRead) : IConnection
    {
        private int _position;

        public bool IsSecure => false;

        public EndPoint? RemoteEndPoint => null;

        public ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken)
        {
            if (_position == bytesToRead.Length)
            {
                return ValueTask.FromResult(0);
            }

            buffer.Span[0] = bytesToRead[_position++];
            return ValueTask.FromResult(1);
        }

        public ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask FlushAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
