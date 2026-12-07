using Curl.Testing;
using Curl.Tls;

namespace Curl.Quic;

/// <summary>
/// Fitness finding STD-301 (BL-6433): after a burst of loss every lost STREAM frame went out
/// again in one packet, a UDP datagram of tens of kilobytes the peer drops or the socket
/// refuses (exit 56), so an HTTP/3 upload above about 1 MB failed, hung or came up short.
/// Lost STREAM data now goes again in packets that fit the 1200-byte datagram.
/// </summary>
[TestClass]
public sealed class FitnessStd301Tests
{
    private const int LostPackets = 50;

    // What one full 1-RTT packet of upload carries, as QuicStreamSet fills it.
    private const int BytesPerLostPacket = 1150;

    private static readonly QuicPacketAddress Address = new([1, 1, 1, 1, 1, 1, 1, 1], [2, 2, 2, 2, 2, 2, 2, 2], [3, 3, 3, 3, 3, 3, 3, 3], ReadOnlyMemory<byte>.Empty);

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    public void Assemble_FiftyLostPacketsOfStreamData_ResendsEveryByteInDatagramsOf1200BytesAtMost()
    {
        Diagnostics.Arrange("lost packets", LostPackets);
        Diagnostics.Arrange("stream bytes per lost packet", BytesPerLostPacket);
        Diagnostics.Arrange("queued", "an acknowledgement, then the lost STREAM frames of stream 0, the last with FIN");
        var upload = new byte[LostPackets * BytesPerLostPacket];
        new Random(301).NextBytes(upload);
        using QuicPacketNumberSpace space = OneRttSpace();
        space.RecordReceived(0, TimeSpan.Zero);
        space.RequireAcknowledgement();
        space.RequeueLost(Enumerable.Range(0, LostPackets).Select(index => (QuicFrame)new QuicStreamFrame(
            0,
            (ulong)(index * BytesPerLostPacket),
            upload.AsMemory(index * BytesPerLostPacket, BytesPerLostPacket),
            IsFin: index == LostPackets - 1)));

        QuicAssembly assembly = QuicDatagramAssembler.Assemble([space], Address, TimeSpan.Zero, long.MaxValue);

        var largest = assembly.Datagrams.Max(datagram => datagram.Length);
        List<QuicStreamFrame> resent = [.. assembly.Packets.SelectMany(packet => packet.Packet.Frames).OfType<QuicStreamFrame>()];
        var delivered = new byte[upload.Length];
        foreach (var frame in resent)
        {
            frame.Data.Span.CopyTo(delivered.AsSpan((int)frame.Offset));
        }

        var finOffsets = string.Join(", ", resent.Where(frame => frame.IsFin).Select(frame => frame.Offset + (ulong)frame.Data.Length));
        Diagnostics.Act("datagram count", assembly.Datagrams.Count);
        Diagnostics.Act("largest datagram bytes", largest);
        Diagnostics.Act("resent stream bytes", resent.Sum(frame => frame.Data.Length));
        Diagnostics.Act("FIN at end offsets", finOffsets);
        Diagnostics.Assert("largest datagram bytes at most", QuicDatagramAssembler.DatagramSize, largest);
        Assert.IsLessThanOrEqualTo(QuicDatagramAssembler.DatagramSize, largest);
        Diagnostics.Assert("resent stream bytes", upload.Length, resent.Sum(frame => frame.Data.Length));
        Assert.AreEqual(upload.Length, resent.Sum(frame => frame.Data.Length));
        CollectionAssert.AreEqual(upload, delivered);
        Diagnostics.Assert("FIN at end offsets", upload.Length.ToString(System.Globalization.CultureInfo.InvariantCulture), finOffsets);
        Assert.AreEqual(upload.Length.ToString(System.Globalization.CultureInfo.InvariantCulture), finOffsets);
        Diagnostics.Assert("has frames to send", false, space.HasFramesToSend);
        Assert.IsFalse(space.HasFramesToSend);
    }

    [TestMethod]
    public void TakeFrames_LostStreamFrameLongerThanTheRoom_SendsTheBytesThatFitWithoutFinAndTheRestWithFinNext()
    {
        Diagnostics.Arrange("lost frame", "stream 4, offset 0, 100 bytes, FIN");
        Diagnostics.Arrange("room per packet", QuicStreamSet.StreamFrameOverhead + 40);
        using QuicPacketNumberSpace space = OneRttSpace();
        var data = Enumerable.Range(0, 100).Select(value => (byte)value).ToArray();
        space.RequeueLost([new QuicStreamFrame(4, 0, data, IsFin: true)]);

        QuicStreamFrame head = (QuicStreamFrame)space.TakeFrames(QuicStreamSet.StreamFrameOverhead + 40, TimeSpan.Zero).Frames.Single();
        QuicStreamFrame tail = (QuicStreamFrame)space.TakeFrames(200, TimeSpan.Zero).Frames.Single();

        Diagnostics.Act("head offset, length, FIN", $"{head.Offset}, {head.Data.Length}, {head.IsFin}");
        Diagnostics.Act("tail offset, length, FIN", $"{tail.Offset}, {tail.Data.Length}, {tail.IsFin}");
        Diagnostics.Assert("head offset, length, FIN", "0, 40, False", $"{head.Offset}, {head.Data.Length}, {head.IsFin}");
        Assert.AreEqual((0UL, 40, false, true), (head.Offset, head.Data.Length, head.IsFin, head.HasLength));
        Diagnostics.Assert("tail offset, length, FIN", "40, 60, True", $"{tail.Offset}, {tail.Data.Length}, {tail.IsFin}");
        Assert.AreEqual((40UL, 60, true), (tail.Offset, tail.Data.Length, tail.IsFin));
        CollectionAssert.AreEqual(data, (byte[])[.. head.Data.Span, .. tail.Data.Span]);
        Assert.IsFalse(space.HasFramesToSend);
    }

    [TestMethod]
    public void TakeFrames_NoRoomForAnyStreamByte_KeepsTheLostStreamFrameQueued()
    {
        Diagnostics.Arrange("lost frame", "stream 0, offset 0, 30 bytes");
        Diagnostics.Arrange("room per packet", QuicStreamSet.StreamFrameOverhead);
        using QuicPacketNumberSpace space = OneRttSpace();
        space.RequeueLost([new QuicStreamFrame(0, 0, new byte[30], IsFin: false)]);

        var frames = space.TakeFrames(QuicStreamSet.StreamFrameOverhead, TimeSpan.Zero).Frames;

        Diagnostics.Act("frames taken", frames.Count);
        Diagnostics.Act("has frames to send", space.HasFramesToSend);
        Diagnostics.Assert("frames taken", 0, frames.Count);
        Assert.IsEmpty(frames);
        Diagnostics.Assert("has frames to send", true, space.HasFramesToSend);
        Assert.IsTrue(space.HasFramesToSend);
    }

    [TestMethod]
    public void TakeFrames_QueuedControlFrameThatDoesNotFitBesideTheAcknowledgement_GoesInTheNextPacket()
    {
        Diagnostics.Arrange("queued", "an acknowledgement of packet 0, then MAX_DATA 4096, then a 1-byte STREAM frame");
        using QuicPacketNumberSpace space = OneRttSpace();
        space.RecordReceived(0, TimeSpan.Zero);
        space.RequireAcknowledgement();
        QuicMaxDataFrame maxData = new(4096);
        QuicStreamFrame stream = new(0, 0, new byte[] { 7 }, IsFin: false);
        space.QueueFrame(maxData);
        space.QueueFrame(stream);
        var acknowledgementLength = QuicFrameCodec.Encode([new QuicAckFrame(0, 0, 0, [], null)]).Length;
        Diagnostics.Arrange("first packet room", acknowledgementLength + 1);

        var first = space.TakeFrames(acknowledgementLength + 1, TimeSpan.Zero).Frames;
        var second = space.TakeFrames(100, TimeSpan.Zero).Frames;

        Diagnostics.Act("first packet frames", string.Join(", ", first.Select(frame => frame.GetType().Name)));
        Diagnostics.Act("second packet frames", string.Join(", ", second.Select(frame => frame.GetType().Name)));
        Diagnostics.Assert("first packet frames", nameof(QuicAckFrame), string.Join(", ", first.Select(frame => frame.GetType().Name)));
        Assert.IsInstanceOfType<QuicAckFrame>(first.Single());
        CollectionAssert.AreEqual(new QuicFrame[] { maxData, stream }, second);
    }

    [TestMethod]
    public void TakeFrames_QueuedControlFrameLongerThanAnEmptyPacket_GoesWholeRatherThanWaitForEver()
    {
        Diagnostics.Arrange("queued", "MAX_DATA 4096 and nothing else");
        Diagnostics.Arrange("room per packet", 1);
        using QuicPacketNumberSpace space = OneRttSpace();
        QuicMaxDataFrame maxData = new(4096);
        space.QueueFrame(maxData);

        var frames = space.TakeFrames(1, TimeSpan.Zero).Frames;

        Diagnostics.Act("frames taken", string.Join(", ", frames.Select(frame => frame.GetType().Name)));
        Diagnostics.Assert("frames taken", nameof(QuicMaxDataFrame), string.Join(", ", frames.Select(frame => frame.GetType().Name)));
        Assert.AreEqual(maxData, frames.Single());
        Assert.IsFalse(space.HasFramesToSend);
    }

    [TestMethod]
    public void Assemble_FiveHundredGapsInTheReceivedPacketNumbers_TrimsTheAckFrameToFitTheDatagram()
    {
        Diagnostics.Arrange("received", "every even packet number from 0 to 1000: 500 gaps");
        using QuicPacketNumberSpace space = OneRttSpace();
        for (ulong packetNumber = 0; packetNumber <= 1000; packetNumber += 2)
        {
            space.RecordReceived(packetNumber, TimeSpan.Zero);
        }

        space.RequireAcknowledgement();
        space.QueueFrame(new QuicStreamFrame(0, 0, new byte[5000], IsFin: false));

        QuicAssembly assembly = QuicDatagramAssembler.Assemble([space], Address, TimeSpan.Zero, long.MaxValue);

        var largest = assembly.Datagrams.Max(datagram => datagram.Length);
        QuicAckFrame ack = assembly.Packets.SelectMany(packet => packet.Packet.Frames).OfType<QuicAckFrame>().Single();
        Diagnostics.Act("largest datagram bytes", largest);
        Diagnostics.Act("ranges in the ACK frame", ack.AckRanges.Count + 1);
        Diagnostics.Assert("largest datagram bytes at most", QuicDatagramAssembler.DatagramSize, largest);
        Assert.IsLessThanOrEqualTo(QuicDatagramAssembler.DatagramSize, largest);
        Diagnostics.Assert("ranges in the ACK frame at most", QuicPacketNumberSpace.MaximumReceivedRanges, ack.AckRanges.Count + 1);
        Assert.IsLessThanOrEqualTo(QuicPacketNumberSpace.MaximumReceivedRanges, ack.AckRanges.Count + 1);
        Diagnostics.Assert("largest acknowledged", 1000UL, ack.LargestAcknowledged);
        Assert.AreEqual(1000UL, ack.LargestAcknowledged);
    }

    private static QuicPacketNumberSpace OneRttSpace() =>
        new(QuicPacketType.OneRtt) { SendProtection = QuicPacketProtection.Create(Tls13CipherSuite.ChaCha20Poly1305Sha256, new byte[32]) };
}
