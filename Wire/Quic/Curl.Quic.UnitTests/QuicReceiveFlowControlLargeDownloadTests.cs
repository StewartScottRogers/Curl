using Curl.Testing;
using static Curl.Quic.QuicStreamTest;

namespace Curl.Quic;

/// <summary>
/// A download many receive windows long on one request stream, as an HTTP/3 response is,
/// while the server updates its 1-RTT keys part way through (STD-273, BL-6233). Downloads
/// past about 100 KB failed with exit 56: the finding pointed at receive flow control, but
/// the cause was the key update quic-go (Caddy, Traefik) starts after its first 100 packets.
/// The client opened the server's next-phase packets yet kept sending under the old keys,
/// so the server closed the connection with KEY_UPDATE_ERROR (RFC 9001 section 6.2).
/// </summary>
[TestClass]
public sealed class QuicReceiveFlowControlLargeDownloadTests
{
    private const int ChunkLength = 50;

    private const int ChunkCount = 24;

    private const int PacketsPerKeyPhase = 4;

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    public void Receive_ServerUpdatesKeysDuringADownloadOfManyWindows_ClientFollowsEachKeyPhaseAndReadsEveryByte()
    {
        Diagnostics.Arrange("client stream and connection window", SmallClientLimits.InitialMaxStreamDataBidiLocal);
        Diagnostics.Arrange("response", $"{ChunkCount} STREAM frames of {ChunkLength} bytes on stream 0");
        Diagnostics.Arrange("server key update", $"every {PacketsPerKeyPhase} packets");
        using QuicTestServer server = new() { ConfigureTransportParameters = GenerousServerLimits };
        using QuicClientConnectionState client = Connect(server);
        QuicStream stream = client.Streams.OpenBidirectional()!;
        stream.Write("GET"u8, endStream: true);
        Flush(client, server);

        byte[] response = Bytes(ChunkLength * ChunkCount);
        List<byte> read = [];
        int packetsOutOfPhase = 0;
        using (Diagnostics.Phase("download"))
        {
            for (int chunk = 0; chunk < ChunkCount; chunk++)
            {
                if (chunk > 0 && chunk % PacketsPerKeyPhase == 0)
                {
                    server.UpdateKeys();
                }

                int clientPacketsBefore = server.ClientKeyPhases.Count;
                bool last = chunk == ChunkCount - 1;
                Deliver(client, server, new QuicStreamFrame(0, (ulong)(chunk * ChunkLength), response.AsMemory(chunk * ChunkLength, ChunkLength), last));
                read.AddRange(ReadAll(stream));
                Flush(client, server);
                packetsOutOfPhase += server.ClientKeyPhases.Skip(clientPacketsBefore).Count(phase => phase != server.KeyPhase);
            }
        }

        int keyPhaseOnePackets = server.ClientKeyPhases.Count(phase => phase);
        ulong highestMaxStreamData = Sent<QuicMaxStreamDataFrame>(server).Where(frame => frame.StreamId == 0).Max(frame => frame.MaximumStreamData);
        Diagnostics.Act("client packets out of the server's key phase", packetsOutOfPhase);
        Diagnostics.Act("client packets in key phase 1", keyPhaseOnePackets);
        Diagnostics.Act("bytes read", read.Count);
        Diagnostics.Act("highest MAX_STREAM_DATA for stream 0", highestMaxStreamData);
        Diagnostics.Act("client failure", client.Failure?.Message ?? "none");
        Diagnostics.Assert("client failure", "none", client.Failure?.Message ?? "none");
        Assert.IsNull(client.Failure);
        Diagnostics.Assert("client packets out of the server's key phase", 0, packetsOutOfPhase);
        Assert.AreEqual(0, packetsOutOfPhase);
        Diagnostics.Assert("some client packets in key phase 1", true, keyPhaseOnePackets > 0);
        Assert.IsGreaterThan(0, keyPhaseOnePackets);
        Diagnostics.Assert("bytes read", response.Length, read.Count);
        CollectionAssert.AreEqual(response, read.ToArray());
        Diagnostics.Assert("read complete", true, stream.IsReadComplete);
        Assert.IsTrue(stream.IsReadComplete);
        Diagnostics.Assert("MAX_STREAM_DATA raised past the response", true, highestMaxStreamData >= (ulong)response.Length);
        Assert.IsGreaterThanOrEqualTo((ulong)response.Length, highestMaxStreamData);
    }
}
