using System.Net;
using Curl.Protocol.Abstractions;

namespace Curl.Conformance;

/// <summary>
/// One client connection to the sws emulation. Every complete request the client writes is
/// answered at once, and the reply waits to be read; the bytes written are recorded while
/// the server still reads them.
/// </summary>
/// <remarks>
/// <para>
/// A reply is sent in writes of up to 20 bytes, as <c>sws_send_doc</c> sends it, each
/// readable from the moment sws would write it: <c>writedelay: N</c> puts N milliseconds after
/// every write, and <c>&lt;postcmd&gt;</c> <c>wait N</c> keeps sws busy N seconds after the
/// reply, so a close, or the next reply, comes that much later. Times are read from the
/// injected <see cref="TimeProvider"/>, and a read waits on it for bytes not yet sent.
/// </para>
/// <para>
/// Once the server has closed its side, reads drain the replies already sent and then return
/// 0, and writes are accepted and dropped unrecorded, as a socket write into a closed
/// connection can succeed without the server ever reading it. A read before the client's
/// first write waits for that write, as sws blocks reading the request, and so does a read
/// while the bytes written hold an unfinished request. Otherwise a read
/// with no reply waiting returns 0: in memory the client is the only writer, so nothing else could arrive;
/// except after <c>idle</c>, where it waits until cancelled, after <c>stream</c>, where it
/// reads the streamed text without end, one string a millisecond or slower, and on an upgraded connection, where it waits for the
/// server to close it one second after the client last wrote.
/// </para>
/// </remarks>
internal sealed class SwsHttpServerConnection : IConnection
{
    private const int BytesPerWrite = 20;

    private static readonly byte[] StreamedText = "a string to stream 01234567890\n"u8.ToArray();

    // sws sends each string with a socket write of its own, which takes time; delivered at memory
    // speed, test5032's 1,000,000,000-byte body could be read whole before its --max-time 2 timer ran.
    private static readonly TimeSpan StreamedWriteInterval = TimeSpan.FromMilliseconds(1);

    // sws reads an upgraded connection until a select() of one second finds nothing to read.
    private static readonly TimeSpan UpgradedTrafficQuietTime = TimeSpan.FromSeconds(1);

    // No case's timing depends on a gap this short, and no healthy timer fires this late; so a wait
    // no longer than this is too short for a stall inside it to reorder the timers a case races.
    private static readonly TimeSpan LateWakeLimit = TimeSpan.FromSeconds(1);

    private static readonly TimeSpan StalledTimersSettleTime = TimeSpan.FromMilliseconds(250);

    private readonly SwsHttpReplySelector replySelector;

    private readonly SwsServerCommands serverCommands;

    private readonly TimeSpan waitAfterReply;

    private SwsServerRecording recording;

    // The http-proxy's own log once a CONNECT has moved recording to the tunnel's; null before.
    private SwsServerRecording? proxyRecording;

    private readonly TimeProvider timeProvider;

    private readonly SwsServerAbandonment abandonment;

    private readonly long openedAt;

    private readonly List<byte> unservedRequestBytes = [];

    private readonly List<SwsServerSend> pendingSends = [];

    private readonly TaskCompletionSource firstWrite = new(TaskCreationOptions.RunContinuationsAsynchronously);

    private TaskCompletionSource nextWrite = new(TaskCreationOptions.RunContinuationsAsynchronously);

    private TimeSpan serverBusyUntil;

    private bool readsRequests = true;

    private bool idling;

    private bool streaming;

    private int streamedOffset;

    private bool upgradedTrafficOpen;

    private TimeSpan lastUpgradedTrafficAt;

    private bool disconnected;

    private bool monitored;

    // The connection to the server a CONNECT tunnel is relayed to; null while there is none.
    private Task<IConnection?>? tunnelServer;

    public SwsHttpServerConnection(SwsHttpReplySelector replySelector, SwsServerCommands serverCommands, TimeSpan waitAfterReply, SwsServerRecording recording, TimeProvider timeProvider, SwsServerAbandonment abandonment)
    {
        this.replySelector = replySelector;
        this.serverCommands = serverCommands;
        this.waitAfterReply = waitAfterReply;
        this.recording = recording;
        this.timeProvider = timeProvider;
        this.abandonment = abandonment;
        openedAt = timeProvider.GetTimestamp();
    }

    /// <summary>
    /// Where the connection records from the request after a <c>CONNECT</c> on: the HTTP server's
    /// log for a connection to the http-proxy, whose tunnelled requests upstream's HTTP server logs;
    /// <see langword="null"/> to keep recording where it started.
    /// </summary>
    public SwsServerRecording? TunnelRecording { get; init; }

    /// <summary>
    /// Given the port a <c>CONNECT</c> on a connection with a <see cref="TunnelRecording"/> names,
    /// the connector whose server the tunnel is relayed to, as upstream's http-proxy connects to
    /// that port; <see langword="null"/> (or no function) to serve the tunnel from this emulation.
    /// </summary>
    public Func<int, IConnector?>? TunnelServerForPort { get; init; }

    public bool IsSecure => false;

    /// <summary>Whether the server still reads requests on the connection: false once a reply closed it or it started streaming or carrying upgraded traffic.</summary>
    public bool ReadsRequests => readsRequests;

    /// <summary>Whether a read would now wait for the client's next write: no reply is waiting and the bytes written hold an unfinished request.</summary>
    public bool AwaitsRequestBytes => readsRequests && pendingSends.Count == 0 && unservedRequestBytes.Count > 0;

    /// <summary>
    /// Whether reply bytes have been sent that the client has not read: a socket to sws would be readable
    /// with bytes to take, as under <c>writedelay</c> a later write of a reply, or a second reply the server
    /// sends unasked, arrives while the connection sits idle (test1701).
    /// </summary>
    public bool HasInputPending => pendingSends.Exists(send => send.Bytes.Length > 0 && send.SentAt <= Now);

    public EndPoint? RemoteEndPoint { get; init; }

    public EndPoint? LocalEndPoint { get; init; }

    private TimeSpan Now => timeProvider.GetElapsedTime(openedAt);

    private TimeSpan UpgradedTrafficClosesAt =>
        (serverBusyUntil > lastUpgradedTrafficAt ? serverBusyUntil : lastUpgradedTrafficAt) + UpgradedTrafficQuietTime;

    public async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken)
    {
        abandonment.ThrowIfAbandoned();
        if (pendingSends.Count > 0)
        {
            return await ReadSentAsync(buffer, cancellationToken);
        }

        return tunnelServer is not null
            ? await ReadFromTunnelServerAsync(buffer, cancellationToken)
            : await ReadWithNothingSentAsync(buffer, cancellationToken);
    }

    public ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken)
    {
        abandonment.ThrowIfAbandoned();
        if (tunnelServer is not null)
        {
            return WriteToTunnelServerAsync(buffer, cancellationToken);
        }

        if (upgradedTrafficOpen)
        {
            RecordUpgradedTraffic(buffer.Span);
        }
        else if (readsRequests)
        {
            recording.Record(buffer.Span);
            unservedRequestBytes.AddRange(buffer.Span);
            ServeCompleteRequests();
        }

        firstWrite.TrySetResult();
        TaskCompletionSource written = nextWrite;
        nextWrite = new(TaskCreationOptions.RunContinuationsAsynchronously);
        written.TrySetResult();
        return ValueTask.CompletedTask;
    }

    public ValueTask FlushAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;

    public async ValueTask DisposeAsync()
    {
        RecordDisconnectOnce();
        if (tunnelServer is not null && await tunnelServer is { } server)
        {
            await server.DisposeAsync();
        }
    }

    // A refused relay reads as a closed tunnel.
    private async ValueTask<int> ReadFromTunnelServerAsync(Memory<byte> buffer, CancellationToken cancellationToken) =>
        await tunnelServer! is { } server ? await server.ReadAsync(buffer, cancellationToken) : 0;

    // A refused relay drops what is written into the tunnel.
    private async ValueTask WriteToTunnelServerAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken)
    {
        if (await tunnelServer! is { } server)
        {
            await server.WriteAsync(buffer, cancellationToken);
        }
    }

    // After a CONNECT reply that keeps the proxy connection open, a tunnel to a port another
    // server stands behind is relayed to that server, which records what comes through it.
    private void RelayTunnelToItsServer(byte[] request, SwsHttpReply reply)
    {
        string path = SwsHttpRequestLine.FindPath(request) ?? string.Empty;
        int port = SwsHttpRequestLine.ConnectPort(path);
        if (!reply.ClosesConnection && TunnelServerForPort?.Invoke(port) is { } server)
        {
            readsRequests = false;
            tunnelServer = ConnectTunnelServerAsync(server, path[..Math.Max(0, path.LastIndexOf(':'))], port);
        }
    }

    private static async Task<IConnection?> ConnectTunnelServerAsync(IConnector server, string host, int port) =>
        (await server.ConnectAsync(new ConnectTarget(host, port, false), CancellationToken.None)).Connection;

    // Waits for the first send, then reads it and every later one already sent. A close is the
    // empty send queued last, so a read that reaches it alone returns the 0 that ends the
    // connection, and every read after it finds nothing sent and nothing owed, which ends it too:
    // a close queues nothing behind it, stops the reading of requests, and comes only in the
    // normal reply mode, where no stream, idle wait or upgraded traffic can follow (AF-0420).
    private async ValueTask<int> ReadSentAsync(Memory<byte> buffer, CancellationToken cancellationToken)
    {
        await WaitUntilAsync(pendingSends[0].SentAt, cancellationToken);
        int count = 0;
        while (count < buffer.Length && pendingSends.Count > 0 && pendingSends[0].SentAt <= Now)
        {
            count += ReadFirstSend(buffer.Span[count..]);
        }

        return count;
    }

    private int ReadFirstSend(Span<byte> destination)
    {
        SwsServerSend first = pendingSends[0];
        int count = Math.Min(destination.Length, first.Bytes.Length);
        first.Bytes.AsSpan(0, count).CopyTo(destination);
        if (count == first.Bytes.Length)
        {
            pendingSends.RemoveAt(0);
        }
        else
        {
            pendingSends[0] = new SwsServerSend(first.Bytes[count..], first.SentAt);
        }

        return count;
    }

    // sws blocks reading the request before it answers or closes, so a read before the client has
    // written anything - a telnet session reads while its -T upload is still on its way - waits for
    // the first write, then reads as if it came after it (BL-1853). Every complete request is served
    // on write, so bytes still unserved are a request sws is reading: a read then waits for the
    // client's next write, as sws blocks reading it - the body curl sends once its wait for an
    // Expect: 100-continue answer ends (test1070), or the rest of a request sent in pieces (test1548).
    private async ValueTask<int> ReadWithNothingSentAsync(Memory<byte> buffer, CancellationToken cancellationToken)
    {
        if (!firstWrite.Task.IsCompleted)
        {
            await firstWrite.Task.WaitAsync(cancellationToken);
            return await ReadAsync(buffer, cancellationToken);
        }

        if (readsRequests && unservedRequestBytes.Count > 0)
        {
            await nextWrite.Task.WaitAsync(cancellationToken);
            return await ReadAsync(buffer, cancellationToken);
        }

        return await ReadWithNothingOwedAsync(buffer, cancellationToken);
    }

    // Nothing is sent and no write is awaited: stream text, wait out upgraded traffic or an idle server, else end.
    private async ValueTask<int> ReadWithNothingOwedAsync(Memory<byte> buffer, CancellationToken cancellationToken)
    {
        if (streaming)
        {
            return await ReadStreamedTextAsync(buffer, cancellationToken);
        }

        if (upgradedTrafficOpen)
        {
            return await WaitForUpgradedTrafficToCloseAsync(cancellationToken);
        }

        return idling ? await WaitUntilCancelledAsync(cancellationToken) : 0;
    }

    // One streamed write: at most one string's length, after the write's time has passed.
    private async ValueTask<int> ReadStreamedTextAsync(Memory<byte> destination, CancellationToken cancellationToken)
    {
        await Task.Delay(StreamedWriteInterval, timeProvider, cancellationToken);
        int count = Math.Min(destination.Length, StreamedText.Length);
        for (int index = 0; index < count; index++)
        {
            destination.Span[index] = StreamedText[(streamedOffset + index) % StreamedText.Length];
        }

        streamedOffset = (streamedOffset + count) % StreamedText.Length;
        return count;
    }

    // A write while waiting moves the close later, so the wait starts again from it.
    private async ValueTask<int> WaitForUpgradedTrafficToCloseAsync(CancellationToken cancellationToken)
    {
        while (Now < UpgradedTrafficClosesAt)
        {
            await WaitUntilAsync(UpgradedTrafficClosesAt, cancellationToken);
        }

        CloseUpgradedTraffic();
        return 0;
    }

    // A task nothing completes, so the wait only ends, cancelled, with the token.
    private static Task<int> WaitUntilCancelledAsync(CancellationToken cancellationToken) =>
        new TaskCompletionSource<int>().Task.WaitAsync(cancellationToken);

    // A system timer can fire a little before the time provider's timestamp reaches the moment,
    // and a read that woke early would find nothing sent and return 0, ending the reply early;
    // so the wait goes on until the moment has passed.
    // A process that stalls (a busy CI runner starving the thread pool) runs every timer that fell
    // due in the stall - curl's -m among them - when it recovers, in no set order; so after a wait
    // long enough for a stall to hide in, or a wake more than LateWakeLimit past the moment, the
    // server waits StalledTimersSettleTime more for them to go first, and a stall cannot put the
    // close of test29's ten-second wait ahead of its two-second -m. A late wake alone does not
    // show the stall (BL-1321): one from 1.9 s to 10.4 s wakes the close only 0.4 s late, beside
    // a -m 8.4 s overdue (BL-1441).
    private async ValueTask WaitUntilAsync(TimeSpan moment, CancellationToken cancellationToken)
    {
        TimeSpan remaining = moment - Now;
        if (remaining <= TimeSpan.Zero)
        {
            return;
        }

        bool longWait = remaining > LateWakeLimit;
        do
        {
            await Task.Delay(remaining, timeProvider, cancellationToken);
            remaining = moment - Now;
        }
        while (remaining > TimeSpan.Zero);

        if (longWait || -remaining > LateWakeLimit)
        {
            await Task.Delay(StalledTimersSettleTime, timeProvider, cancellationToken);
        }
    }

    private void RecordUpgradedTraffic(ReadOnlySpan<byte> traffic)
    {
        if (Now >= UpgradedTrafficClosesAt)
        {
            CloseUpgradedTraffic();
            return;
        }

        recording.Record(traffic);
        lastUpgradedTrafficAt = Now;
    }

    private void CloseUpgradedTraffic()
    {
        upgradedTrafficOpen = false;
        pendingSends.Add(new SwsServerSend([], Now));
        RecordDisconnectOnce();
    }

    private void ServeCompleteRequests()
    {
        int requestLength;
        bool upgradesConnection = false;
        while (readsRequests && (requestLength = SwsHttpRequestFraming.FindRequestLength(unservedRequestBytes.ToArray(), serverCommands, out upgradesConnection)) >= 0)
        {
            byte[] request = unservedRequestBytes.GetRange(0, requestLength).ToArray();
            SwsHttpReply reply = replySelector.Select(request);
            unservedRequestBytes.RemoveRange(0, requestLength);
            ForgetBytesPastSkippedRequest();
            Serve(reply, upgradesConnection);
            if (TunnelRecording is not null && request.AsSpan().StartsWith("CONNECT "u8))
            {
                proxyRecording ??= recording;
                recording = TunnelRecording;
                RelayTunnelToItsServer(request, reply);
            }
        }
    }

    // Under skip: N, sws ends the request it stores at the bytes it was told to read, so what the
    // client wrote past them never reaches the protocol dump (test1070).
    private void ForgetBytesPastSkippedRequest()
    {
        if (serverCommands.SkippedBodyBytes > 0)
        {
            recording.Forget(unservedRequestBytes.Count);
            unservedRequestBytes.Clear();
        }
    }

    // sws's 404 document is sent before any <servercmd> is read, so none applies to it.
    private void Serve(SwsHttpReply reply, bool upgradesConnection)
    {
        if (!reply.IsFromTestCase)
        {
            Send(reply.Bytes, TimeSpan.Zero, TimeSpan.Zero, true);
            return;
        }

        if (serverCommands.MonitorsConnections)
        {
            monitored = true;
        }

        idling = serverCommands.ReplyMode == SwsReplyMode.Idle;
        streaming = serverCommands.ReplyMode == SwsReplyMode.Stream;
        SendReplyForMode(reply);

        // Streaming never reads again; an upgraded connection reads traffic, not requests.
        readsRequests &= !(streaming || upgradesConnection);
        upgradedTrafficOpen = upgradesConnection && !reply.ClosesConnection && serverCommands.ReplyMode == SwsReplyMode.Normal;
        lastUpgradedTrafficAt = Now;
    }

    // Normally the reply, then the connection's wait or close; under stream the reply too, and the connection
    // stays open to stream after it, as sws at curl-8_24_0 does (upstream test5032); under idle nothing.
    private void SendReplyForMode(SwsHttpReply reply)
    {
        if (serverCommands.ReplyMode == SwsReplyMode.Idle)
        {
            return;
        }

        bool normal = serverCommands.ReplyMode == SwsReplyMode.Normal;
        Send(reply.Bytes, TimeSpan.FromMilliseconds(Math.Max(0, serverCommands.MillisecondsAfterEachWrite)), normal ? waitAfterReply : TimeSpan.Zero, normal && reply.ClosesConnection);
    }

    // The bytes go in writes of up to 20, each followed by the write delay; a close waits for the
    // last write's delay and for the <postcmd> wait.
    private void Send(byte[] bytes, TimeSpan delayAfterEachWrite, TimeSpan waitAfterLastWrite, bool closes)
    {
        TimeSpan writtenAt = serverBusyUntil > Now ? serverBusyUntil : Now;
        int offset = 0;
        do
        {
            int count = Math.Min(BytesPerWrite, bytes.Length - offset);
            if (count > 0)
            {
                pendingSends.Add(new SwsServerSend(bytes[offset..(offset + count)], writtenAt));
            }

            offset += count;
            writtenAt += delayAfterEachWrite;
        }
        while (offset < bytes.Length);

        serverBusyUntil = writtenAt + waitAfterLastWrite;
        if (closes)
        {
            readsRequests = false;
            pendingSends.Add(new SwsServerSend([], serverBusyUntil));
            RecordDisconnectOnce();
        }
    }

    // Upstream's http-proxy is an sws of its own: when a tunnel closes, it logs the close in its
    // log as the server behind the tunnel does in the server's (test503, test1509).
    private void RecordDisconnectOnce()
    {
        if (!disconnected)
        {
            disconnected = true;
            if (monitored)
            {
                recording.RecordDisconnect();
                proxyRecording?.RecordDisconnect();
            }
        }
    }
}
