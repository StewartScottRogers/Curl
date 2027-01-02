using System.Net;
using System.Threading.Channels;
using Curl.Protocol.Abstractions;
using Curl.Quic;

namespace Curl.Extended.Protocol.DnsQuery.UnitTests.Transport.Quic;

/// <summary>
/// A datagram channel wired to an in-memory <see cref="QuicTestServer" /> that plays a DoQ server: every client
/// bidirectional stream the client ends with FIN is handed to <see cref="Answer" /> once, however often a probe
/// timeout resends it, and the frames it returns go back to the client in one 1-RTT packet. Keeps what the client sent
/// on each stream and the CONNECTION_CLOSE it ended with.
/// </summary>
internal sealed class DoqTestChannel(QuicTestServer server) : IDatagramChannel
{
    private readonly Channel<byte[]> inbound = Channel.CreateUnbounded<byte[]>();
    private readonly Lock gate = new();
    private int framesSeen;
    private readonly List<byte[]> held = [];
    private readonly TaskCompletionSource firstQueryHeld = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Gets the frames the server answers a finished query stream with.</summary>
    public Func<ulong, byte[], QuicFrame[]> Answer { get; init; } = (_, _) => [];

    /// <summary>Gets the bytes the client sent on each stream, one entry a stream, in the order the streams finished.</summary>
    public List<(ulong StreamId, byte[] Query)> Queries { get; } = [];

    /// <summary>
    /// Gets a value indicating whether everything the server says once the first query has finished, its
    /// acknowledgement among it, is held back until the client has sent the query a second time, as a late
    /// acknowledgement is: the client's probe timeout resends it.
    /// </summary>
    public bool HoldFirstQueryAnswers { get; init; }

    /// <summary>Gets a task that completes when <see cref="HoldFirstQueryAnswers" /> has held the first query's answers back.</summary>
    public Task FirstQueryHeld => firstQueryHeld.Task;

    /// <summary>Gets how many STREAM frames with FIN the client has sent, resent ones among them.</summary>
    public int FinFramesReceived { get; private set; }

    /// <summary>Gets the CONNECTION_CLOSE the client sent, if any.</summary>
    public QuicConnectionCloseFrame? Close { get; private set; }

    public EndPoint ServerEndPoint { get; } = new IPEndPoint(IPAddress.Loopback, 853);

    public ValueTask SendAsync(ReadOnlyMemory<byte> datagram, EndPoint destination, CancellationToken cancellationToken)
    {
        lock (gate)
        {
            List<byte[]> answers = [.. server.Receive(datagram.ToArray())];
            answers.AddRange(AnswerFinishedStreams());
            if (HoldFirstQueryAnswers && FinFramesReceived == 1)
            {
                held.AddRange(answers);
                firstQueryHeld.TrySetResult();
                return ValueTask.CompletedTask;
            }

            foreach (byte[] answer in held.Concat(answers))
            {
                inbound.Writer.TryWrite(answer);
            }

            held.Clear();
        }

        return ValueTask.CompletedTask;
    }

    public async ValueTask<DatagramReceived> ReceiveAsync(Memory<byte> buffer, CancellationToken cancellationToken)
    {
        byte[] datagram = await inbound.Reader.ReadAsync(cancellationToken);
        datagram.CopyTo(buffer);
        return new DatagramReceived(datagram.Length, ServerEndPoint);
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    private List<byte[]> AnswerFinishedStreams()
    {
        List<byte[]> datagrams = [];
        List<QuicFrame> frames = [.. server.ClientPackets.Where(packet => packet.Type == QuicPacketType.OneRtt).SelectMany(packet => packet.Frames)];
        Close ??= frames.OfType<QuicConnectionCloseFrame>().FirstOrDefault();
        foreach (QuicStreamFrame finished in frames.Skip(framesSeen).OfType<QuicStreamFrame>().Where(frame => frame.IsFin))
        {
            FinFramesReceived++;
            if (Queries.Any(asked => asked.StreamId == finished.StreamId))
            {
                continue;
            }

            byte[] query = [.. frames.OfType<QuicStreamFrame>().Where(frame => frame.StreamId == finished.StreamId).OrderBy(frame => frame.Offset).DistinctBy(frame => frame.Offset).SelectMany(frame => frame.Data.ToArray())];
            Queries.Add((finished.StreamId, query));
            if (Answer(finished.StreamId, query) is { Length: > 0 } answer)
            {
                datagrams.Add(server.Protect(QuicPacketType.OneRtt, answer));
            }
        }

        framesSeen = frames.Count;
        return datagrams;
    }
}
