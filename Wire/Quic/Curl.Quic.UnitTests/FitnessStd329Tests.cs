using Curl.Testing;
using Curl.Tls;

namespace Curl.Quic;

/// <summary>
/// Fitness finding STD-329 (BL-6482): an HTTP/3 download under packet loss slowed and then
/// stopped for good. The client kept every packet number it had received and rebuilt its
/// ACK frame from all of them for every packet, so each acknowledgement cost more than the
/// last until the client fell behind the server, and every loss added a range the frame
/// carried for ever, until the ACK alone outgrew the datagram. The received packet numbers
/// are now at most <see cref="QuicPacketNumberSpace.MaximumReceivedRanges" /> runs, and the
/// ACK frame names the newest of them that fit the packet.
/// </summary>
[TestClass]
public sealed class FitnessStd329Tests
{
    // One packet in 33 lost: the 3% loss of the finding.
    private const int LossInterval = 33;

    // What a 20 MB download takes in 1200-byte datagrams.
    private const int ReceivedPackets = 20_000;

    private static readonly QuicPacketAddress Address = new([1, 1, 1, 1, 1, 1, 1, 1], [2, 2, 2, 2, 2, 2, 2, 2], [3, 3, 3, 3, 3, 3, 3, 3], ReadOnlyMemory<byte>.Empty);

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    public void Assemble_DownloadOfTwentyThousandPacketsAtThreePercentLoss_EveryAcknowledgementFitsTheDatagramAndNamesTheNewestRanges()
    {
        Diagnostics.Arrange("received packets", ReceivedPackets);
        Diagnostics.Arrange("lost", $"every {LossInterval}th packet number");
        using QuicPacketNumberSpace space = OneRttSpace();
        var largestDatagram = 0;
        var mostRanges = 0;
        QuicAckFrame? last = null;
        for (ulong packetNumber = 0; packetNumber < ReceivedPackets; packetNumber++)
        {
            if (packetNumber % LossInterval == LossInterval - 1)
            {
                continue;
            }

            Assert.IsTrue(space.RecordReceived(packetNumber, TimeSpan.Zero));
            space.RequireAcknowledgement();
            QuicAssembly assembly = QuicDatagramAssembler.Assemble([space], Address, TimeSpan.Zero, long.MaxValue);
            largestDatagram = Math.Max(largestDatagram, assembly.Datagrams.Single().Length);
            last = (QuicAckFrame)assembly.Packets.Single().Packet.Frames.Single();
            mostRanges = Math.Max(mostRanges, last.AckRanges.Count + 1);
        }

        var newest = last!.GetAcknowledgedRanges()[1];
        Diagnostics.Act("largest datagram bytes", largestDatagram);
        Diagnostics.Act("most ranges in one ACK frame", mostRanges);
        Diagnostics.Act("largest acknowledged", last.LargestAcknowledged);
        Diagnostics.Act("second range", $"{newest.Smallest}..{newest.Largest}");
        Diagnostics.Assert("largest datagram bytes at most", QuicDatagramAssembler.DatagramSize, largestDatagram);
        Assert.IsLessThanOrEqualTo(QuicDatagramAssembler.DatagramSize, largestDatagram);
        Diagnostics.Assert("most ranges in one ACK frame", QuicPacketNumberSpace.MaximumReceivedRanges, mostRanges);
        Assert.AreEqual(QuicPacketNumberSpace.MaximumReceivedRanges, mostRanges);
        Diagnostics.Assert("largest acknowledged", (ulong)ReceivedPackets - 1, last.LargestAcknowledged);
        Assert.AreEqual((ulong)ReceivedPackets - 1, last.LargestAcknowledged);

        // 19997 is the last number lost and 19964 the one before it, so the run below the largest is 19965 to 19996.
        Diagnostics.Assert("second range", "19965..19996", $"{newest.Smallest}..{newest.Largest}");
        Assert.AreEqual((19965UL, 19996UL), newest);
    }

    [TestMethod]
    public void TakeFrames_MoreRangesThanTheRoomHolds_SendsTheLargestRangeAndTheNewestRangesThatFit()
    {
        Diagnostics.Arrange("received", "every even packet number from 0 to 62: 32 ranges");
        using QuicPacketNumberSpace space = OneRttSpace();
        for (ulong packetNumber = 0; packetNumber <= 62; packetNumber += 2)
        {
            space.RecordReceived(packetNumber, TimeSpan.Zero);
        }

        // Type, largest, delay, range count and first range take five bytes; each later range two.
        const int Room = 5 + (2 * 3) + 1;
        Diagnostics.Arrange("payload room", Room);
        space.RequireAcknowledgement();
        QuicAckFrame trimmed = (QuicAckFrame)space.TakeFrames(Room, TimeSpan.Zero).Frames.Single();
        space.RequireAcknowledgement();
        QuicAckFrame tiny = (QuicAckFrame)space.TakeFrames(0, TimeSpan.Zero).Frames.Single();

        var encodedLength = QuicFrameCodec.Encode([trimmed]).Length;
        var named = string.Join(", ", trimmed.GetAcknowledgedRanges().Select(range => range.Largest));
        Diagnostics.Act("encoded ACK frame bytes", encodedLength);
        Diagnostics.Act("ranges named", named);
        Diagnostics.Act("ranges named with no room", tiny.AckRanges.Count + 1);
        Diagnostics.Assert("encoded ACK frame bytes at most", Room, encodedLength);
        Assert.IsLessThanOrEqualTo(Room, encodedLength);
        Diagnostics.Assert("ranges named", "62, 60, 58, 56", named);
        Assert.AreEqual("62, 60, 58, 56", named);
        Diagnostics.Assert("ranges named with no room", 1, tiny.AckRanges.Count + 1);
        Assert.AreEqual((62UL, 0UL, 0), (tiny.LargestAcknowledged, tiny.FirstAckRange, tiny.AckRanges.Count));
    }

    [TestMethod]
    public void RecordReceived_PacketsOutOfOrder_JoinRunsAndRefuseDuplicatesInsideAnyRun()
    {
        Diagnostics.Arrange("received in order", "10, 11, 5, 3, 8, 13, 12, 4, 9, 1, 7, 6");
        using QuicPacketNumberSpace space = OneRttSpace();
        foreach (ulong packetNumber in new ulong[] { 10, 11, 5, 3, 8, 13, 12, 4, 9, 1, 7, 6 })
        {
            Assert.IsTrue(space.RecordReceived(packetNumber, TimeSpan.Zero), $"packet {packetNumber} is new");
        }

        var duplicates = new ulong[] { 1, 3, 6, 13 }.Where(packetNumber => !space.RecordReceived(packetNumber, TimeSpan.Zero)).Count();
        space.RequireAcknowledgement();
        QuicAckFrame ack = (QuicAckFrame)space.TakeFrames(100, TimeSpan.Zero).Frames.Single();

        var ranges = string.Join(", ", ack.GetAcknowledgedRanges().Select(range => $"{range.Smallest}..{range.Largest}"));
        Diagnostics.Act("ranges", ranges);
        Diagnostics.Act("duplicates refused", duplicates);
        Diagnostics.Assert("ranges", "3..13, 1..1", ranges);
        Assert.AreEqual("3..13, 1..1", ranges);
        Diagnostics.Assert("duplicates refused", 4, duplicates);
        Assert.AreEqual(4, duplicates);
    }

    [TestMethod]
    public void RecordReceived_OneGapTooMany_DropsTheOldestRunAndRefusesNumbersUpToItsTop()
    {
        Diagnostics.Arrange("received", "every even packet number from 0 to 64: 33 runs, one past the most kept");
        using QuicPacketNumberSpace space = OneRttSpace();
        for (ulong packetNumber = 0; packetNumber <= 64; packetNumber += 2)
        {
            space.RecordReceived(packetNumber, TimeSpan.Zero);
        }

        var belowFloor = space.RecordReceived(0, TimeSpan.Zero);
        var gapAboveFloor = space.RecordReceived(1, TimeSpan.Zero);
        var gapHigher = space.RecordReceived(3, TimeSpan.Zero);
        space.RequireAcknowledgement();
        QuicAckFrame ack = (QuicAckFrame)space.TakeFrames(1000, TimeSpan.Zero).Frames.Single();

        var smallest = ack.GetAcknowledgedRanges()[^1];
        Diagnostics.Act("packet 0 again is new", belowFloor);
        Diagnostics.Act("packet 1 is new", gapAboveFloor);
        Diagnostics.Act("packet 3 is new", gapHigher);
        Diagnostics.Act("ranges named", ack.AckRanges.Count + 1);
        Diagnostics.Assert("packet 0 again is new", false, belowFloor);
        Assert.IsFalse(belowFloor);
        Diagnostics.Assert("packet 1 is new", true, gapAboveFloor);
        Assert.IsTrue(gapAboveFloor);
        Diagnostics.Assert("packet 3 is new", true, gapHigher);
        Assert.IsTrue(gapHigher);
        Assert.AreEqual(64UL, space.LargestReceived);

        // Run 0..0 was dropped; packet 1 grew run 2..2 down, and packet 3 joined it to run 4..4, leaving one run fewer.
        Diagnostics.Assert("ranges named", QuicPacketNumberSpace.MaximumReceivedRanges - 1, ack.AckRanges.Count + 1);
        Assert.AreEqual(QuicPacketNumberSpace.MaximumReceivedRanges - 1, ack.AckRanges.Count + 1);
        Diagnostics.Assert("lowest range", "1..4", $"{smallest.Smallest}..{smallest.Largest}");
        Assert.AreEqual((1UL, 4UL), smallest);
    }

    [TestMethod]
    public void TakeFrames_LowerPacketArrivesLate_KeepsTheAckDelayOfTheLargest()
    {
        Diagnostics.Arrange("received", "packet 5 at 1 ms, then packet 3 at 4 ms");
        using QuicPacketNumberSpace space = OneRttSpace();
        space.AckDelayExponent = 0;
        space.RecordReceived(5, TimeSpan.FromMilliseconds(1));
        space.RecordReceived(3, TimeSpan.FromMilliseconds(4));
        space.RequireAcknowledgement();

        QuicAckFrame ack = (QuicAckFrame)space.TakeFrames(100, TimeSpan.FromMilliseconds(6)).Frames.Single();

        Diagnostics.Act("ack delay microseconds", ack.AckDelay);
        Diagnostics.Assert("ack delay microseconds", 5000UL, ack.AckDelay);
        Assert.AreEqual(5000UL, ack.AckDelay);
    }

    private static QuicPacketNumberSpace OneRttSpace() =>
        new(QuicPacketType.OneRtt) { SendProtection = QuicPacketProtection.Create(Tls13CipherSuite.ChaCha20Poly1305Sha256, new byte[32]) };
}
